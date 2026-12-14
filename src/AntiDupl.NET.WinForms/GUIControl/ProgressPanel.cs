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
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Displays labelled progress counters, progress segments, and the complete
    /// current path. Long paths are wrapped without dropping characters; a
    /// read-only multiline field keeps the remaining lines accessible by scrolling.
    /// </summary>
    public class ProgressPanel : Panel
    {
        private const int MINIMUM_PROGRESS_WIDTH = 200;
        private const int MINIMUM_PATH_DISPLAY_WIDTH = 480;
        private const int MAX_VISIBLE_PATH_LINES = 4;

        private readonly Label m_totalLabel;
        private readonly Label m_processedLabel;
        private readonly ComplexProgressBar m_complexProgressBar;
        private readonly TextBox m_pathTextBox;
        private readonly ToolTip m_pathToolTip;
        private readonly TableLayoutPanel m_tableLayoutPanel;

        private string m_fullPath = string.Empty;
        private string m_totalPrefix = string.Empty;
        private string m_processedPrefix = string.Empty;
        private int m_counterWidth;
        private int m_totalCount;
        private int m_processedCount;
        private int m_rowHeight;
        private Size m_preferredOuterSize;
        private bool m_updatingMetrics;

        /// <summary>Creates the labelled progress counters, bar and full-path display.</summary>
        public ProgressPanel()
        {
            SuspendLayout();
            ThemeColors.SetBorder(this);
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            Padding = new Padding(8);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            m_tableLayoutPanel = InitFactory.Layout.Create(3, 2);
            m_tableLayoutPanel.Dock = DockStyle.Fill;
            m_tableLayoutPanel.Margin = Padding.Empty;
            m_tableLayoutPanel.Padding = Padding.Empty;
            m_tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            m_tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            Controls.Add(m_tableLayoutPanel);

            m_totalLabel = CreateCounterLabel();
            m_processedLabel = CreateCounterLabel();
            m_tableLayoutPanel.Controls.Add(m_totalLabel, 0, 0);
            m_tableLayoutPanel.Controls.Add(m_processedLabel, 1, 0);

            m_complexProgressBar = new ComplexProgressBar();
            m_complexProgressBar.Dock = DockStyle.Fill;
            m_complexProgressBar.Margin = new Padding(4, 1, 4, 1);
            m_tableLayoutPanel.Controls.Add(m_complexProgressBar, 2, 0);

            m_pathTextBox = new TextBox();
            m_pathTextBox.Multiline = true;
            m_pathTextBox.ReadOnly = true;
            m_pathTextBox.WordWrap = true;
            m_pathTextBox.ScrollBars = ScrollBars.Vertical;
            m_pathTextBox.AcceptsReturn = true;
            m_pathTextBox.TabStop = false;
            m_pathTextBox.BorderStyle = BorderStyle.FixedSingle;
            m_pathTextBox.Dock = DockStyle.Fill;
            m_pathTextBox.Margin = new Padding(4, 4, 4, 0);
            m_pathTextBox.Padding = new Padding(3);
            m_pathTextBox.Visible = false;
            m_pathTextBox.BackColor = ThemeColors.InputBackground;
            m_pathTextBox.ForeColor = ThemeColors.Text;
            m_tableLayoutPanel.Controls.Add(m_pathTextBox, 0, 1);
            m_tableLayoutPanel.SetColumnSpan(m_pathTextBox, 3);

            m_pathToolTip = new ToolTip();
            m_pathToolTip.ShowAlways = true;
            m_pathToolTip.SetToolTip(m_pathTextBox, string.Empty);

            UpdateCounterPrefixes();
            Resources.Strings.OnCurrentChange += UpdateCounterPrefixes;
            ResumeLayout(true);
            UpdateLayoutMetrics();
        }

        private static Label CreateCounterLabel()
        {
            Label label = new Label();
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(2, 1, 2, 1);
            label.Text = "0";
            label.TextAlign = ContentAlignment.MiddleCenter;
            label.UseCompatibleTextRendering = true;
            ThemeColors.SetBorder(label);
            return label;
        }

        private void UpdateCounterPrefixes()
        {
            if (IsDisposed)
                return;

            Strings strings = Resources.Strings.Current;
            m_totalPrefix = strings.MainStatusStrip_TotalLabel_Text ?? string.Empty;

            if (Resources.Strings.IsCurrentRussianFamily())
                m_processedPrefix = "Обработано: ";
            else if (Resources.Strings.IsCurrentEnglish())
                m_processedPrefix = "Processed: ";
            else if (string.Equals(strings.Name, "Traditional Chinese", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(strings.OriginalLanguageName, "正體中文", StringComparison.OrdinalIgnoreCase))
                m_processedPrefix = "已處理： ";
            else
                m_processedPrefix = "Processed: ";

            if (m_totalLabel != null && m_processedLabel != null)
            {
                m_totalLabel.Text = m_totalPrefix + m_totalCount.ToString();
                m_processedLabel.Text = m_processedPrefix + m_processedCount.ToString();
                UpdateLayoutMetrics();
            }
        }

        /// <summary>
        /// Returns the measured outer size, including the panel border and padding.
        /// </summary>
        public override Size GetPreferredSize(Size proposedSize)
        {
            if (m_preferredOuterSize.Width > 0 && m_preferredOuterSize.Height > 0)
                return m_preferredOuterSize;
            return base.GetPreferredSize(proposedSize);
        }

        private void SetAbsoluteColumnWidth(int columnIndex, int width)
        {
            ColumnStyle style = m_tableLayoutPanel.ColumnStyles[columnIndex];
            style.SizeType = SizeType.Absolute;
            style.Width = Math.Max(0, width);
        }

        private void UpdateLayoutMetrics()
        {
            if (m_updatingMetrics || m_totalLabel == null || m_processedLabel == null ||
                m_complexProgressBar == null || m_pathTextBox == null || m_tableLayoutPanel == null)
                return;

            bool preferredSizeChanged = false;
            m_updatingMetrics = true;
            try
            {
                Size sample = TextRenderer.MeasureText(
                    "國Ag", Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                m_rowHeight = Math.Max(ScaleForDpi(28), sample.Height + ScaleForDpi(8));

                int counterWidth = MeasureCounterWidth();
                m_counterWidth = counterWidth;
                m_totalLabel.MinimumSize = new Size(counterWidth, m_rowHeight);
                m_processedLabel.MinimumSize = new Size(counterWidth, m_rowHeight);

                int minimumProgressWidth = ScaleForDpi(MINIMUM_PROGRESS_WIDTH);
                m_complexProgressBar.MinimumSize = new Size(minimumProgressWidth, ScaleForDpi(12));

                SetAbsoluteColumnWidth(0, counterWidth);
                SetAbsoluteColumnWidth(1, counterWidth);

                int margins = m_totalLabel.Margin.Horizontal + m_processedLabel.Margin.Horizontal +
                    m_complexProgressBar.Margin.Horizontal;
                int contentWidth = Math.Max(
                    m_counterWidth * 2 + minimumProgressWidth + margins,
                    ScaleForDpi(MINIMUM_PATH_DISPLAY_WIDTH));

                int pathWidth = Math.Max(ScaleForDpi(160),
                    contentWidth - m_pathTextBox.Margin.Horizontal - m_pathTextBox.Padding.Horizontal - ScaleForDpi(4));
                string wrappedPath = WrapPathToLines(m_fullPath, pathWidth, m_pathTextBox.Font);
                int lineCount = CountLines(wrappedPath);
                int visibleLines = Math.Min(MAX_VISIBLE_PATH_LINES, Math.Max(1, lineCount));
                int lineHeight = Math.Max(sample.Height, TextRenderer.MeasureText(
                    "國Ag", m_pathTextBox.Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height);
                int pathHeight = m_pathTextBox.Visible
                    ? visibleLines * lineHeight + m_pathTextBox.Padding.Vertical + ScaleForDpi(8)
                    : 0;

                m_pathTextBox.Text = wrappedPath;
                m_pathTextBox.Height = Math.Max(ScaleForDpi(24), pathHeight);
                m_pathTextBox.MinimumSize = new Size(0, m_pathTextBox.Height);

                Size clientContentSize = new Size(
                    contentWidth + Padding.Horizontal,
                    m_rowHeight + (pathHeight > 0 ? pathHeight + m_pathTextBox.Margin.Vertical : 0) +
                    m_tableLayoutPanel.Padding.Vertical + Padding.Vertical);
                Size nextPreferredSize = SizeFromClientSize(clientContentSize);
                preferredSizeChanged = m_preferredOuterSize != nextPreferredSize;
                m_preferredOuterSize = nextPreferredSize;
                MinimumSize = nextPreferredSize;
                Size = nextPreferredSize;

                m_tableLayoutPanel.PerformLayout();
                PerformLayout();
                UpdateDisplayedPath();
            }
            finally
            {
                m_updatingMetrics = false;
            }

            if (preferredSizeChanged)
                RequestContainingDialogLayout();
        }

        private int MeasureCounterWidth()
        {
            string totalText = string.IsNullOrEmpty(m_totalLabel.Text)
                ? m_totalPrefix + "0"
                : m_totalLabel.Text;
            string processedText = string.IsNullOrEmpty(m_processedLabel.Text)
                ? m_processedPrefix + "0"
                : m_processedLabel.Text;
            Size totalSize = TextRenderer.MeasureText(totalText, m_totalLabel.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Size processedSize = TextRenderer.MeasureText(processedText, m_processedLabel.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return Math.Max(ScaleForDpi(72), Math.Max(totalSize.Width, processedSize.Width) + ScaleForDpi(12));
        }

        private int ScaleForDpi(int logicalPixels)
        {
            int dpi = DeviceDpi > 0 ? DeviceDpi : 96;
            return Math.Max(1, (int)Math.Round(logicalPixels * dpi / 96.0));
        }

        private static int CountLines(string value)
        {
            if (string.IsNullOrEmpty(value))
                return 0;

            int lines = 1;
            for (int i = 0; i < value.Length; ++i)
            {
                if (value[i] == '\n')
                    ++lines;
            }
            return lines;
        }

        /// <summary>
        /// Inserts line breaks into the displayed copy only. Every character from
        /// the supplied path is retained, including the drive/share root and filename.
        /// </summary>
        private static string WrapPathToLines(string fullPath, int availableWidth, Font font)
        {
            if (string.IsNullOrEmpty(fullPath))
                return string.Empty;

            availableWidth = Math.Max(160, availableWidth);
            StringBuilder result = new StringBuilder(fullPath.Length + 16);
            int offset = 0;

            while (offset < fullPath.Length)
            {
                int fitEnd = FindLargestFittingEnd(fullPath, offset, availableWidth, font);
                if (fitEnd < fullPath.Length)
                {
                    int fittedLength = fitEnd - offset;
                    int separatorSearchLength = Math.Max(0, fittedLength);
                    if (separatorSearchLength > 0)
                    {
                        int separator = fullPath.LastIndexOfAny(
                            new char[] { '\\', '/' }, fitEnd - 1, separatorSearchLength);
                        int minimumSeparator = offset + Math.Max(1, fittedLength / 3);
                        if (separator >= minimumSeparator)
                            fitEnd = separator + 1;
                    }
                }

                if (fitEnd <= offset)
                    fitEnd = NextTextElementEnd(fullPath, offset);

                if (result.Length > 0)
                    result.Append(Environment.NewLine);
                result.Append(fullPath, offset, fitEnd - offset);
                offset = fitEnd;
            }

            return result.ToString();
        }

        private static int FindLargestFittingEnd(string value, int start, int width, Font font)
        {
            int low = start + 1;
            int high = value.Length;
            int best = start;

            while (low <= high)
            {
                int middle = low + (high - low) / 2;
                middle = AvoidSurrogateSplit(value, start, middle);
                if (middle <= start)
                    middle = NextTextElementEnd(value, start);

                string candidate = value.Substring(start, middle - start);
                int measuredWidth = TextRenderer.MeasureText(candidate, font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                if (measuredWidth <= width)
                {
                    best = middle;
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }
            }

            return best;
        }

        private static int AvoidSurrogateSplit(string value, int start, int end)
        {
            if (end > start && end < value.Length &&
                char.IsHighSurrogate(value[end - 1]) && char.IsLowSurrogate(value[end]))
                return end - 1;
            return end;
        }

        private static int NextTextElementEnd(string value, int start)
        {
            if (start + 1 < value.Length && char.IsHighSurrogate(value[start]) &&
                char.IsLowSurrogate(value[start + 1]))
                return start + 2;
            return Math.Min(value.Length, start + 1);
        }

        private void UpdateDisplayedPath()
        {
            if (m_pathTextBox == null)
                return;

            bool hasPath = !string.IsNullOrEmpty(m_fullPath);
            if (m_pathTextBox.Visible != hasPath)
                m_pathTextBox.Visible = hasPath;

            if (!hasPath)
            {
                m_pathTextBox.Text = string.Empty;
                m_pathToolTip.SetToolTip(m_pathTextBox, string.Empty);
                return;
            }

            int availableWidth = m_pathTextBox.ClientSize.Width;
            if (availableWidth <= 0)
                availableWidth = Math.Max(ScaleForDpi(160), ScaleForDpi(MINIMUM_PATH_DISPLAY_WIDTH) - ScaleForDpi(24));

            // Reserve scrollbar width for stable wrapping when the full path needs scrolling.
            availableWidth = Math.Max(ScaleForDpi(120), availableWidth - SystemInformation.VerticalScrollBarWidth);
            string wrapped = WrapPathToLines(m_fullPath, availableWidth, m_pathTextBox.Font);
            if (!string.Equals(m_pathTextBox.Text, wrapped, StringComparison.Ordinal))
                m_pathTextBox.Text = wrapped;
            m_pathToolTip.SetToolTip(m_pathTextBox, m_fullPath);
        }

        /// <summary>
        /// Updates labelled counters, progress segments, and the complete current path.
        /// </summary>
        public void UpdateStatus(int total, int currentFirst, int currentSecond, string path)
        {
            if (IsDisposed)
                return;

            if (IsHandleCreated && InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action<int, int, int, string>(UpdateStatus), total, currentFirst, currentSecond, path);
                }
                catch (InvalidOperationException)
                {
                    // The owning progress dialog may be closing while the final status arrives.
                }
                return;
            }

            int safeTotal = Math.Max(0, total);
            int safeCurrentFirst = Math.Max(0, currentFirst);
            int safeCurrentSecond = Math.Max(0, currentSecond);
            string nextPath = path ?? string.Empty;
            bool pathChanged = !string.Equals(m_fullPath, nextPath, StringComparison.Ordinal);
            bool visibilityChanged = m_pathTextBox.Visible != (nextPath.Length > 0);
            bool counterWidthChanged = false;

            m_totalCount = safeTotal;
            m_processedCount = safeCurrentFirst;
            m_totalLabel.Text = m_totalPrefix + m_totalCount.ToString();
            m_processedLabel.Text = m_processedPrefix + m_processedCount.ToString();

            if (safeTotal > 0)
            {
                long range = (long)m_complexProgressBar.Maximum - m_complexProgressBar.Minimum;
                long firstValue = (long)safeCurrentFirst * range / safeTotal + m_complexProgressBar.Minimum;
                long secondValue = (long)safeCurrentSecond * range / safeTotal + m_complexProgressBar.Minimum;
                m_complexProgressBar.FirstValue = (int)Math.Max(m_complexProgressBar.Minimum,
                    Math.Min(m_complexProgressBar.Maximum, firstValue));
                m_complexProgressBar.SecondValue = (int)Math.Max(m_complexProgressBar.Minimum,
                    Math.Min(m_complexProgressBar.Maximum, secondValue));
            }
            else
            {
                m_complexProgressBar.FirstValue = m_complexProgressBar.Minimum;
                m_complexProgressBar.SecondValue = m_complexProgressBar.Minimum;
            }

            counterWidthChanged = MeasureCounterWidth() != m_counterWidth;
            m_fullPath = nextPath;
            if (pathChanged)
                UpdateDisplayedPath();
            if (counterWidthChanged || visibilityChanged || pathChanged)
                UpdateLayoutMetrics();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            UpdateLayoutMetrics();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            UpdateLayoutMetrics();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateLayoutMetrics();
            RequestContainingDialogLayout();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (!m_updatingMetrics && m_pathTextBox != null)
                UpdateDisplayedPath();
        }

        private void RequestContainingDialogLayout()
        {
            if (m_updatingMetrics || !IsHandleCreated || IsDisposed)
                return;

            Form form = FindForm();
            if (form == null || form.IsDisposed || !form.IsHandleCreated || form.Controls.Count == 0)
                return;

            TableLayoutPanel root = form.Controls[0] as TableLayoutPanel;
            if (root == null || root.IsDisposed)
                return;

            try
            {
                form.BeginInvoke(new Action(() =>
                {
                    if (!form.IsDisposed && form.IsHandleCreated && !root.IsDisposed)
                        ProgressDialogLayout.FitToWorkingArea(form, root, form.Owner ?? form);
                }));
            }
            catch (InvalidOperationException)
            {
                // Ignore a queued relayout when the owning dialog is closing.
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Resources.Strings.OnCurrentChange -= UpdateCounterPrefixes;
                if (m_pathToolTip != null)
                    m_pathToolTip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
