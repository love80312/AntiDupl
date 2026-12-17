/*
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
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Threading;
using System.Diagnostics;
using System.IO;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public class SearchExecuterForm : Form
    {
        private enum State
        {
            Start,
            ClearResults,
            ClearTemporary,
            LoadImages,
            Search,
            SetGroup,
            SetHint,
            SaveImages,
            Stopped,
            Finish
        }
        private volatile State m_state = State.Start;
        private volatile bool m_stopRequested;
        private readonly object m_workerExceptionLock = new object();
        private Exception m_workerException;
        private Thread m_workerThread;

        private CoreLib m_core;
        private Options m_options;
        private CoreOptions m_coreOptions;
        private MainSplitContainer m_mainSplitContainer;
        private MainForm m_mainForm;
        private System.Windows.Forms.Timer m_timer;
        private DateTime m_startDateTime;
        private FormWindowState m_mainFormWindowState;

        private Button m_stopButton;
        private Button m_minimizeToTaskbarButton;
        private Button m_minimizeToSystrayButton;
        private ProgressPanel m_progressPanel;
        private NotifyIcon m_notifyIcon;

        public SearchExecuterForm(CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer, MainForm mainForm)
        {
            m_core = core;
            m_options = options;
            m_coreOptions = coreOptions;
            m_mainSplitContainer = mainSplitContainer;
            m_mainForm = mainForm;
            m_mainFormWindowState = m_mainForm.WindowState;
            InitializeComponent();
            ThemeColors.Apply(this);
            UpdateStrings();

            // Use the same measured-content layout as operation progress dialogs.
            // The main form is supplied as the monitor reference so the dialog
            // opens on the monitor that actually contains the application.
            Owner = m_mainForm;
            FitToWorkingArea();

            m_mainForm.Resize += new EventHandler(OnMainFormResize);
        }

        private void InitializeComponent()
        {
            AutoScaleMode = AutoScaleMode.Dpi;

            TableLayoutPanel mainTableLayoutPanel = InitFactory.Layout.Create(1, 2);
            mainTableLayoutPanel.Padding = new Padding(1, 5, 1, 0);
            mainTableLayoutPanel.Dock = DockStyle.Fill;
            mainTableLayoutPanel.AutoSize = true;
            mainTableLayoutPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            mainTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(mainTableLayoutPanel);

            m_progressPanel = new ProgressPanel();
            m_progressPanel.Dock = DockStyle.Fill;
            mainTableLayoutPanel.Controls.Add(m_progressPanel, 0, 0);

            TableLayoutPanel buttonsTableLayoutPanel = InitFactory.Layout.Create(5, 1);
            buttonsTableLayoutPanel.AutoSize = true;
            buttonsTableLayoutPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonsTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            mainTableLayoutPanel.Controls.Add(buttonsTableLayoutPanel, 0, 1);

            m_stopButton = new Button();
            m_stopButton.Click += new EventHandler(OnStopButtonClick);
            m_stopButton.AutoSize = true;
            m_stopButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonsTableLayoutPanel.Controls.Add(m_stopButton, 1, 0);

            m_minimizeToTaskbarButton = new Button();
            m_minimizeToTaskbarButton.Click += new EventHandler(OnMinimizeToTaskbarButtonClick);
            m_minimizeToTaskbarButton.AutoSize = true;
            m_minimizeToTaskbarButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonsTableLayoutPanel.Controls.Add(m_minimizeToTaskbarButton, 2, 0);

            m_minimizeToSystrayButton = new Button();
            m_minimizeToSystrayButton.Click += new EventHandler(OnMinimizeToSystrayButtonClick);
            m_minimizeToSystrayButton.AutoSize = true;
            m_minimizeToSystrayButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonsTableLayoutPanel.Controls.Add(m_minimizeToSystrayButton, 3, 0);

            m_notifyIcon = new NotifyIcon();
            m_notifyIcon.Icon = Resources.Icons.Get();
            m_notifyIcon.Text = Application.ProductName;
            m_notifyIcon.DoubleClick += new EventHandler(OnNotifyIconDoubleClick);

            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            ControlBox = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;

            // The shared layout helper measures the child controls from a clean
            // one-pixel starting size. Do not retain the former fixed 860px width.
            ClientSize = new Size(1, 1);

            m_timer = new System.Windows.Forms.Timer();
            m_timer.Interval = 100;
            m_timer.Tick += new EventHandler(TimerCallback);

            KeyDown += new KeyEventHandler(OnKeyDown);
            FormClosed += OnFormClosed;
        }

        private void FitToWorkingArea()
        {
            ProgressDialogLayout.FitToWorkingArea(
                this,
                (TableLayoutPanel)Controls[0],
                m_mainForm);
        }

        private static void EnsureOperation(bool succeeded, string operation)
        {
            if (!succeeded)
                throw new InvalidOperationException($"The AntiDupl core operation '{operation}' failed.");
        }

        private void RecordWorkerException(Exception exception)
        {
            if (exception == null)
                return;

            lock (m_workerExceptionLock)
            {
                m_workerException = m_workerException == null
                    ? exception
                    : new AggregateException(m_workerException, exception);
            }
        }

        private Exception GetWorkerException()
        {
            lock (m_workerExceptionLock)
                return m_workerException;
        }

        private void CoreThreadTask()
        {
            m_startDateTime = DateTime.Now;
            try
            {
                m_coreOptions.Set(m_core, m_options.onePath);

                m_state = State.ClearResults;
                EnsureOperation(m_core.Clear(CoreDll.FileType.Result), "Clear results");

                m_state = State.ClearTemporary;
                EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");

                if (m_options.useImageDataBase)
                {
                    string databasePath = m_coreOptions.GetImageDataBasePath();
                    if (Directory.Exists(databasePath))
                    {
                        m_state = State.LoadImages;
                        EnsureOperation(m_core.Load(CoreDll.FileType.ImageDataBase, databasePath, false),
                            "Load image database");
                    }
                }

                m_state = State.Search;
                bool searchStarted = m_core.Search();
                if (!searchStarted && !m_stopRequested)
                    EnsureOperation(false, "Start search");

                // Keep the established stop behavior: the core may have produced
                // valid partial results, so group/hint/sort finalization still runs.
                m_state = State.SetGroup;
                EnsureOperation(m_core.ApplyToResult(CoreDll.GlobalActionType.SetGroup), "Build result groups");

                m_state = State.SetHint;
                EnsureOperation(m_core.ApplyToResult(CoreDll.GlobalActionType.SetHint), "Set result hints");

                if (m_options.useImageDataBase)
                {
                    m_state = State.SaveImages;
                    EnsureOperation(m_core.Save(CoreDll.FileType.ImageDataBase,
                        m_coreOptions.GetImageDataBasePath()), "Save image database");
                }

                EnsureOperation(m_core.Clear(CoreDll.FileType.ImageDataBase), "Clear in-memory image database");
                EnsureOperation(m_core.SortResult((CoreDll.SortType)m_options.resultsOptions.sortTypeDefault,
                    m_options.resultsOptions.increasingDefault), "Sort results");

                try
                {
                    CoreStatistic statistic = m_core.GetStatistic();
                    if (statistic != null)
                        LogPerformance(DateTime.Now - m_startDateTime, statistic);
                }
                catch (Exception logException)
                {
                    // Logging is secondary to a completed search, but preserve the
                    // failure so it is visible instead of silently discarding it.
                    RecordWorkerException(logException);
                }
            }
            catch (Exception exception)
            {
                RecordWorkerException(exception);
            }
            finally
            {
                // The UI must not expose the core to another operation until this
                // worker has completed every native call and log write.
                m_state = State.Finish;
            }
        }

        public void Execute()
        {
            m_mainSplitContainer.ClearResults();
            m_state = State.Start;
            m_stopRequested = false;
            m_workerException = null;
            m_timer.Start();
            m_workerThread = new Thread(CoreThreadTask)
            {
                IsBackground = true,
                Name = "AntiDupl search"
            };
            m_workerThread.Start();
            m_stopButton.Enabled = true;
            ShowDialog(m_mainForm);
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            m_timer.Stop();
            m_timer.Dispose();
            m_notifyIcon.Visible = false;
            m_notifyIcon.Dispose();
            m_mainForm.Resize -= new EventHandler(OnMainFormResize);
        }

        void TimerCallback(Object obj, EventArgs eventArgs)
        {
            if (m_state == State.Finish && (m_workerThread == null || m_workerThread.Join(0)))
            {
                m_timer.Stop();
                if (m_notifyIcon.Visible)
                {
                    m_notifyIcon.Visible = false;
                    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
                }
                Close();
                m_mainForm.WindowState = m_mainFormWindowState;
                m_mainForm.UpdateCaption();
                m_mainForm.Activate();

                Exception displayException = GetWorkerException();
                try
                {
                    m_mainSplitContainer.UpdateResults();
                }
                catch (Exception updateException)
                {
                    displayException = displayException == null
                        ? updateException
                        : new AggregateException(displayException, updateException);
                }

                if (displayException != null)
                {
                    MessageBox.Show(m_mainForm,
                        displayException.Message,
                        Application.ProductName,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            else
            {
                StringBuilder builder = new StringBuilder();
                if (m_notifyIcon.Visible || WindowState == FormWindowState.Minimized)
                {
                    builder.Append(Application.ProductName);
                    builder.Append(" - ");
                }
                Strings s = Resources.Strings.Current;
                switch (m_state)
                {
                    case State.Start:
                    case State.ClearResults:
                    case State.ClearTemporary:
                        {
                            m_stopButton.Enabled = false;
                            builder.Append(s.StartFinishForm_ClearTemporary_Text);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.LoadImages:
                        {
                            m_stopButton.Enabled = false;
                            builder.Append(s.StartFinishForm_LoadImages_Text);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.Search:
                        {
                            m_stopButton.Enabled = true;
                            builder.Append(s.SearchExecuterForm_Search);
                            double progress = EstimateSearchProgress();
                            builder.AppendFormat(" ({0})...", ProgressUtils.GetProgressString(progress, m_startDateTime));
                        }
                        break;
                    case State.SetGroup:
                    case State.SetHint:
                        {
                            m_stopButton.Enabled = false;
                            builder.Append(s.SearchExecuterForm_Result);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.SaveImages:
                        {
                            m_stopButton.Enabled = false;
                            builder.Append(s.StartFinishForm_SaveImages_Text);
                            builder.Append("...");
                            EstimateOtherProgress();
                        }
                        break;
                    case State.Stopped:
                        {
                            builder.Append(s.SearchExecuterForm_Stopped);
                            builder.Append("...");
                        }
                        break;
                }
                if (m_notifyIcon.Visible)
                {
                    m_notifyIcon.Text = builder.ToString();
                }
                else if (WindowState == FormWindowState.Minimized)
                {
                    m_mainForm.Text = builder.ToString();
                }
                else
                {
                    Text = builder.ToString();
                    m_mainForm.UpdateCaption();
                }
            }
        }

        private void OnStopButtonClick(Object obj, EventArgs eventArgs)
        {
            if (m_state == State.Search && !m_stopRequested)
            {
                m_stopRequested = true;
                if (!m_core.Stop())
                    RecordWorkerException(new InvalidOperationException("The AntiDupl core could not be stopped."));
                m_state = State.Stopped;
                m_stopButton.Enabled = false;
            }
        }

        private void OnMinimizeToTaskbarButtonClick(Object obj, EventArgs eventArgs)
        {
            m_mainFormWindowState = m_mainForm.WindowState;
            WindowState = FormWindowState.Minimized;
            m_mainForm.WindowState = FormWindowState.Minimized;
        }

        private void OnMainFormResize(Object obj, EventArgs eventArgs)
        {
            if (!Modal)
            {
                m_mainForm.Hide();
                m_mainForm.WindowState = m_mainFormWindowState;
                m_mainForm.Show();
                WindowState = FormWindowState.Normal;
                ShowDialog();
                Activate();
            }
        }

        private void OnMinimizeToSystrayButtonClick(Object obj, EventArgs eventArgs)
        {
            m_mainFormWindowState = m_mainForm.WindowState;
            m_notifyIcon.Visible = true;
            Hide();
            m_mainForm.Hide();
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle;
        }

        private void OnNotifyIconDoubleClick(Object obj, EventArgs eventArgs)
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
            m_notifyIcon.Visible = false;
            m_mainForm.WindowState = m_mainFormWindowState;
            m_mainForm.Show();
            WindowState = FormWindowState.Normal;
            ShowDialog();
            Activate();
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            m_stopButton.Text = s.StopButton_Text;
            m_minimizeToTaskbarButton.Text = s.SearchExecuterForm_MinimizeToTaskbarButton_Text;
            m_minimizeToSystrayButton.Text = s.SearchExecuterForm_MinimizeToSystrayButton_Text;
        }

        private static int ClampDisplayCount(long value)
        {
            if (value <= 0)
                return 0;
            return value >= int.MaxValue ? int.MaxValue : (int)value;
        }

        private double EstimateSearchProgress()
        {
            double progress = 0;
            int total = 0;
            long currentFirstValue = 0;
            long currentSecondValue = 0;
            string path = "";

            CoreStatus mainThreadStatus = m_core.StatusGet(CoreDll.ThreadType.Main, 0);
            if (mainThreadStatus != null)
            {
                total = mainThreadStatus.total;
                if (mainThreadStatus.current > 0)
                {
                    if (m_coreOptions.compareOptions.checkOnEquality)
                    {
                        for (int i = 0; ; i++)
                        {
                            CoreStatus compareThreadStatus = m_core.StatusGet(CoreDll.ThreadType.Compare, i);
                            if (compareThreadStatus == null)
                                break;
                            if (i == 0)
                            {
                                path = compareThreadStatus.path;
                            }
                            currentFirstValue += compareThreadStatus.current;
                            currentSecondValue += compareThreadStatus.total;
                        }
                    }
                    else
                    {
                        currentFirstValue = mainThreadStatus.current;
                        for (int i = 0; ; i++)
                        {
                            CoreStatus collectThreadStatus = m_core.StatusGet(CoreDll.ThreadType.Collect, i);
                            if (collectThreadStatus == null)
                                break;
                            if (i == 0)
                            {
                                path = collectThreadStatus.path;
                            }
                            currentFirstValue += (long)collectThreadStatus.current - collectThreadStatus.total;
                        }
                    }
                }
                else
                {
                    path = mainThreadStatus.path;
                }
            }

            int currentFirst = ClampDisplayCount(currentFirstValue);
            int currentSecond = ClampDisplayCount(currentSecondValue);
            m_progressPanel.UpdateStatus(total, currentFirst, currentSecond, path);

            if (total > 0)
            {
                progress = (double)currentFirst / (double)total;
            }

            return progress;
        }

        private void EstimateOtherProgress()
        {
            CoreStatus status = m_core.StatusGet(CoreDll.ThreadType.Main, 0);
            if (status != null)
                m_progressPanel.UpdateStatus(status.total, status.current, status.current, "");
            else
                m_progressPanel.UpdateStatus(0, 0, 0, "");
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == Keys.Escape)
            {
                if (m_state == State.Search && !m_stopRequested)
                {
                    m_stopRequested = true;
                    if (!m_core.Stop())
                        RecordWorkerException(new InvalidOperationException("The AntiDupl core could not be stopped."));
                    m_state = State.Stopped;
                    m_stopButton.Enabled = false;
                }
            }
            else
            {
                e.Handled = true;
            }
        }

        private void LogPerformance(TimeSpan time, CoreStatistic statistic)
        {
            using StreamWriter writer = File.AppendText(Resources.Logs.Performance);
            writer.WriteLine("---------------------------------------------------------------");
            writer.WriteLine(string.Format("Search start time: {0}", m_startDateTime.ToString()));
            writer.WriteLine(string.Format("Elapsed time: {0}", time.ToString()));
            writer.WriteLine(string.Format("Found {0} of {1} images in {2} folders.", MemoryString(statistic.searchedImageSize), statistic.searchedImageNumber, statistic.scanedFolderNumber));
            writer.WriteLine(string.Format("Processed {0} images.", statistic.comparedImageNumber));
            writer.WriteLine(string.Format("Found {0} defects and {1} duples.", statistic.defectImageNumber, statistic.duplImagePairNumber));
            writer.WriteLine(string.Format("Used {0} load and {1} compare threads.", statistic.collectThreadCount, statistic.compareThreadCount));
            writer.WriteLine(string.Format("Use image database: {0}.", m_options.useImageDataBase));
            writer.WriteLine(string.Format("Use libjpeg-turbo: {0}.", m_coreOptions.advancedOptions.useLibJpegTurbo));

        }

        private string MemoryString(ulong size)
        {
            const ulong KB = 1024;
            const ulong MB = 1024 * 1024;
            const ulong GB = 1024 * 1024 * 1024;
            if (size > GB * 0.977)
                return string.Format("{0:F1} GB", (double)(size) / GB);
            else if (size > MB * 0.977)
                return string.Format("{0:F1} MB", (double)(size) / MB);
            else if (size > KB * 0.977)
                return string.Format("{0:F1} KB", (double)(size) / KB);
            else
                return string.Format("{0} B", size);
        }
    }
}
