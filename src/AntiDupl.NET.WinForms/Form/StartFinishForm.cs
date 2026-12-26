﻿/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar.
*
* Permission is hereby granted, free of charge, to any person obtaining a copy 
* of this software and associated documentation files (the "Software"), to deal
* in the Software without restriction, including without limitation the rights
* to use, copy, modify, merge, publish, distribute, sublicense, and/or sell 
* copies of the Software, and to permit persons to whom the Software is 
* furnished to do so, subject to the following conditions:
*
* The above copyright notice and this permission notice shall be included in 
* all copies or substantial portions of the Software.
*
* THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR 
* IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, 
* FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE 
* AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER 
* LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
* OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
* SOFTWARE.
*/
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using System.IO;
using System.Drawing;
using System.Threading;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public class StartFinishForm : Form
    {
        static private TimeSpan VIEW_START_TIME_MIN = TimeSpan.FromSeconds(3.0);

        private enum State
        {
            Start,
            LoadImages,
            LoadMistakes,
            LoadResults,
            ViewStart,
            SaveImages,
            SaveMistakes,
            SaveResults,
            ClearResults,
            ClearTemporary,
            Finish
        }
        private volatile State m_state = State.Start;
        private Exception m_workerException;
        private Thread m_workerThread;

        private CoreLib m_core;
        private Options m_options;
        private System.Windows.Forms.Timer m_timer;

        private AboutProgramPanel m_aboutProgramPanel;
        private ProgressBar m_progressBar;

        /// <summary>Whether the profile's results file is read at the start and written at the end.</summary>
        public bool UseResultsFile = true;

        public StartFinishForm(CoreLib core, Options options)
        {
            m_core = core;
            m_options = options;

            InitializeComponent();
            ThemeColors.Apply(this);
        }

        private void InitializeComponent()
        {
            // Keep the content in a scrollable viewport. An AutoSize row can
            // be measured larger than the window after DPI scaling or locale
            // changes, and then gets clipped when FitToWorkingArea reduces it.
            // The smaller initial height is intentional: the full About panel
            // remains reachable through its vertical scrollbar.
            ClientSize = new Size(500, 520);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            ControlBox = false;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = Resources.ProductName;

            TableLayoutPanel mainTableLayoutPanel = InitFactory.Layout.Create(1, 2, 5);
            mainTableLayoutPanel.Dock = DockStyle.Fill;
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(mainTableLayoutPanel);

            m_aboutProgramPanel = new AboutProgramPanel(m_core);
            m_aboutProgramPanel.AutoSize = false;
            m_aboutProgramPanel.AutoScroll = true;
            m_aboutProgramPanel.Dock = DockStyle.Fill;
            m_aboutProgramPanel.Margin = new Padding(0);
            mainTableLayoutPanel.Controls.Add(m_aboutProgramPanel, 0, 0);

            m_progressBar = new ProgressBar();
            m_progressBar.Dock = DockStyle.Bottom;
            m_progressBar.Style = ProgressBarStyle.Continuous;
            m_progressBar.Margin = new Padding(0);
            m_progressBar.MinimumSize = new Size(0, 22);
            mainTableLayoutPanel.Controls.Add(m_progressBar, 0, 1);

            FitToWorkingArea();

            m_timer = new System.Windows.Forms.Timer();
            m_timer.Interval = 100;
            m_timer.Tick += new EventHandler(TimerCallback);

            FormClosed += new FormClosedEventHandler(OnFormClosed);
        }

        private void FitToWorkingArea()
        {
            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            const int WORK_AREA_MARGIN = 16;
            int nonClientWidth = Math.Max(0, Width - ClientSize.Width);
            int nonClientHeight = Math.Max(0, Height - ClientSize.Height);

            // Leave a clear border around the startup window at large DPI.
            // When the About panel needs more room, its vertical scrollbar
            // keeps the remaining content accessible instead of enlarging
            // the form over almost the whole display.
            int proportionalWidth = (int)Math.Floor(workingArea.Width * 0.84);
            int proportionalHeight = (int)Math.Floor(workingArea.Height * 0.80);
            int availableClientWidth = Math.Max(320,
                workingArea.Width - nonClientWidth - WORK_AREA_MARGIN * 2);
            int availableClientHeight = Math.Max(240,
                workingArea.Height - nonClientHeight - WORK_AREA_MARGIN * 2);
            int maxClientWidth = Math.Max(320,
                Math.Min(availableClientWidth, proportionalWidth - nonClientWidth));
            int maxClientHeight = Math.Max(240,
                Math.Min(availableClientHeight, proportionalHeight - nonClientHeight));

            ClientSize = new Size(
                Math.Min(ClientSize.Width, maxClientWidth),
                Math.Min(ClientSize.Height, maxClientHeight));

            PerformLayout();
            m_aboutProgramPanel.PerformLayout();
            int contentBottom = 0;
            foreach (Control child in m_aboutProgramPanel.Controls)
            {
                contentBottom = Math.Max(contentBottom, child.Bottom);
            }

            // The top-docked content already follows the viewport width.
            // Setting a larger virtual width here forces an unnecessary
            // horizontal scrollbar at the bottom of the startup form.
            m_aboutProgramPanel.AutoScrollMinSize = new Size(
                0,
                contentBottom + m_aboutProgramPanel.Padding.Vertical + 4);
        }

        private static void EnsureOperation(bool succeeded, string operation)
        {
            if (!succeeded)
                throw new InvalidOperationException(
                    string.Format((Resources.Strings.Current ?? new Strings()).CoreOperationFailed, operation));
        }

        private void CoreStartThreadTask()
        {
            DateTime startTime = DateTime.Now;
            try
            {
                string mistakeDatabasePath = Options.GetMistakeDataBaseFileName();
                if (File.Exists(mistakeDatabasePath))
                {
                    m_state = State.LoadMistakes;
                    EnsureOperation(m_core.Load(CoreDll.FileType.MistakeDataBase, mistakeDatabasePath,
                        m_options.checkMistakesAtLoading), "Load mistake database");
                }

                string resultsPath = m_options.GetResultsFileName();
                if (UseResultsFile && File.Exists(resultsPath))
                {
                    m_state = State.LoadResults;
                    EnsureOperation(m_core.Load(CoreDll.FileType.Result, resultsPath,
                        m_options.checkResultsAtLoading), "Load saved results");
                }

                TimeSpan viewTime = DateTime.Now - startTime;
                if (viewTime < VIEW_START_TIME_MIN)
                {
                    m_state = State.ViewStart;
                    Thread.Sleep(VIEW_START_TIME_MIN - viewTime);
                }
            }
            catch (Exception exception)
            {
                m_workerException = exception;
            }
            finally
            {
                m_state = State.Finish;
            }
        }

        private void CoreFinishThreadTask()
        {
            List<Exception> saveErrors = new List<Exception>();
            PerfTrace.Mark("finish thread begin");
            try
            {
                m_state = State.SaveMistakes;
                try
                {
                    EnsureOperation(m_core.Save(CoreDll.FileType.MistakeDataBase,
                        Options.GetMistakeDataBaseFileName()), "Save mistake database");
                }
                catch (Exception exception)
                {
                    saveErrors.Add(exception);
                }

                PerfTrace.Mark("mistake database saved");
                if (UseResultsFile)
                {
                    m_state = State.SaveResults;
                    try
                    {
                        EnsureOperation(m_core.Save(CoreDll.FileType.Result,
                            m_options.GetResultsFileName()), "Save results");
                    }
                    catch (Exception exception)
                    {
                        saveErrors.Add(exception);
                    }
                }

                PerfTrace.Mark("results saved");
                if (saveErrors.Count == 0)
                {
                    m_state = State.ClearResults;
                    EnsureOperation(m_core.Clear(CoreDll.FileType.Result), "Clear results");
                    PerfTrace.Mark("results cleared");

                    m_state = State.ClearTemporary;
                    EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                    PerfTrace.Mark("temporary data cleared");
                }
                else
                {
                    // Preserve in-memory data if any save failed; report all failures.
                    m_workerException = saveErrors.Count == 1
                        ? saveErrors[0]
                        : new AggregateException("One or more AntiDupl data files could not be saved; in-memory data was preserved.", saveErrors);
                }
            }
            catch (Exception exception)
            {
                m_workerException = m_workerException == null
                    ? exception
                    : new AggregateException(m_workerException, exception);
            }
            finally
            {
                m_state = State.Finish;
            }
        }

        public void ExecuteStart()
        {
            ShowInTaskbar = true;
            m_state = State.Start;
            m_workerException = null;
            m_timer.Start();
            m_workerThread = new Thread(CoreStartThreadTask)
            {
                IsBackground = true,
                Name = "AntiDupl startup load"
            };
            m_workerThread.Start();
            try
            {
                ShowDialog();
            }
            finally
            {
                // A modal dialog is not disposed when it closes. Left alone it
                // stays owned by the main window with its handle and controls,
                // so every delete/undo/search made closing the program slower.
                Dispose();
            }
        }

        public void ExecuteFinish()
        {
            m_state = State.Start;
            m_workerException = null;
            m_timer.Start();
            m_workerThread = new Thread(CoreFinishThreadTask)
            {
                IsBackground = true,
                Name = "AntiDupl shutdown save"
            };
            m_workerThread.Start();
            try
            {
                ShowDialog();
            }
            finally
            {
                // A modal dialog is not disposed when it closes. Left alone it
                // stays owned by the main window with its handle and controls,
                // so every delete/undo/search made closing the program slower.
                Dispose();
            }
        }

        void TimerCallback(Object obj, EventArgs eventArgs)
        {
            if (m_state == State.Finish && (m_workerThread == null || m_workerThread.Join(0)))
            {
                Close();
            }
            else if(m_state == State.ViewStart)
            {
                m_progressBar.Visible = false;
                Text = Resources.ProductName;
            }
            else
            {
                StringBuilder builder = new StringBuilder();
                builder.Append(Resources.ProductName);
                builder.Append(" - ");

                Strings s = Resources.Strings.Current;
                switch (m_state)
                {
                    case State.Start:
                    case State.LoadImages:
                        builder.Append(s.StartFinishForm_LoadImages_Text);
                        break;
                    case State.LoadMistakes:
                        builder.Append(s.StartFinishForm_LoadMistakes_Text);
                        break;
                    case State.LoadResults:
                        builder.Append(s.StartFinishForm_LoadResults_Text);
                        break;
                    case State.SaveImages:
                        builder.Append(s.StartFinishForm_SaveImages_Text);
                        break;
                    case State.SaveMistakes:
                        builder.Append(s.StartFinishForm_SaveMistakes_Text);
                        break;
                    case State.SaveResults:
                        builder.Append(s.StartFinishForm_SaveResults_Text);
                        break;
                    case State.ClearResults:
                    case State.ClearTemporary:
                        builder.Append(s.StartFinishForm_ClearTemporary_Text);
                        break;
                }
                Text = builder.ToString();

                CoreStatus status = m_core.StatusGet(CoreDll.ThreadType.Main, 0);
                if (status != null)
                {
                    if (status.total > 0)
                    {
                        long scaled = (long)status.current * m_progressBar.Maximum / status.total;
                        m_progressBar.Value = (int)Math.Max(m_progressBar.Minimum,
                            Math.Min(m_progressBar.Maximum, scaled));
                    }
                    else
                    {
                        m_progressBar.Value = 0;
                    }
                }
            }
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            m_timer.Stop();
            m_timer.Dispose();
            if (m_workerException != null)
            {
                MessageDialog.Show(this,
                    m_workerException.Message,
                    Application.ProductName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
    }
}
