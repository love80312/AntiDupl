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
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Displays progress for long-running operations.
    /// </summary>
    public class ProgressForm : Form
    {
        public enum Type
        {
            ApplyAction,
            RenameCurrent,
            MoveCurrentGroup,
            RenameCurrentGroupAs,

            RefreshResults,
            Undo,
            Redo,

            LoadResults,
            SaveResults,

            ClearResults,
            ClearTemporary,

            ClearDatabase,
            LoadImages,
            SaveImages,
        }
        private volatile Type m_type;

        private CoreDll.LocalActionType m_action;
        private CoreDll.TargetType m_target;

        private CoreDll.RenameCurrentType m_renameCurrentType;
        private string m_newFileName;
        private string m_directoryForMove;

        private enum State
        {
            Start,
            Work,
            Stopped,
            Finish
        }
        private volatile State m_state = State.Start;
        private volatile bool m_cancelRequested;
        private readonly object m_workerExceptionLock = new object();
        private Exception m_workerException;
        private Thread m_workerThread;

        private CoreLib m_core;
        private Options m_options;
        private CoreOptions m_coreOptions;
        private MainSplitContainer m_mainSplitContainer;
        private System.Windows.Forms.Timer m_timer;
        private DateTime m_startDateTime;
        /// <summary>Indicates whether the result table must be refreshed.</summary>
        private bool m_updateResults = true;

        // The native action reports failure when no selected result could be
        // changed (equal names, file gone or busy). That is not a core fault.
        private bool m_nothingApplied = false;

        private Button m_cancelButton;
        private ProgressPanel m_progressPanel;
        private TableLayoutPanel m_mainTableLayoutPanel;

        public ProgressForm(Type type, CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer)
        {
            if (type == Type.ApplyAction)
                throw new Exception("Wrong using of ProgressForm type!");
            m_type = type;
            Initialize(core, options, coreOptions, mainSplitContainer);
        }

        public ProgressForm(CoreDll.LocalActionType action, CoreDll.TargetType target, CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer)
        {
            m_type = Type.ApplyAction;
            m_action = action;
            m_target = target;
            Initialize(core, options, coreOptions, mainSplitContainer);
        }

        public ProgressForm(CoreDll.RenameCurrentType renameCurrentType, string newFileName, CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer)
        {
            m_type = Type.RenameCurrent;
            m_renameCurrentType = renameCurrentType;
            m_newFileName = newFileName;
            Initialize(core, options, coreOptions, mainSplitContainer);
        }

        public ProgressForm(Type type, string path, CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer)
        {
            m_type = type;
            if (m_type == Type.MoveCurrentGroup)
                m_directoryForMove = path;
            else if (m_type == Type.RenameCurrentGroupAs)
                m_newFileName = path;
            else
                throw new Exception("Unknown Type for action!");
            Initialize(core, options, coreOptions, mainSplitContainer);
        }

        /// <summary>Initializes the form and its progress controls.</summary>
        private void Initialize(CoreLib core, Options options, CoreOptions coreOptions, MainSplitContainer mainSplitContainer)
        {
            m_core = core;
            m_options = options;
            m_coreOptions = coreOptions;
            m_mainSplitContainer = mainSplitContainer;
            InitializeComponent();
            ThemeColors.Apply(this);
            UpdateStrings();
            Form owner = m_mainSplitContainer.FindForm();
            if (owner != null)
                Owner = owner;
            ProgressDialogLayout.FitToWorkingArea(this, m_mainTableLayoutPanel, owner);
        }

        private void InitializeComponent()
        {
            AutoScaleMode = AutoScaleMode.Dpi;

            m_progressPanel = new ProgressPanel();
            m_cancelButton = new Button();
            m_cancelButton.Click += OnCancelButtonClick;
            m_mainTableLayoutPanel = ProgressDialogLayout.Create(m_progressPanel, m_cancelButton);
            Controls.Add(m_mainTableLayoutPanel);

            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            ControlBox = false;
            MaximizeBox = false;
            MinimizeBox = false;
            KeyPreview = true;
            ClientSize = new Size(820, 88);

            m_timer = new System.Windows.Forms.Timer();
            m_timer.Interval = 100;
            m_timer.Tick += TimerCallback;

            FormClosed += OnFormClosed;
            KeyDown += OnKeyDown;
        }

        /// <summary>Executes the selected operation.</summary>
        public void Execute()
        {
            m_state = State.Start;
            m_cancelRequested = false;
            m_workerException = null;
            m_updateResults = false;
            m_nothingApplied = false;
            m_timer.Start();
            m_workerThread = new Thread(CoreThreadTask)
            {
                IsBackground = true,
                Name = "AntiDupl operation"
            };
            m_workerThread.Start();

            m_cancelButton.Enabled = false;
            try
            {
                ShowDialog();
                if (m_nothingApplied && GetWorkerException() == null)
                    MessageDialog.Show((Resources.Strings.Current ?? new Strings()).ProgressForm_NothingToApply);
            }
            finally
            {
                // A modal dialog is not disposed when it closes. Left alone it
                // stays owned by the main window with its handle and controls,
                // so every delete/undo/search made closing the program slower.
                Dispose();
            }
        }

        private static void EnsureOperation(bool succeeded, string operation)
        {
            if (!succeeded)
                throw new InvalidOperationException(
                    string.Format((Resources.Strings.Current ?? new Strings()).CoreOperationFailed, operation));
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

        /// <summary>Executes the operation on its worker thread.</summary>
        private void CoreThreadTask()
        {
            m_startDateTime = DateTime.Now;
            try
            {
                m_state = State.Work;
                m_coreOptions.Set(m_core, m_options.onePath);
                switch (m_type)
                {
                    case Type.ApplyAction:
                        m_updateResults = true;
                        bool applySucceeded = m_core.ApplyToResult(m_action, m_target);
                        m_updateResults = applySucceeded || m_cancelRequested;
                        m_nothingApplied = !applySucceeded && !m_cancelRequested;
                        m_type = Type.ClearTemporary;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                        break;
                    case Type.RenameCurrent:
                        m_updateResults = true;
                        bool renameSucceeded = m_core.RenameCurrent(m_renameCurrentType, m_newFileName);
                        m_updateResults = renameSucceeded;
                        EnsureOperation(m_updateResults, "Rename current image");
                        m_type = Type.ClearTemporary;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                        break;
                    case Type.MoveCurrentGroup:
                        m_updateResults = true;
                        bool moveSucceeded = m_core.MoveCurrentGroup(m_directoryForMove);
                        m_updateResults = moveSucceeded;
                        EnsureOperation(m_updateResults, "Move current group");
                        m_type = Type.ClearTemporary;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                        break;
                    case Type.RenameCurrentGroupAs:
                        m_updateResults = true;
                        bool renameGroupSucceeded = m_core.RenameCurrentGroupAs(m_newFileName);
                        m_updateResults = renameGroupSucceeded;
                        EnsureOperation(m_updateResults, "Rename current group");
                        m_type = Type.ClearTemporary;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                        break;
                    case Type.RefreshResults:
                        m_updateResults = true;
                        bool refreshSucceeded = m_core.ApplyToResult(CoreDll.GlobalActionType.Refresh);
                        m_updateResults = refreshSucceeded || m_cancelRequested;
                        EnsureOperation(m_updateResults || m_cancelRequested, "Refresh results");
                        m_type = Type.ClearTemporary;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                        break;
                    case Type.Undo:
                        m_updateResults = true;
                        bool undoSucceeded = m_core.ApplyToResult(CoreDll.GlobalActionType.Undo);
                        m_updateResults = undoSucceeded;
                        EnsureOperation(m_updateResults, "Undo result action");
                        break;
                    case Type.Redo:
                        m_updateResults = true;
                        bool redoSucceeded = m_core.ApplyToResult(CoreDll.GlobalActionType.Redo);
                        m_updateResults = redoSucceeded;
                        EnsureOperation(m_updateResults, "Redo result action");
                        break;
                    case Type.LoadResults:
                        m_updateResults = true;
                        m_type = Type.ClearResults;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Result), "Clear results");
                        m_type = Type.ClearTemporary;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                        m_type = Type.LoadResults;
                        EnsureOperation(m_core.Load(CoreDll.FileType.Result, m_options.GetResultsFileName(),
                            m_options.checkResultsAtLoading), "Load results");
                        m_updateResults = true;
                        break;
                    case Type.SaveResults:
                        EnsureOperation(m_core.Save(CoreDll.FileType.Result, m_options.GetResultsFileName()), "Save results");
                        m_updateResults = false;
                        break;
                    case Type.ClearDatabase:
                        m_type = Type.LoadImages;
                        EnsureOperation(m_core.Load(CoreDll.FileType.ImageDataBase,
                            m_coreOptions.GetImageDataBasePath(), true), "Clear image database");
                        m_updateResults = false;
                        break;
                    case Type.ClearResults:
                        m_updateResults = true;
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Result), "Clear results");
                        break;
                    case Type.ClearTemporary:
                        EnsureOperation(m_core.Clear(CoreDll.FileType.Temporary), "Clear temporary data");
                        m_updateResults = false;
                        break;
                    case Type.LoadImages:
                        EnsureOperation(m_core.Load(CoreDll.FileType.ImageDataBase,
                            m_coreOptions.GetImageDataBasePath(), false), "Load image database");
                        m_updateResults = false;
                        break;
                    case Type.SaveImages:
                        EnsureOperation(m_core.Save(CoreDll.FileType.ImageDataBase,
                            m_coreOptions.GetImageDataBasePath()), "Save image database");
                        m_updateResults = false;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(m_type), m_type, "Unknown progress operation.");
                }
            }
            catch (Exception exception)
            {
                RecordWorkerException(exception);
            }
            finally
            {
                m_state = State.Finish;
            }
        }

        private void OnFormClosed(object sender, FormClosedEventArgs e)
        {
            m_timer.Stop();
            m_timer.Dispose();

            Exception displayException = GetWorkerException();
            if (m_updateResults)
            {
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
            }

            if (displayException != null)
            {
                MessageDialog.Show(this,
                    displayException.Message,
                    Application.ProductName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void OnCancelButtonClick(Object obj, EventArgs eventArgs)
        {
            if (m_state == State.Work && !m_cancelRequested)
            {
                m_cancelRequested = true;
                if (!m_core.Stop())
                    RecordWorkerException(new InvalidOperationException((Resources.Strings.Current ?? new Strings()).CoreError_StopFailed));
                m_state = State.Stopped;
                m_cancelButton.Enabled = false;
            }
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;
            m_cancelButton.Text = s.CancelButton_Text;
        }

        private void TimerCallback(Object obj, EventArgs eventArgs)
        {
            if (m_state == State.Finish && (m_workerThread == null || m_workerThread.Join(0)))
            {
                Close();
            }
            else
            {
                StringBuilder builder = new StringBuilder();
                Strings s = Resources.Strings.Current;
                switch (m_state)
                {
                    case State.Start:
                    case State.Work:
                        {
                            switch (m_type)
                            {
                                case Type.ApplyAction:
                                    switch (m_action)
                                    {
                                        case CoreDll.LocalActionType.DeleteDefect:
                                            builder.Append(s.ProgressForm_DeleteDefect);
                                            break;
                                        case CoreDll.LocalActionType.DeleteFirst:
                                            builder.Append(s.ProgressForm_DeleteFirst);
                                            break;
                                        case CoreDll.LocalActionType.DeleteSecond:
                                            builder.Append(s.ProgressForm_DeleteSecond);
                                            break;
                                        case CoreDll.LocalActionType.DeleteBoth:
                                            builder.Append(s.ProgressForm_DeleteBoth);
                                            break;
                                        case CoreDll.LocalActionType.PerformHint:
                                            builder.Append(s.ProgressForm_PerformHint);
                                            break;
                                        case CoreDll.LocalActionType.Mistake:
                                            builder.Append(s.ProgressForm_Mistake);
                                            break;
                                        case CoreDll.LocalActionType.RenameFirstToSecond:
                                        case CoreDll.LocalActionType.RenameSecondToFirst:
                                            builder.Append(s.ProgressForm_RenameCurrent);
                                            break;
                                    }
                                    m_cancelButton.Enabled = true;
                                    break;
                                case Type.RenameCurrent:
                                    builder.Append(s.ProgressForm_RenameCurrent);
                                    m_cancelButton.Enabled = false;
                                    break;
                                case Type.RefreshResults:
                                    builder.Append(s.ProgressForm_RefreshResults);
                                    m_cancelButton.Enabled = true;
                                    break;
                                case Type.Undo:
                                    builder.Append(s.ProgressForm_Undo);
                                    m_cancelButton.Enabled = false;
                                    break;
                                case Type.Redo:
                                    builder.Append(s.ProgressForm_Redo);
                                    m_cancelButton.Enabled = false;
                                    break;
                                case Type.LoadResults:
                                    builder.Append(s.StartFinishForm_LoadResults_Text);
                                    m_cancelButton.Enabled = true;
                                    break;
                                case Type.SaveResults:
                                    builder.Append(s.StartFinishForm_SaveResults_Text);
                                    m_cancelButton.Enabled = true;
                                    break;
                                case Type.ClearResults:
                                    builder.Append(s.StartFinishForm_ClearTemporary_Text);
                                    m_cancelButton.Enabled = false;
                                    break;
                                case Type.ClearTemporary:
                                    builder.Append(s.StartFinishForm_ClearTemporary_Text);
                                    m_cancelButton.Enabled = false;
                                    break;
                                case Type.ClearDatabase:
                                    builder.Append(s.StartFinishForm_LoadImages_Text);
                                    m_cancelButton.Enabled = false;
                                    break;
                                case Type.LoadImages:
                                    builder.Append(s.StartFinishForm_LoadImages_Text);
                                    m_cancelButton.Enabled = true;
                                    break;
                                case Type.SaveImages:
                                    builder.Append(s.StartFinishForm_SaveImages_Text);
                                    m_cancelButton.Enabled = false;
                                    break;
                            }

                            CoreStatus status = m_core.StatusGet(CoreDll.ThreadType.Main, 0);
                            if (status != null)
                            {
                                double progress = status.total > 0 ? ((double)status.current) / status.total : 0;
                                builder.AppendFormat(" ({0})...", ProgressUtils.GetProgressString(progress, m_startDateTime));
                                m_progressPanel.UpdateStatus(status.total, status.current, status.current, status.path);
                            }
                            else
                            {
                                m_progressPanel.UpdateStatus(0, 0, 0, "");
                            }
                        }
                        break;
                    case State.Stopped:
                        {
                            builder.Append(s.CancelButton_Text);
                            builder.Append("...");
                        }
                        break;
                }
                Text = builder.ToString();
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == Keys.Escape)
            {
                if (m_state == State.Work && !m_cancelRequested)
                {
                    m_cancelRequested = true;
                    if (!m_core.Stop())
                        RecordWorkerException(new InvalidOperationException((Resources.Strings.Current ?? new Strings()).CoreError_StopFailed));
                    m_state = State.Stopped;
                    m_cancelButton.Enabled = false;
                }
            }
            else
            {
                e.Handled = true;
            }
        }
    }
}
