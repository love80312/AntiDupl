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
        private readonly List<string> m_workerWarnings = new List<string>();
        private Thread m_workerThread;

        private CoreLib m_core;
        private Options m_options;
        private CoreOptions m_coreOptions;
        private MainSplitContainer m_mainSplitContainer;
        private MainForm m_mainForm;
        private System.Windows.Forms.Timer m_timer;
        private DateTime m_startDateTime;
        private FormWindowState m_mainFormWindowState;

        // Set once the dialog has really been closed. Hiding it (minimize to
        // the tray) also makes ShowDialog return, but the search is still running.
        private bool m_closed = false;

        // The main window layout when the search began. A finished search
        // must leave it exactly as the user arranged it.
        private Rectangle m_mainFormBounds;
        private Orientation m_splitterOrientation;
        private int m_splitterDistance;

        // Optional diagnostics, off by default: create an empty file named
        // layout-trace.on in the user folder to record how the main window and
        // splitter change around a search into layout-trace.log.
        private bool m_layoutTrace;
        private System.Windows.Forms.Timer m_layoutTraceTimer;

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
            CaptureMainFormLayout();
            StartLayoutTrace();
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

        private static InvalidOperationException CreateCoreOperationFailure(string operation)
        {
            Trace.TraceError("AntiDupl core operation '{0}' failed.", operation);
            return new InvalidOperationException(
                Resources.Strings.Current.SearchExecuterForm_CoreOperationFailed);
        }

        private static void EnsureOperation(bool succeeded, string operation)
        {
            if (!succeeded)
                throw CreateCoreOperationFailure(operation);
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

        private void RecordWorkerWarning(string warning)
        {
            if (string.IsNullOrWhiteSpace(warning))
                return;

            lock (m_workerExceptionLock)
                m_workerWarnings.Add(warning);
        }

        private string[] GetWorkerWarnings()
        {
            lock (m_workerExceptionLock)
                return m_workerWarnings.ToArray();
        }

        /// <summary>
        /// Returns the cache directory without creating it. A missing directory
        /// or index is a normal first-run state, not a cache-load failure.
        /// </summary>
        private string GetImageDataBasePath()
        {
            int reducedImageSize = m_coreOptions.advancedOptions.reducedImageSize;
            return Path.Combine(
                Resources.UserPath,
                "images",
                string.Format("{0}x{0}", reducedImageSize));
        }

        private static bool HasImageDataBaseIndex(string databasePath)
        {
            return File.Exists(Path.Combine(databasePath, "index.adi")) ||
                File.Exists(Path.Combine(databasePath, "backup.adi"));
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
                    string databasePath = GetImageDataBasePath();
                    // GetImageDataBasePath is deliberately side-effect free.
                    // An empty directory is not an image database and must not
                    // be passed to the native loader on the first cache-enabled run.
                    if (HasImageDataBaseIndex(databasePath))
                    {
                        m_state = State.LoadImages;
                        if (!m_core.Load(CoreDll.FileType.ImageDataBase, databasePath, false))
                        {
                            // Native loading may have inserted some records before
                            // discovering a damaged data file. Clear that partial
                            // state before continuing without the optional cache.
                            if (!m_core.Clear(CoreDll.FileType.ImageDataBase))
                            {
                                Strings clearStrings = Resources.Strings.Current;
                                throw new InvalidOperationException(string.Format(
                                    clearStrings.SearchExecuterForm_ImageDatabaseClearFailed,
                                    databasePath));
                            }

                            Strings strings = Resources.Strings.Current;
                            RecordWorkerWarning(string.Format(
                                strings.SearchExecuterForm_ImageDatabaseLoadFailedWarning,
                                databasePath));
                        }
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
                    string databasePath = GetImageDataBasePath();
                    try
                    {
                        // Create the directory only when a save is actually needed.
                        Directory.CreateDirectory(databasePath);
                        if (!m_core.Save(CoreDll.FileType.ImageDataBase, databasePath))
                        {
                            Strings strings = Resources.Strings.Current;
                            RecordWorkerWarning(string.Format(
                                strings.SearchExecuterForm_ImageDatabaseSaveFailedWarning,
                                databasePath));
                        }
                    }
                    catch (Exception cacheSaveException)
                    {
                        Trace.TraceWarning(
                            "AntiDupl image analysis cache could not be saved to '{0}': {1}",
                            databasePath,
                            cacheSaveException);
                        Strings strings = Resources.Strings.Current;
                        RecordWorkerWarning(string.Format(
                            strings.SearchExecuterForm_ImageDatabaseSaveFailedWarning,
                            databasePath));
                    }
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
            lock (m_workerExceptionLock)
            {
                m_workerException = null;
                m_workerWarnings.Clear();
            }
            m_timer.Start();
            m_workerThread = new Thread(CoreThreadTask)
            {
                IsBackground = true,
                Name = "AntiDupl search"
            };
            m_workerThread.Start();
            m_stopButton.Enabled = true;
            try
            {
                ShowDialog(m_mainForm);
            }
            finally
            {
                // A modal dialog is not disposed when it closes. Left alone it
                // stays owned by the main window with its handle and controls,
                // so every delete/undo/search made closing the program slower.
                // A merely hidden dialog (tray) is still in use: keep it.
                if (m_closed)
                    Dispose();
            }
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            m_closed = true;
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
                LayoutLog("search finished, before Close");
                Close();
                LayoutLog("after Close");

                // The dialog is closing: stop reacting to main-window resizes
                // before the window is put back, or restoring it would be
                // taken for a user resize.
                m_mainForm.Resize -= new EventHandler(OnMainFormResize);
                m_mainForm.WindowState = m_mainFormWindowState;
                m_mainForm.UpdateCaption();
                m_mainForm.Activate();
                LayoutLog("after WindowState/Activate");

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

                LayoutLog("after UpdateResults");
                RestoreMainFormLayout();
                if (m_mainForm.IsHandleCreated && !m_mainForm.IsDisposed)
                    m_mainForm.BeginInvoke(new Action(RestoreMainFormLayout)); // after pending layout

                if (m_layoutTrace)
                {
                    // Keep recording for a few seconds to catch late changes.
                    m_layoutTraceTimer = new System.Windows.Forms.Timer { Interval = 4000 };
                    m_layoutTraceTimer.Tick += (timerSender, timerArgs) =>
                    {
                        m_layoutTraceTimer.Stop();
                        m_layoutTraceTimer.Dispose();
                        LayoutLog("trace end");
                        StopLayoutTrace();
                    };
                    m_layoutTraceTimer.Start();
                }

                string[] warnings = GetWorkerWarnings();
                if (displayException != null || warnings.Length > 0)
                {
                    StringBuilder message = new StringBuilder();
                    if (displayException != null)
                        message.Append(displayException.Message);

                    foreach (string warning in warnings)
                    {
                        if (message.Length > 0)
                            message.AppendLine().AppendLine();
                        message.Append(warning);
                    }

                    ShowLocalizedMessage(message.ToString());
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

        /// <summary>
        /// Displays an application-localized dialog. MessageBox button captions
        /// follow the Windows UI language, not AntiDupl's selected language.
        /// </summary>
        private void ShowLocalizedMessage(string message)
        {
            Strings strings = Resources.Strings.Current;
            using (Form dialog = new Form())
            using (Font messageFont = MessageDialog.CreateFont())
            {
                dialog.Font = messageFont;
                dialog.Text = Resources.ProductName;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ShowInTaskbar = false;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;
                dialog.ControlBox = true;
                dialog.AutoScaleMode = AutoScaleMode.Dpi;
                dialog.AutoSize = true;
                dialog.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                dialog.Padding = new Padding(16);

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.AutoSize = true;
                layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                layout.Dock = DockStyle.Fill;
                layout.ColumnCount = 1;
                layout.RowCount = 2;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                dialog.Controls.Add(layout);

                Label messageLabel = new Label();
                messageLabel.AutoSize = true;
                messageLabel.Text = message ?? string.Empty;
                messageLabel.MaximumSize = new Size(680, 0);
                messageLabel.Margin = new Padding(4, 4, 4, 16);
                layout.Controls.Add(messageLabel, 0, 0);

                FlowLayoutPanel buttonPanel = new FlowLayoutPanel();
                buttonPanel.AutoSize = true;
                buttonPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                buttonPanel.Dock = DockStyle.Fill;
                buttonPanel.FlowDirection = FlowDirection.RightToLeft;
                buttonPanel.WrapContents = false;
                layout.Controls.Add(buttonPanel, 0, 1);

                Button okButton = new Button();
                okButton.Text = strings.OkButton_Text;
                okButton.AutoSize = true;
                okButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                okButton.MinimumSize = new Size(84, 0);
                okButton.DialogResult = DialogResult.OK;
                buttonPanel.Controls.Add(okButton);

                dialog.AcceptButton = okButton;
                dialog.CancelButton = okButton;
                ThemeColors.Apply(dialog);
                dialog.ShowDialog(m_mainForm);
            }
        }

        private void CaptureMainFormLayout()
        {
            m_mainFormBounds = m_mainForm.WindowState == FormWindowState.Normal ? m_mainForm.Bounds : Rectangle.Empty;
            m_splitterOrientation = m_mainSplitContainer.Orientation;
            m_splitterDistance = m_mainSplitContainer.SplitterDistance;
        }

        private void RestoreMainFormLayout()
        {
            if (m_mainForm.IsDisposed || m_mainForm.WindowState != FormWindowState.Normal)
                return;

            if (!m_mainFormBounds.IsEmpty && m_mainForm.Bounds != m_mainFormBounds)
            {
                LayoutLog("restoring bounds " + m_mainForm.Bounds + " -> " + m_mainFormBounds);
                m_mainForm.Bounds = m_mainFormBounds;
            }

            m_mainSplitContainer.RestoreSplitterDistance(m_splitterOrientation, m_splitterDistance);
            LayoutLog("after RestoreMainFormLayout");
        }

        private string LayoutTracePath(string name)
        {
            return Path.Combine(Resources.UserPath, name);
        }

        private void StartLayoutTrace()
        {
            try
            {
                m_layoutTrace = File.Exists(LayoutTracePath("layout-trace.on"));
            }
            catch (Exception)
            {
                m_layoutTrace = false;
            }
            if (!m_layoutTrace)
                return;

            m_mainForm.SizeChanged += OnMainFormTraceSizeChanged;
            m_mainForm.DpiChanged += OnMainFormTraceDpiChanged;
            LayoutLog("search dialog created");
        }

        private void StopLayoutTrace()
        {
            if (!m_layoutTrace)
                return;

            m_layoutTrace = false;
            m_mainForm.SizeChanged -= OnMainFormTraceSizeChanged;
            m_mainForm.DpiChanged -= OnMainFormTraceDpiChanged;
        }

        private void OnMainFormTraceSizeChanged(object sender, EventArgs e)
        {
            LayoutLog("main form SizeChanged\r\n" + Environment.StackTrace);
        }

        private void OnMainFormTraceDpiChanged(object sender, DpiChangedEventArgs e)
        {
            LayoutLog("main form DpiChanged " + e.DeviceDpiOld + " -> " + e.DeviceDpiNew);
        }

        private void LayoutLog(string what)
        {
            if (!m_layoutTrace)
                return;
            try
            {
                string line = string.Format(
                    "{0:HH:mm:ss.fff} {1} | state={2} bounds={3} client={4} dpi={5} split={6}/{7} splitSize={8}\r\n",
                    DateTime.Now, what, m_mainForm.WindowState, m_mainForm.Bounds, m_mainForm.ClientSize,
                    m_mainForm.DeviceDpi, m_mainSplitContainer.Orientation,
                    m_mainSplitContainer.SplitterDistance, m_mainSplitContainer.Size);
                File.AppendAllText(LayoutTracePath("layout-trace.log"), line);
            }
            catch (Exception)
            {
            }
        }

        private void OnStopButtonClick(Object obj, EventArgs eventArgs)
        {
            if (m_state == State.Search && !m_stopRequested)
            {
                m_stopRequested = true;
                if (!m_core.Stop())
                    RecordWorkerException(CreateCoreOperationFailure("Stop search"));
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
                ActivateOrDispose();
            }
        }

        // The dialog may have been closed while shown again from the tray or
        // after a main-window resize: then nobody else is left to dispose it.
        private void ActivateOrDispose()
        {
            if (m_closed)
                Dispose();
            else
                Activate();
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
            ActivateOrDispose();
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
                        RecordWorkerException(new InvalidOperationException((Resources.Strings.Current ?? new Strings()).CoreError_StopFailed));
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
