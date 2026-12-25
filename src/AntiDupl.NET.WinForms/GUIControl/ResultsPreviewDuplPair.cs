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
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using System.IO;
using System.Threading;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Панель которая включает в себя две панели с просмотра изображений и панель инструментов для работы с дубликатами изображений.
    /// </summary>
    public class ResultsPreviewDuplPair : ResultsPreviewBase
    {
        private ImagePreviewPanel m_firstImagePreviewPanel;
        private ImagePreviewPanel m_secondImagePreviewPanel;
        private ToolStripButton m_deleteFirstButton;
        private ToolStripButton m_deleteSecondButton;
        private ToolStripButton m_renameFirstToSecondButton;
        private ToolStripButton m_renameSecondToFirstButton;
        private ToolStripButton m_deleteBothButton;
        private ToolStripButton m_mistakeButton;
        private ToolStripButton m_openBothFoldersButton;
        private ToolStripButton m_openBothImagesButton;
        private ToolStripButton m_openExternDiffImagesButton;
        private ToolStripButton m_openExternDiffImages2Button;

        private struct RegionWithSimilarity
        {
            public List<int> fragmentIndices;
            public float similarity;

            public RegionWithSimilarity(List<int> fragmentIndices, float similarity)
            {
                this.fragmentIndices = fragmentIndices;
                this.similarity = similarity;
            }
        }

        public ResultsPreviewDuplPair(CoreLib core, Options options, CoreOptions coreOptions, ResultsListView resultsListView)
            : base(core, options, coreOptions, resultsListView)
        {
            InitializeComponents();
            UpdateStrings();
            Resources.Strings.OnCurrentChange += new Resources.Strings.CurrentChangeHandler(UpdateStrings);
            OnOptionsChanged();
            m_options.OnChange += new Options.ChangeHandler(OnOptionsChanged);
            m_options.resultsOptions.OnHighlightDifferenceChange += new ResultsOptions.HighlightDifferenceChangeHandler(OnHighlightDifferenceChange);
        }

        private void InitializeComponents()
        {
            m_firstImagePreviewPanel = new ImagePreviewPanel(m_core, m_options, m_resultsListView, ImagePreviewPanel.Position.Top, true);
            m_secondImagePreviewPanel = new ImagePreviewPanel(m_core, m_options, m_resultsListView, ImagePreviewPanel.Position.Bottom, true);

            m_deleteFirstButton = InitFactory.ToolButton.Create("DeleteFirstVerticalButton", CoreDll.LocalActionType.DeleteFirst, OnButtonClicked);
            m_deleteSecondButton = InitFactory.ToolButton.Create("DeleteSecondVerticalButton", CoreDll.LocalActionType.DeleteSecond, OnButtonClicked);
            m_deleteBothButton = InitFactory.ToolButton.Create("DeleteBothVerticalButton", CoreDll.LocalActionType.DeleteBoth, OnButtonClicked);
            m_renameFirstToSecondButton = InitFactory.ToolButton.Create("RenameFirstToSecondVerticalButton", CoreDll.LocalActionType.RenameFirstToSecond, OnButtonClicked);
            m_renameSecondToFirstButton = InitFactory.ToolButton.Create("RenameSecondToFirstVerticalButton", CoreDll.LocalActionType.RenameSecondToFirst, OnButtonClicked);
            m_mistakeButton = InitFactory.ToolButton.Create("MistakeButton", CoreDll.LocalActionType.Mistake, OnButtonClicked);
            m_openBothFoldersButton = InitFactory.ToolButton.Create("OpenBothFoldersButton.png", null, OnOpenBothFoldersButtonClicked);
            m_openBothImagesButton = InitFactory.ToolButton.Create("OpenBothImagesButton.png", null, OnOpenBothImagesButtonClicked);
            m_openExternDiffImagesButton = InitFactory.ToolButton.Create("OpenExternDiffImagesButton.png", null, OnOpenExternDiffImagesClicked);
            m_openExternDiffImages2Button = InitFactory.ToolButton.Create("OpenExternDiffImages2Button.png", null, OnOpenExternDiffImages2Clicked);

            /* m_difrentNumericUpDown = new System.Windows.Forms.NumericUpDown();
            m_difrentNumericUpDown.Size = new System.Drawing.Size(62, 17);
            m_difrentNumericUpDown.Location = new System.Drawing.Point(102, 0);
            m_difrentNumericUpDown.Margin = new Padding(0);
            m_difrentNumericUpDown.DecimalPlaces = 2;
            m_difrentNumericUpDown.Increment = new decimal(new int[] { 1, 0, 0, 65536 });
            m_difrentNumericUpDown.Minimum = new decimal(new int[] { 0, 0, 0, 0 });
            m_difrentNumericUpDown.Value = new decimal(m_options.resultsOptions.DiffrentThreshold);
            m_difrentNumericUpDown.ValueChanged += new System.EventHandler(m_difrentNumericUpDown_ValueChanged);

            m_checkBoxDiffrent = new System.Windows.Forms.CheckBox();
            m_checkBoxDiffrent.AutoSize = true;
            //this.checkBox1.Location = new System.Drawing.Point(321, 459);
            //this.checkBox1.Name = "checkBox1";
            m_checkBoxDiffrent.Size = new System.Drawing.Size(80, 17);
            //this.checkBox1.TabIndex = 6;
            m_checkBoxDiffrent.Text = "Highlight";
            m_checkBoxDiffrent.UseVisualStyleBackColor = true;
            m_checkBoxDiffrent.Checked = m_options.resultsOptions.HighlightDiffrent; //TODO
            m_checkBoxDiffrent.CheckedChanged += new System.EventHandler(checkBoxDiffrent_CheckedChanged);

            m_difrentPanel = new System.Windows.Forms.Panel();
            m_difrentPanel.Controls.Add(m_checkBoxDiffrent);
            m_difrentPanel.Controls.Add(m_difrentNumericUpDown);
            //m_difrentPanel.Location = new System.Drawing.Point(225, 459);
            //m_difrentPanel.AutoSize = true;
            m_difrentPanel.Size = new System.Drawing.Size(200, 20);*/
        }

        public void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            m_deleteFirstButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_DeleteFirstButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairDeleteFirst);
            m_deleteSecondButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_DeleteSecondButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairDeleteSecond);
            m_deleteBothButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_DeleteBothButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairDeleteBoth);
            m_renameFirstToSecondButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_RenameFirstToSecondButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairRenameFirstToSecond);
            m_renameSecondToFirstButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_RenameSecondToFirstButton_ToolTip_Text, HotKeyOptions.Action.CurrentDuplPairRenameSecondToFirst);
            m_mistakeButton.ToolTipText = GetToolTip(s.ResultsPreviewDefect_MistakeButton_ToolTip_Text, HotKeyOptions.Action.CurrentMistake);
            m_openBothFoldersButton.ToolTipText = s.ResultsPreviewDuplPair_OpenBothFoldersButton_ToolTip_Text;
            m_openBothImagesButton.ToolTipText = s.ResultsPreviewDuplPair_OpenBothImagesButton_ToolTip_Text;
            m_openExternDiffImagesButton.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_ExternDiffImagesButton_ToolTip_Text, HotKeyOptions.Action.OpenImageDiff);
            m_openExternDiffImages2Button.ToolTipText = GetToolTip(s.ResultsPreviewDuplPair_ExternDiffImages2Button_ToolTip_Text, HotKeyOptions.Action.OpenImageDiff2);

            // Для обновления EXIF.
            if (m_currentSearchResult != null)
            {
                m_firstImagePreviewPanel.UpdateExifTooltip(m_currentSearchResult);
                m_secondImagePreviewPanel.UpdateExifTooltip(m_currentSearchResult);
            }
        }

        public void SetCurrentSearchResult(CoreResult currentSearchResult)
        {
            m_currentSearchResult = currentSearchResult;
            m_firstImagePreviewPanel.SetResult(m_currentSearchResult);
            m_secondImagePreviewPanel.SetResult(m_currentSearchResult);
            SetDifference();
            SetHint(m_currentSearchResult.hint);
            UpdateNextAndPreviousButtonEnabling();
        }

        static private Color MixColors(Color firstColor, int firstWeight, Color secondColor, int secondWeight)
        {
            int A = (firstColor.A * firstWeight + secondColor.A * secondWeight) / (firstWeight + secondWeight);
            int R = (firstColor.R * firstWeight + secondColor.R * secondWeight) / (firstWeight + secondWeight);
            int G = (firstColor.G * firstWeight + secondColor.G * secondWeight) / (firstWeight + secondWeight);
            int B = (firstColor.B * firstWeight + secondColor.B * secondWeight) / (firstWeight + secondWeight);
            return Color.FromArgb(A, R, G, B);
        }

        private void SetHint(CoreDll.HintType hint)
        {
            RemoveHint();
            Color hintColor = ThemeColors.HintButtonBackground;
            if (hintColor.IsEmpty)
                hintColor = MixColors(BackColor, 2, Color.Red, 1);
            switch (hint)
            {
                case CoreDll.HintType.DeleteFirst:
                    m_deleteFirstButton.BackColor = hintColor;
                    break;
                case CoreDll.HintType.DeleteSecond:
                    m_deleteSecondButton.BackColor = hintColor;
                    break;
                case CoreDll.HintType.RenameFirstToSecond:
                    m_renameFirstToSecondButton.BackColor = hintColor;
                    break;
                case CoreDll.HintType.RenameSecondToFirst:
                    m_renameSecondToFirstButton.BackColor = hintColor;
                    break;
            }
        }

        private void RemoveHint()
        {
            m_deleteFirstButton.BackColor = BackColor;
            m_deleteSecondButton.BackColor = BackColor;
            m_renameFirstToSecondButton.BackColor = BackColor;
            m_renameSecondToFirstButton.BackColor = BackColor;
        }

        private void OnButtonClicked(object sender, System.EventArgs e)
        {
            ToolStripButton item = (ToolStripButton)sender;
            CoreDll.LocalActionType action = (CoreDll.LocalActionType)item.Tag;
            m_resultsListView.MakeAction(action, CoreDll.TargetType.Current);
        }

        private void OnImageDoubleClicked(object sender, System.EventArgs e)
        {
            PictureBox pictureBox = (PictureBox)sender;
            if (!string.IsNullOrEmpty(pictureBox.ImageLocation))
                ImageOpener.OpenFile(pictureBox.ImageLocation);
        }

        private void OnOpenBothFoldersButtonClicked(object sender, System.EventArgs e)
        {
            FolderOpener.OpenContainingFolder(m_firstImagePreviewPanel.CurrentImageInfo);
            FolderOpener.OpenContainingFolder(m_secondImagePreviewPanel.CurrentImageInfo);
        }

        private void OnOpenBothImagesButtonClicked(object sender, System.EventArgs e)
        {
            CoreImageInfo first = m_firstImagePreviewPanel.CurrentImageInfo;
            CoreImageInfo second = m_secondImagePreviewPanel.CurrentImageInfo;
            if (first == null || second == null)
                return;

            ImageOpener.OpenFile(first.path);
            ImageOpener.OpenFile(second.path);
        }

        private void OnOpenExternDiffImagesClicked(object sender, System.EventArgs e)
        {
            ImageDiffOpener.OpenFiles(m_firstImagePreviewPanel.CurrentImageInfo.path,
                m_secondImagePreviewPanel.CurrentImageInfo.path, m_options.imageDiffExecutablePath, m_options.imageDiffExecutableArguments);
        }

        private void OnOpenExternDiffImages2Clicked(object sender, System.EventArgs e)
        {
            ImageDiffOpener.OpenFiles(m_firstImagePreviewPanel.CurrentImageInfo.path,
                m_secondImagePreviewPanel.CurrentImageInfo.path, m_options.imageDiff2ExecutablePath, m_options.imageDiff2ExecutableArguments);
        }

        private void OnOptionsChanged()
        {
            m_mistakeButton.Enabled = m_coreOptions.advancedOptions.mistakeDataBase;
            // The second tool is optional: its button shows once a path is set.
            m_openExternDiffImages2Button.Visible = !string.IsNullOrEmpty(m_options.imageDiff2ExecutablePath);
        }

        protected override void AddItems(ResultsOptions.ViewMode viewMode)
        {
            if (viewMode == ResultsOptions.ViewMode.VerticalPairTable)
            {
                m_firstImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Top);
                m_secondImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Bottom);

                m_imageLayout.Controls.Add(m_firstImagePreviewPanel, 0, 0);
                m_imageLayout.Controls.Add(m_secondImagePreviewPanel, 0, 1);

                ToolStripImageHelper.SetOwnedImage(m_deleteFirstButton, Resources.Images.Get("DeleteFirstVerticalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteSecondButton, Resources.Images.Get("DeleteSecondVerticalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteBothButton, Resources.Images.Get("DeleteBothVerticalButton"));
                ToolStripImageHelper.SetOwnedImage(m_renameFirstToSecondButton, Resources.Images.Get("RenameFirstToSecondVerticalButton"));
                ToolStripImageHelper.SetOwnedImage(m_renameSecondToFirstButton, Resources.Images.Get("RenameSecondToFirstVerticalButton"));
            }
            if (viewMode == ResultsOptions.ViewMode.HorizontalPairTable)
            {
                m_firstImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Left);
                m_secondImagePreviewPanel.SetPosition(ImagePreviewPanel.Position.Right);

                m_imageLayout.Controls.Add(m_firstImagePreviewPanel, 0, 0);
                m_imageLayout.Controls.Add(m_secondImagePreviewPanel, 1, 0);

                ToolStripImageHelper.SetOwnedImage(m_deleteFirstButton, Resources.Images.Get("DeleteFirstHorizontalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteSecondButton, Resources.Images.Get("DeleteSecondHorizontalButton"));
                ToolStripImageHelper.SetOwnedImage(m_deleteBothButton, Resources.Images.Get("DeleteBothHorizontalButton"));
                ToolStripImageHelper.SetOwnedImage(m_renameFirstToSecondButton, Resources.Images.Get("RenameFirstToSecondHorizontalButton"));
                ToolStripImageHelper.SetOwnedImage(m_renameSecondToFirstButton, Resources.Images.Get("RenameSecondToFirstHorizontalButton"));
            }

            m_toolStrip.Items.Add(m_openBothImagesButton);
            m_toolStrip.Items.Add(m_openExternDiffImagesButton);
            m_toolStrip.Items.Add(m_openExternDiffImages2Button);
            m_toolStrip.Items.Add(m_openBothFoldersButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_deleteBothButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_renameFirstToSecondButton);
            m_toolStrip.Items.Add(m_deleteFirstButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_previousButton);
            m_toolStrip.Items.Add(m_nextButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_deleteSecondButton);
            m_toolStrip.Items.Add(m_renameSecondToFirstButton);
            m_toolStrip.Items.Add(new ToolStripSeparator());
            m_toolStrip.Items.Add(m_mistakeButton);
        }

        private void OnHighlightDifferenceChange()
        {
            SetDifference();
        }

        private delegate void HighlightCompleteDelegate(List<Rectangle> rectangles, int generation);
        private event HighlightCompleteDelegate HighlightCompleteEvent;
        private Thread _thread;
        private volatile bool _highlightStop = false;
        private volatile int _highlightGeneration = 0;

        /// <summary>
        /// Cancels previous highlight work, then starts only when the pair is
        /// not identical. Generation numbers discard late results from an
        /// older pair after the user has moved to another result.
        /// </summary>
        private void SetDifference()
        {
            int generation = ++_highlightGeneration;

            HighlightCompleteEvent -= new HighlightCompleteDelegate(HighlightCompleteEventHandler);
            _highlightStop = true;
            if (_thread != null && _thread.IsAlive)
                _thread.Join();
            _thread = null;

            m_firstImagePreviewPanel.ClearDifference();
            m_secondImagePreviewPanel.ClearDifference();

            if (!m_options.resultsOptions.HighlightDifference ||
                m_currentSearchResult == null ||
                DifferenceFormat.IsIdentical(m_currentSearchResult.difference))
                return;

            ComparableBitmap[] bitmap1 = m_firstImagePreviewPanel.GetImageFragments();
            ComparableBitmap[] bitmap2 = m_secondImagePreviewPanel.GetImageFragments();
            if (bitmap1 == null || bitmap2 == null || bitmap1.Length == 0 || bitmap1.Length != bitmap2.Length)
                return;

            _highlightStop = false;
            HighlightCompleteEvent += new HighlightCompleteDelegate(HighlightCompleteEventHandler);
            _thread = new Thread(unused => CalculateRectanglesOfDifferences(bitmap1, bitmap2, generation));
            _thread.Name = "Calculate rectangles of differences";
            _thread.IsBackground = true;
            _thread.Start();
        }

        /// <summary>
        /// Finds the same per-fragment preview differences as before, then groups
        /// their cells into connected regions. This affects presentation only;
        /// the native comparison algorithms and their acceptance thresholds stay untouched.
        /// </summary>
        private void CalculateRectanglesOfDifferences(ComparableBitmap[] bitmap1, ComparableBitmap[] bitmap2, int generation)
        {
            try
            {
                CalculateRectanglesOfDifferencesCore(bitmap1, bitmap2, generation);
            }
            catch (Exception exception)
            {
                Trace.TraceError("Difference-preview worker failed: {0}", exception);
            }
        }

        private void CalculateRectanglesOfDifferencesCore(ComparableBitmap[] bitmap1, ComparableBitmap[] bitmap2, int generation)
        {
            if (bitmap1 == null || bitmap2 == null || bitmap1.Length != bitmap2.Length)
                return;

            int fragmentCountX = m_options.resultsOptions.AmountOfFragmentsOnX;
            int fragmentCountY = m_options.resultsOptions.AmountOfFragmentsOnY;
            int normalizedSize = m_options.resultsOptions.NormalizedSizeOfImage;
            if (fragmentCountX <= 0 || fragmentCountY <= 0 ||
                (long)fragmentCountX * fragmentCountY != bitmap1.Length || normalizedSize <= 0)
                return;

            bool[] markedFragments = new bool[bitmap1.Length];
            byte[][] firstData = new byte[bitmap1.Length][];
            byte[][] secondData = new byte[bitmap2.Length][];
            Rectangle[] fragmentRectangles = new Rectangle[bitmap1.Length];
            float[] similarities = new float[bitmap1.Length];
            int markedCount = 0;

            for (int i = 0; i < bitmap1.Length; i++)
            {
                if (_highlightStop || generation != _highlightGeneration)
                    return;

                float similarity = Comparator.Similarity(bitmap1[i].GrayscaleData, bitmap2[i].GrayscaleData);
                similarities[i] = similarity;
                markedFragments[i] = similarity < m_options.resultsOptions.DifferenceThreshold;
                if (markedFragments[i])
                    ++markedCount;

                firstData[i] = bitmap1[i].GrayscaleData;
                secondData[i] = bitmap2[i].GrayscaleData;
                fragmentRectangles[i] = bitmap1[i].Rect;
            }

            if (_highlightStop || generation != _highlightGeneration)
                return;

            if (markedCount == 0)
            {
                RaiseHighlightComplete(new List<Rectangle>(), generation);
                return;
            }

            int fragmentWidth = bitmap1[0].Rect.Width;
            int fragmentHeight = bitmap1[0].Rect.Height;
            byte[] differencePixelMask = DifferenceRegionMerger.BuildDifferencePixelMask(
                firstData, secondData, fragmentRectangles,
                normalizedSize, normalizedSize,
                m_options.resultsOptions.DifferenceThreshold,
                () => _highlightStop || generation != _highlightGeneration);

            if (_highlightStop || generation != _highlightGeneration)
                return;

            List<List<int>> regions = DifferenceRegionMerger.Merge(
                markedFragments, differencePixelMask,
                normalizedSize, normalizedSize,
                fragmentCountX, fragmentCountY,
                fragmentWidth, fragmentHeight, 4);

            if (_highlightStop || generation != _highlightGeneration)
                return;

            // The safety/display limit now applies to connected regions, not raw
            // grid cells. A large connected mosaic therefore remains highlightable.
            if (m_options.resultsOptions.NotHighlightIfFragmentsMoreThan &&
                regions.Count > Math.Max(0, m_options.resultsOptions.NotHighlightMaxFragments))
            {
                RaiseHighlightComplete(new List<Rectangle>(), generation);
                return;
            }

            List<RegionWithSimilarity> rankedRegions = new List<RegionWithSimilarity>(regions.Count);
            for (int regionIndex = 0; regionIndex < regions.Count; ++regionIndex)
            {
                List<int> fragmentIndices = regions[regionIndex];
                double totalSimilarity = 0.0;
                for (int i = 0; i < fragmentIndices.Count; ++i)
                    totalSimilarity += similarities[fragmentIndices[i]];

                float averageSimilarity = fragmentIndices.Count == 0
                    ? 100.0F
                    : (float)(totalSimilarity / fragmentIndices.Count);
                rankedRegions.Add(new RegionWithSimilarity(fragmentIndices, averageSimilarity));
            }

            if (!m_options.resultsOptions.HighlightAllDifferences)
            {
                rankedRegions.Sort(delegate (RegionWithSimilarity first, RegionWithSimilarity second)
                {
                    return first.similarity.CompareTo(second.similarity);
                });
                int count = Math.Min(rankedRegions.Count, Math.Max(0, m_options.resultsOptions.MaxFragmentsForHighlight));
                if (count < rankedRegions.Count)
                    rankedRegions.RemoveRange(count, rankedRegions.Count - count);
            }

            List<Rectangle> result = new List<Rectangle>(markedCount);
            for (int regionIndex = 0; regionIndex < rankedRegions.Count; ++regionIndex)
            {
                List<int> fragmentIndices = rankedRegions[regionIndex].fragmentIndices;
                for (int i = 0; i < fragmentIndices.Count; ++i)
                    result.Add(fragmentRectangles[fragmentIndices[i]]);
            }

            if (!_highlightStop && generation == _highlightGeneration)
                RaiseHighlightComplete(result, generation);
        }

        private void RaiseHighlightComplete(List<Rectangle> rectangles, int generation)
        {
            HighlightCompleteDelegate handler = HighlightCompleteEvent;
            if (handler != null)
                handler(rectangles, generation);
        }

        private void HighlightCompleteEventHandler(List<Rectangle> rectangles, int generation)
        {
            if (IsDisposed || Disposing || !IsHandleCreated || generation != _highlightGeneration)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new HighlightCompleteDelegate(HighlightCompleteEventHandler),
                        new object[] { rectangles, generation });
                }
                catch (ObjectDisposedException)
                {
                    // The control was disposed while a worker finished.
                }
                catch (InvalidOperationException)
                {
                    // The control handle may be closing while a worker finishes.
                }
                return;
            }

            if (generation != _highlightGeneration || IsDisposed || Disposing)
                return;

            if (rectangles != null && rectangles.Count > 0)
            {
                m_firstImagePreviewPanel.SetDifference(rectangles);
                m_secondImagePreviewPanel.SetDifference(rectangles);
            }

            HighlightCompleteEvent -= new HighlightCompleteDelegate(HighlightCompleteEventHandler);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Resources.Strings.OnCurrentChange -= new Resources.Strings.CurrentChangeHandler(UpdateStrings);
                m_options.OnChange -= new Options.ChangeHandler(OnOptionsChanged);
                m_options.resultsOptions.OnHighlightDifferenceChange -=
                    new ResultsOptions.HighlightDifferenceChangeHandler(OnHighlightDifferenceChange);
                ++_highlightGeneration;
                HighlightCompleteEvent -= new HighlightCompleteDelegate(HighlightCompleteEventHandler);
                _highlightStop = true;
                // The worker is a background thread that checks the stop flag and
                // only reads its own copies of the image data, so closing does
                // not have to wait for it to finish its current step.
                if (_thread != null && _thread.IsAlive)
                    _thread.Join(150);
                _thread = null;

                // The base layout is disposable and detaches reusable children;
                // these two preview panels are owned by this derived control.
                if (m_firstImagePreviewPanel != null)
                {
                    m_firstImagePreviewPanel.Dispose();
                    m_firstImagePreviewPanel = null;
                }
                if (m_secondImagePreviewPanel != null)
                {
                    m_secondImagePreviewPanel.Dispose();
                    m_secondImagePreviewPanel = null;
                }

                ToolStripImageHelper.ClearOwnedImage(m_deleteFirstButton);
                ToolStripImageHelper.ClearOwnedImage(m_deleteSecondButton);
                ToolStripImageHelper.ClearOwnedImage(m_deleteBothButton);
                ToolStripImageHelper.ClearOwnedImage(m_renameFirstToSecondButton);
                ToolStripImageHelper.ClearOwnedImage(m_renameSecondToFirstButton);
                ToolStripImageHelper.ClearOwnedImage(m_mistakeButton);
                ToolStripImageHelper.ClearOwnedImage(m_openBothFoldersButton);
                ToolStripImageHelper.ClearOwnedImage(m_openBothImagesButton);
                ToolStripImageHelper.ClearOwnedImage(m_openExternDiffImagesButton);
                ToolStripImageHelper.ClearOwnedImage(m_openExternDiffImages2Button);
            }
            base.Dispose(disposing);
        }
    }
}
