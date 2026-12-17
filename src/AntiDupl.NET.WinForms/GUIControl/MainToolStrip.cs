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
using System.Windows.Forms;
using System.Drawing;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;
using AntiDupl.NET.Core.Enums;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Main command bar. Frequently used search and comparison controls are
    /// grouped together; result actions remain available when their view mode
    /// supports them. Items overflow instead of being compressed or clipped.
    /// </summary>
    public class MainToolStrip : ToolStrip
    {
        private CoreLib m_core;
        private Options m_options;
        private CoreOptions m_coreOptions;
        private MainMenu m_mainMenu;
        private MainForm m_mainForm;
        private MainSplitContainer m_mainSplitContainer;

        private ToolStripButton m_profileOpenButton;
        private ToolStripButton m_profileSaveAsButton;

        private ToolStripButton m_startButton;
        private ToolStripButton m_refreshButton;
        private ToolStripButton m_pathsButton;
        private ToolStripButton m_optionsButton;
        private ToolStripComboBox m_thresholdDifferenceComboBox;
        private ToolStripComboBox m_algorithmComparingComboBox;

        // Dinov2 keeps its enum slot for compatibility but is not an option in
        // this CPU-only branch.
        private static readonly AlgorithmComparing[] ALGORITHMS =
        {
            AlgorithmComparing.SquaredSum,
            AlgorithmComparing.SSIM,
            AlgorithmComparing.LocalColor,
            AlgorithmComparing.BlockSSIM,
            AlgorithmComparing.Hybrid
        };

        private AlgorithmComparing m_thresholdAlgorithm;
        private bool m_settingItems;
        private ResultsOptions.HighlightDifferenceChangeHandler m_highlightDifferenceHandler;

        private ToolStripButton m_undoButton;
        private ToolStripButton m_redoButton;

        private ToolStripButton m_mistakeButton;
        private ToolStripButton m_performHintButton;
        private ToolStripButton m_deleteFirstButton;
        private ToolStripButton m_deleteSecondButton;
        private ToolStripButton m_deleteBothButton;
        private ToolStripButton m_deleteDefectButton;

        private ToolStripButton m_highlightButton;
        private ToolStripButton m_helpButton;

        public MainToolStrip(CoreLib core, Options options, CoreOptions coreOptions, MainMenu mainMenu, MainForm mainForm, MainSplitContainer mainSplitContainer)
        {
            m_core = core;
            m_options = options;
            m_coreOptions = coreOptions;
            m_mainMenu = mainMenu;
            m_mainForm = mainForm;
            m_mainSplitContainer = mainSplitContainer;
            InitializeComponents();
            UpdateStrings();
            UpdateResults();
            OnOptionsChanged();
            SetViewMode(m_options.resultsOptions.viewMode);
        }

        private int ScaleForDpi(int logicalPixels)
        {
            int dpi = DeviceDpi > 0 ? DeviceDpi : 96;
            return Math.Max(1, (int)Math.Round(logicalPixels * dpi / 96.0));
        }

        private void InitializeComponents()
        {
            Visible = m_options.mainFormOptions.toolStripView;
            RenderMode = ToolStripRenderMode.System;
            ThemedToolStripRenderer renderer = new ThemedToolStripRenderer();
            Renderer = renderer;
            BackColor = ThemeColors.ToolStripBackground;
            ForeColor = ThemeColors.Text;
            GripStyle = ToolStripGripStyle.Hidden;
            LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;
            CanOverflow = true;
            ShowItemToolTips = true;
            AutoSize = true;
            Padding = new Padding(8, 3, 8, 3);
            ImageScalingSize = new Size(ScaleForDpi(20), ScaleForDpi(20));

            // Without it a ToolStrip only activates an inactive window on the
            // first click, and the button needs a second one.
            AllowClickThrough = true;

            m_profileOpenButton = CreateCommandButton("ProfileOpenButton", m_mainMenu.ProfileOpenAction);
            m_profileSaveAsButton = CreateCommandButton("ProfileSaveAsButton", m_mainMenu.ProfileSaveAsAction);

            m_startButton = CreateCommandButton("StartButton", m_mainMenu.StartSearchAction);
            m_refreshButton = CreateCommandButton("RefreshButton", m_mainMenu.RefreshResultsAction);
            m_pathsButton = CreateCommandButton("PathsButton", m_mainMenu.PathsAction);
            m_optionsButton = CreateCommandButton("OptionsButton", m_mainMenu.OptionsAction);

            m_thresholdDifferenceComboBox = new ToolStripComboBox();
            m_thresholdDifferenceComboBox.AutoSize = false;
            m_thresholdDifferenceComboBox.Size = new Size(ScaleForDpi(78), ScaleForDpi(28));
            m_thresholdDifferenceComboBox.Margin = new Padding(3, 2, 3, 2);
            m_thresholdDifferenceComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            m_thresholdDifferenceComboBox.FlatStyle = FlatStyle.Flat;
            m_thresholdDifferenceComboBox.SelectedIndexChanged += new EventHandler(OnThresholdDifferenceChanged);
            FillThresholds(m_coreOptions.compareOptions.algorithmComparing);
            UpdateThresholdWidth();

            m_algorithmComparingComboBox = new ToolStripComboBox();
            m_algorithmComparingComboBox.AutoSize = false;
            m_algorithmComparingComboBox.Size = new Size(ScaleForDpi(112), ScaleForDpi(28));
            m_algorithmComparingComboBox.Margin = new Padding(3, 2, 3, 2);
            m_algorithmComparingComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            m_algorithmComparingComboBox.FlatStyle = FlatStyle.Flat;
            m_algorithmComparingComboBox.SelectedIndexChanged += new EventHandler(OnAlgorithmComparingChanged);

            m_undoButton = CreateCommandButton("UndoButton", m_mainMenu.UndoAction);
            m_redoButton = CreateCommandButton("RedoButton", m_mainMenu.RedoAction);

            m_mistakeButton = InitFactory.ToolButton.Create("MistakesButton", CoreDll.LocalActionType.Mistake, MakeAction);
            m_performHintButton = InitFactory.ToolButton.Create("PerformHintButton", CoreDll.LocalActionType.PerformHint, MakeAction);

            m_deleteFirstButton = InitFactory.ToolButton.Create("DeleteFirstsVerticalButton", CoreDll.LocalActionType.DeleteFirst, MakeAction);
            m_deleteSecondButton = InitFactory.ToolButton.Create("DeleteSecondsVerticalButton", CoreDll.LocalActionType.DeleteSecond, MakeAction);
            m_deleteBothButton = InitFactory.ToolButton.Create("DeleteBothesVerticalButton", CoreDll.LocalActionType.DeleteBoth, MakeAction);
            m_deleteDefectButton = InitFactory.ToolButton.Create("DeleteDefectsVerticalButton", CoreDll.LocalActionType.DeleteDefect, MakeAction);
            ConfigureCommandButton(m_mistakeButton);
            ConfigureCommandButton(m_performHintButton);
            ConfigureCommandButton(m_deleteFirstButton);
            ConfigureCommandButton(m_deleteSecondButton);
            ConfigureCommandButton(m_deleteBothButton);
            ConfigureCommandButton(m_deleteDefectButton);

            m_highlightButton = CreateCommandButton("HighlightButton.png", OnHighlightButtonClicked);
            m_highlightButton.CheckOnClick = true;
            renderer.FramedWhenChecked = m_highlightButton;
            m_highlightButton.Checked = m_options.resultsOptions.HighlightDifference;
            m_highlightDifferenceHandler = delegate
            {
                if (m_highlightButton != null && !m_highlightButton.IsDisposed)
                    m_highlightButton.Checked = m_options.resultsOptions.HighlightDifference;
            };
            m_options.resultsOptions.OnHighlightDifferenceChange += m_highlightDifferenceHandler;

            m_helpButton = CreateCommandButton("HelpButton", m_mainMenu.HelpAction);

            Resources.Strings.OnCurrentChange += new Resources.Strings.CurrentChangeHandler(UpdateStrings);
            m_options.mainFormOptions.OnToolStripVisibleChange += new Options.VisibleChangeHandler(OnVisibleChanged);
            m_options.OnChange += new Options.ChangeHandler(OnOptionsChanged);
            m_mainSplitContainer.OnUpdateResults += new MainSplitContainer.UpdateResultsHandler(UpdateResults);
            m_mainSplitContainer.OnSelectedResultsChanged += new MainSplitContainer.SelectedResultsChangedHandler(OnSelectedResultsChanged);
            m_options.resultsOptions.OnViewModeChange += new ResultsOptions.ViewModeChangeHandler(SetViewMode);

            UpdateItemMetrics();
        }

        private ToolStripButton CreateCommandButton(string imageName, EventHandler action)
        {
            ToolStripButton button = InitFactory.ToolButton.Create(imageName, null, action);
            ConfigureCommandButton(button);
            return button;
        }

        private void ConfigureCommandButton(ToolStripButton button)
        {
            if (button == null)
                return;
            button.AutoSize = true;
            button.DisplayStyle = ToolStripItemDisplayStyle.Image;
            button.Margin = new Padding(2, 2, 2, 2);
            button.Padding = new Padding(4, 3, 4, 3);
            button.Overflow = ToolStripItemOverflow.AsNeeded;
        }

        private void UpdateItemMetrics()
        {
            ImageScalingSize = new Size(ScaleForDpi(20), ScaleForDpi(20));
            int comboHeight = ScaleForDpi(28);
            if (m_thresholdDifferenceComboBox != null)
                m_thresholdDifferenceComboBox.Height = comboHeight;
            if (m_algorithmComparingComboBox != null)
                m_algorithmComparingComboBox.Height = comboHeight;
            UpdateThresholdWidth();
            if (m_algorithmComparingComboBox != null && m_algorithmComparingComboBox.Items.Count > 0)
                RefreshAlgorithmItems(Resources.Strings.Current);
            PerformLayout();
        }

        private void UpdateThresholdWidth()
        {
            if (m_thresholdDifferenceComboBox == null)
                return;
            ComboBox combo = m_thresholdDifferenceComboBox.ComboBox;
            int textWidth = TextRenderer.MeasureText("100.00 %", combo.Font).Width;
            int width = Math.Max(ScaleForDpi(76), textWidth + ScaleForDpi(22));
            m_thresholdDifferenceComboBox.Size = new Size(width, ScaleForDpi(28));
            combo.DropDownWidth = width;
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            UpdateItemMetrics();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (m_thresholdDifferenceComboBox != null)
                UpdateItemMetrics();
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            m_profileOpenButton.ToolTipText = s.MainMenu_File_OpenProfileMenuItem_Text;
            m_profileSaveAsButton.ToolTipText = s.MainMenu_File_SaveProfileAsMenuItem_Text;

            m_startButton.ToolTipText = s.MainMenu_Search_StartMenuItem_Text;
            m_refreshButton.ToolTipText = s.MainMenu_Search_RefreshResultsMenuItem_Text;
            m_pathsButton.ToolTipText = s.MainMenu_Search_PathsMenuItem_Text;
            m_optionsButton.ToolTipText = s.MainMenu_Search_OptionsMenuItem_Text;
            m_thresholdDifferenceComboBox.ToolTipText = s.CoreOptionsForm_ThresholdDifferenceLabeledComboBox_Text;
            m_algorithmComparingComboBox.ToolTipText = s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_Text;

            m_undoButton.ToolTipText = s.MainMenu_Edit_UndoMenuItem_Text;
            m_redoButton.ToolTipText = s.MainMenu_Edit_RedoMenuItem_Text;

            m_mistakeButton.ToolTipText = s.ResultsListViewContextMenu_MistakeItem_Text;
            m_performHintButton.ToolTipText = s.ResultsListViewContextMenu_PerformHintItem_Text;
            m_deleteFirstButton.ToolTipText = s.ResultsListViewContextMenu_DeleteFirstItem_Text;
            m_deleteSecondButton.ToolTipText = s.ResultsListViewContextMenu_DeleteSecondItem_Text;
            m_deleteBothButton.ToolTipText = s.ResultsListViewContextMenu_DeleteBothItem_Text;
            m_deleteDefectButton.ToolTipText = s.ResultsListViewContextMenu_DeleteDefectItem_Text;

            m_highlightButton.ToolTipText = s.CoreOptionsForm_HighlightDifferenceCheckBox_Text;
            m_helpButton.ToolTipText = s.MainMenu_Help_HelpMenuItem_Text;

            RefreshAlgorithmItems(s);
        }

        private static string AlgorithmDisplayName(Strings strings, AlgorithmComparing algorithm)
        {
            switch (algorithm)
            {
                case AlgorithmComparing.SquaredSum:
                    return strings.CoreOptionsForm_AlgorithmComparingLabeledComboBox_SquaredSum;
                case AlgorithmComparing.SSIM:
                    return "SSIM";
                case AlgorithmComparing.LocalColor:
                    return strings.CoreOptionsForm_AlgorithmComparingLabeledComboBox_LocalColor;
                case AlgorithmComparing.BlockSSIM:
                    return strings.CoreOptionsForm_AlgorithmComparingLabeledComboBox_BlockSSIM;
                case AlgorithmComparing.Hybrid:
                    return strings.CoreOptionsForm_AlgorithmComparingLabeledComboBox_Hybrid;
                default:
                    return algorithm.ToString();
            }
        }

        /// <summary>
        /// Rebuilds the implemented algorithm names and measures the widest
        /// translated item. The selected algorithm is restored by enum identity.
        /// </summary>
        private void RefreshAlgorithmItems(Strings strings)
        {
            if (m_algorithmComparingComboBox == null)
                return;

            AlgorithmComparing selectedAlgorithm = m_coreOptions.compareOptions.algorithmComparing;
            bool previousSettingState = m_settingItems;
            m_settingItems = true;
            m_algorithmComparingComboBox.Items.Clear();

            int selectedIndex = -1;
            int index = 0;
            foreach (AlgorithmComparing algorithm in ALGORITHMS)
            {
                m_algorithmComparingComboBox.Items.Add(AlgorithmDisplayName(strings, algorithm));
                if (algorithm == selectedAlgorithm)
                    selectedIndex = index;
                ++index;
            }

            m_algorithmComparingComboBox.SelectedIndex = selectedIndex;
            m_settingItems = previousSettingState;

            ComboBox list = m_algorithmComparingComboBox.ComboBox;
            int widest = 0;
            foreach (object item in list.Items)
                widest = Math.Max(widest, TextRenderer.MeasureText(item.ToString(), list.Font).Width);

            int width = widest + SystemInformation.VerticalScrollBarWidth + ScaleForDpi(18);
            list.DropDownWidth = width;
            m_algorithmComparingComboBox.Size = new Size(Math.Max(ScaleForDpi(112), width), ScaleForDpi(28));
        }

        private void OnVisibleChanged(bool visible)
        {
            Visible = visible;
            m_mainForm.Controls.SetChildIndex(this, 1);
        }

        private void UpdateResults()
        {
            OnSelectedResultsChanged();
        }

        private void MakeAction(object sender, EventArgs e)
        {
            ToolStripItem item = (ToolStripItem)sender;
            CoreDll.LocalActionType action = (CoreDll.LocalActionType)item.Tag;
            m_mainSplitContainer.resultsListView.MakeAction(action, CoreDll.TargetType.Selected);
        }

        private void OnSelectedResultsChanged()
        {
            bool mistake = m_core.CanApply(CoreDll.ActionEnableType.Any);
            bool performHint = m_core.CanApply(CoreDll.ActionEnableType.PerformHint);
            bool duplPair = m_core.CanApply(CoreDll.ActionEnableType.DuplPair);
            bool defect = m_core.CanApply(CoreDll.ActionEnableType.Defect);

            m_mistakeButton.Enabled = mistake;
            m_performHintButton.Enabled = performHint;
            m_deleteFirstButton.Enabled = duplPair;
            m_deleteSecondButton.Enabled = duplPair;
            m_deleteBothButton.Enabled = duplPair;
            m_deleteDefectButton.Enabled = defect;

            m_undoButton.Enabled = m_core.CanApply(CoreDll.ActionEnableType.Undo);
            m_redoButton.Enabled = m_core.CanApply(CoreDll.ActionEnableType.Redo);
        }

        private void OnOptionsChanged()
        {
            m_mistakeButton.Enabled = m_coreOptions.advancedOptions.mistakeDataBase &&
                 m_core.CanApply(CoreDll.ActionEnableType.Any);

            // Existing per-algorithm thresholds are retained. Only selecting a
            // different algorithm from this bar chooses that algorithm's default.
            AlgorithmComparing algorithm = m_coreOptions.compareOptions.algorithmComparing;
            double threshold = m_coreOptions.compareOptions.thresholdDifference;
            m_settingItems = true;
            m_algorithmComparingComboBox.SelectedIndex = Array.IndexOf(ALGORITHMS, algorithm);
            if (algorithm != m_thresholdAlgorithm)
                FillThresholds(algorithm);
            CoreOptionsForm.SelectThreshold(m_thresholdDifferenceComboBox.ComboBox, threshold);
            m_settingItems = false;
        }

        private void FillThresholds(AlgorithmComparing algorithm)
        {
            m_thresholdAlgorithm = algorithm;
            CoreOptionsForm.FillThresholds(m_thresholdDifferenceComboBox.ComboBox, algorithm);
        }

        public void SetViewMode(ResultsOptions.ViewMode viewMode)
        {
            // SetViewMode reuses all command controls. Dispose the temporary
            // separators from the previous arrangement before rebuilding it.
            ToolStripImageHelper.ClearOwnedSeparators(Items);
            Items.Clear();

            // File/profile actions.
            Items.Add(m_profileOpenButton);
            Items.Add(m_profileSaveAsButton);
            Items.Add(new ToolStripSeparator());

            // Primary search workflow.
            Items.Add(m_startButton);
            Items.Add(m_refreshButton);
            Items.Add(m_pathsButton);
            Items.Add(m_optionsButton);
            Items.Add(new ToolStripSeparator());

            // The method and its threshold are adjacent and visually grouped.
            Items.Add(m_algorithmComparingComboBox);
            Items.Add(m_thresholdDifferenceComboBox);
            Items.Add(new ToolStripSeparator());

            // Result navigation and reversible actions.
            Items.Add(m_undoButton);
            Items.Add(m_redoButton);
            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable || viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                Items.Add(new ToolStripSeparator());
                Items.Add(m_mistakeButton);
                Items.Add(m_performHintButton);
                Items.Add(new ToolStripSeparator());
                Items.Add(m_deleteFirstButton);
                Items.Add(m_deleteSecondButton);
                Items.Add(m_deleteBothButton);
                Items.Add(m_deleteDefectButton);
            }
            Items.Add(new ToolStripSeparator());
            Items.Add(m_highlightButton);
            Items.Add(m_helpButton);

            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                ToolStripImageHelper.SetOwnedImage(m_deleteDefectButton, Resources.Images.Get("DeleteDefectsVerticalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteFirstButton, Resources.Images.Get("DeleteFirstsVerticalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteSecondButton, Resources.Images.Get("DeleteSecondsVerticalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteBothButton, Resources.Images.Get("DeleteBothesVerticalButton"));
            }
            if (viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                ToolStripImageHelper.SetOwnedImage(m_deleteDefectButton, Resources.Images.Get("DeleteDefectsHorizontalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteFirstButton, Resources.Images.Get("DeleteFirstsHorizontalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteSecondButton, Resources.Images.Get("DeleteSecondsHorizontalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteBothButton, Resources.Images.Get("DeleteBothesHorizontalButton"));
            }

            UpdateItemMetrics();
        }

        private void OnHighlightButtonClicked(object sender, EventArgs e)
        {
            m_options.resultsOptions.HighlightDifference = m_highlightButton.Checked;
            m_options.resultsOptions.RaiseEventOnHighlightDifferenceChange();
        }

        private void OnThresholdDifferenceChanged(object sender, EventArgs e)
        {
            if (m_settingItems || m_thresholdDifferenceComboBox.SelectedIndex < 0)
                return;
            m_coreOptions.compareOptions.thresholdDifference = CoreOptionsForm.SelectedThreshold(m_thresholdDifferenceComboBox.ComboBox);
        }

        private void OnAlgorithmComparingChanged(object sender, EventArgs e)
        {
            if (m_settingItems || m_algorithmComparingComboBox.SelectedIndex < 0)
                return;
            AlgorithmComparing algorithm = ALGORITHMS[m_algorithmComparingComboBox.SelectedIndex];
            m_coreOptions.compareOptions.algorithmComparing = algorithm;
            if (algorithm != m_thresholdAlgorithm)
            {
                m_settingItems = true;
                FillThresholds(algorithm);
                m_settingItems = false;
                CoreOptionsForm.SelectThreshold(m_thresholdDifferenceComboBox.ComboBox, CoreOptionsForm.ThresholdDefault(algorithm));
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Resources.Strings.OnCurrentChange -= new Resources.Strings.CurrentChangeHandler(UpdateStrings);
                if (m_options != null)
                {
                    m_options.mainFormOptions.OnToolStripVisibleChange -= new Options.VisibleChangeHandler(OnVisibleChanged);
                    m_options.OnChange -= new Options.ChangeHandler(OnOptionsChanged);
                    m_options.resultsOptions.OnViewModeChange -= new ResultsOptions.ViewModeChangeHandler(SetViewMode);
                    if (m_highlightDifferenceHandler != null)
                        m_options.resultsOptions.OnHighlightDifferenceChange -= m_highlightDifferenceHandler;
                }
                if (m_mainSplitContainer != null)
                {
                    m_mainSplitContainer.OnUpdateResults -= new MainSplitContainer.UpdateResultsHandler(UpdateResults);
                    m_mainSplitContainer.OnSelectedResultsChanged -= new MainSplitContainer.SelectedResultsChangedHandler(OnSelectedResultsChanged);
                }

                ToolStripButton[] imageButtons =
                {
                    m_profileOpenButton, m_profileSaveAsButton, m_startButton, m_refreshButton,
                    m_pathsButton, m_optionsButton, m_undoButton, m_redoButton, m_mistakeButton,
                    m_performHintButton, m_deleteFirstButton, m_deleteSecondButton, m_deleteBothButton,
                    m_deleteDefectButton, m_highlightButton, m_helpButton
                };
                foreach (ToolStripButton button in imageButtons)
                    ToolStripImageHelper.ClearOwnedImage(button);
            }
            base.Dispose(disposing);
        }
    }
}
