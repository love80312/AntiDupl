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
using System.IO;
using System.Windows.Forms;
using System.Drawing;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Displays counters, progress and the current path in a DPI-aware compact row.
    /// Counter columns are measured explicitly so their labels cannot collapse in
    /// an AutoSize/Dock.Fill table-layout combination.
    /// </summary>
    public class ProgressPanel : Panel
    {
        private const int MINIMUM_PROGRESS_WIDTH = 160;
        private const int MAXIMUM_PATH_DISPLAY_WIDTH = 280;

        private Label m_totalLabel;
        private Label m_currentLabel;
        private ComplexProgressBar m_complexProgressBar;
        private Label m_pathLabel;
        private ToolTip m_pathToolTip;
        private TableLayoutPanel m_tableLayoutPanel;
        private string m_fullPath = string.Empty;
        private int m_pathColumnWidth;
        private int m_counterWidth;
        private int m_rowHeight;
        private bool m_updatingMetrics;

        public ProgressPanel()
        {
            InitializeComponent();
            UpdateLayoutMetrics();
        }

        private void InitializeComponent()
        {
            ThemeColors.SetBorder(this);
            Location = new Point(0, 0);
            Dock = DockStyle.Fill;
            Margin = new Padding(0);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            m_tableLayoutPanel = InitFactory.Layout.Create(4, 1);
            m_tableLayoutPanel.Dock = DockStyle.Fill;
            m_tableLayoutPanel.Margin = new Padding(0);
            m_tableLayoutPanel.Padding = new Padding(0);
            m_tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Only the progress-bar cell is flexible. The counter and path cells
            // receive explicit widths from the text measurements below.
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Controls.Add(m_tableLayoutPanel);

            m_totalLabel = CreateCounterLabel();
            m_tableLayoutPanel.Controls.Add(m_totalLabel, 0, 0);

            m_currentLabel = CreateCounterLabel();
            m_tableLayoutPanel.Controls.Add(m_currentLabel, 1, 0);

            m_complexProgressBar = new ComplexProgressBar();
            m_complexProgressBar.Location = new Point(0, 0);
            m_complexProgressBar.Dock = DockStyle.Fill;
            m_complexProgressBar.Margin = new Padding(4, 1, 4, 1);
            m_tableLayoutPanel.Controls.Add(m_complexProgressBar, 2, 0);

            m_pathLabel = new Label();
            m_pathLabel.AutoSize = false;
            m_pathLabel.Dock = DockStyle.Fill;
            m_pathLabel.AutoEllipsis = true;
            m_pathLabel.Visible = false;
            m_pathLabel.TextAlign = ContentAlignment.MiddleLeft;
            m_pathLabel.Margin = new Padding(4, 0, 0, 0);
            ThemeColors.SetBorder(m_pathLabel);
            m_tableLayoutPanel.Controls.Add(m_pathLabel, 3, 0);

            m_pathToolTip = new ToolTip();
            m_pathToolTip.ShowAlways = true;
        }

        private static Label CreateCounterLabel()
        {
            Label label = new Label();
            label.AutoSize = false;
            label.Dock = DockStyle.Fill;
            label.Text = "0";
            label.TextAlign = ContentAlignment.MiddleCenter;
            label.Margin = new Padding(0);
            ThemeColors.SetBorder(label);
            return label;
        }

        /// <summary>
        /// Returns the measured outer size, including the panel's border and padding.
        /// </summary>
        public override Size GetPreferredSize(Size proposedSize)
        {
            if (MinimumSize.Width > 0 && MinimumSize.Height > 0)
                return MinimumSize;
            return base.GetPreferredSize(proposedSize);
        }

        private void SetAbsoluteColumnWidth(int columnIndex, int width)
        {
            ColumnStyle style = m_tableLayoutPanel.ColumnStyles[columnIndex];
            style.SizeType = SizeType.Absolute;
            style.Width = Math.Max(0, width);
        }

        /// <summary>
        /// Measures the counter labels and optional path with the active font and
        /// DPI. The progress bar receives the width left after these fixed fields.
        /// </summary>
        private void UpdateLayoutMetrics()
        {
            if (m_updatingMetrics || m_totalLabel == null || m_currentLabel == null ||
                m_complexProgressBar == null || m_pathLabel == null || m_tableLayoutPanel == null)
                return;

            bool minimumSizeChanged = false;
            m_updatingMetrics = true;
            try
            {
                Size sampleTextSize = TextRenderer.MeasureText(
                    "國Ag", m_totalLabel.Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                m_rowHeight = Math.Max(ScaleForDpi(26), sampleTextSize.Height + ScaleForDpi(8));

                int counterWidth = MeasureCounterWidth();
                m_counterWidth = counterWidth;
                m_totalLabel.MinimumSize = new Size(counterWidth, m_rowHeight);
                m_currentLabel.MinimumSize = new Size(counterWidth, m_rowHeight);

                int minimumProgressWidth = MinimumProgressWidth();
                m_complexProgressBar.MinimumSize = new Size(minimumProgressWidth, 0);

                if (m_pathLabel.Visible)
                {
                    // PreferredSize is retained as a secondary lower bound, but it
                    // is not a text measurement for an AutoSize=false, Dock=Fill
                    // label. Measure the actual displayed text as well, otherwise
                    // the path cell can collapse to the label's old/default width.
                    int preferredPathWidth = Math.Min(MaximumPathWidth(), m_pathLabel.PreferredSize.Width);
                    int measuredTextWidth = TextRenderer.MeasureText(
                        m_pathLabel.Text ?? string.Empty, m_pathLabel.Font, Size.Empty,
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                    int measuredPathWidth = Math.Min(MaximumPathWidth(),
                        Math.Max(preferredPathWidth, measuredTextWidth + ScaleForDpi(8)));

                    // Keep the widest shortened path seen in this operation so
                    // the window does not repeatedly grow and shrink per file.
                    m_pathColumnWidth = Math.Max(m_pathColumnWidth, measuredPathWidth);
                    m_pathLabel.MinimumSize = new Size(m_pathColumnWidth, 0);
                    m_pathLabel.Size = new Size(m_pathColumnWidth, m_rowHeight);
                }
                else
                {
                    m_pathColumnWidth = 0;
                    m_pathLabel.MinimumSize = Size.Empty;
                    m_pathLabel.Size = Size.Empty;
                }

                SetAbsoluteColumnWidth(0, counterWidth);
                SetAbsoluteColumnWidth(1, counterWidth);
                // Column 2 stays Percent 100F and receives the remaining width.
                SetAbsoluteColumnWidth(3, m_pathLabel.Visible
                    ? m_pathColumnWidth + m_pathLabel.Margin.Horizontal
                    : 0);

                int pathWidth = m_pathColumnWidth;
                int pathMargins = m_pathLabel.Visible ? m_pathLabel.Margin.Horizontal : 0;
                int margins = m_totalLabel.Margin.Horizontal + m_currentLabel.Margin.Horizontal +
                    m_complexProgressBar.Margin.Horizontal + pathMargins;
                int minimumWidth = counterWidth * 2 + minimumProgressWidth + margins + pathWidth;

                // ThemeColors may add panel padding or a native border. SizeFromClientSize
                // accounts for the latter, while Padding is included explicitly so the
                // auto-sized table never places the text row below the panel's client area.
                Size clientContentSize = new Size(
                    minimumWidth + Padding.Horizontal,
                    m_rowHeight + Padding.Vertical);
                Size nextMinimumSize = SizeFromClientSize(clientContentSize);
                minimumSizeChanged = MinimumSize != nextMinimumSize;
                MinimumSize = nextMinimumSize;
                Size = nextMinimumSize;

                m_tableLayoutPanel.PerformLayout();
                PerformLayout();
            }
            finally
            {
                m_updatingMetrics = false;
            }

            if (minimumSizeChanged)
                RequestContainingDialogLayout();
        }

        private int ScaleForDpi(int logicalPixels)
        {
            int dpi = DeviceDpi > 0 ? DeviceDpi : 96;
            return Math.Max(1, (int)Math.Round(logicalPixels * dpi / 96.0));
        }

        private int MinimumProgressWidth()
        {
            return ScaleForDpi(MINIMUM_PROGRESS_WIDTH);
        }

        private int MaximumPathWidth()
        {
            return Math.Max(160, ScaleForDpi(MAXIMUM_PATH_DISPLAY_WIDTH));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && m_pathToolTip != null)
                m_pathToolTip.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            UpdateDisplayedPath();
            UpdateLayoutMetrics();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            UpdateDisplayedPath();
            UpdateLayoutMetrics();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateDisplayedPath();
            UpdateLayoutMetrics();
            // The first measured size is normally unchanged here, so queue one
            // initial fit after the control has a handle. Later metric changes
            // request their own reflow from UpdateLayoutMetrics.
            RequestContainingDialogLayout();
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
                // The owning dialog can be closing while a final status arrives.
            }
        }

        /// <summary>
        /// Returns the tail of a long path, retaining the drive/UNC root and the
        /// final folders. The exact path remains available through the tooltip.
        /// </summary>
        private string GetDisplayPath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath))
                return string.Empty;

            string normalized = fullPath.Replace(Path.AltDirectorySeparatorChar,
                Path.DirectorySeparatorChar);
            string root = Path.GetPathRoot(normalized) ?? string.Empty;
            string pathWithoutTrailingSeparators = normalized.TrimEnd(Path.DirectorySeparatorChar);
            if (pathWithoutTrailingSeparators.Length < root.Length)
                pathWithoutTrailingSeparators = normalized;

            string remainder = pathWithoutTrailingSeparators.Length > root.Length
                ? pathWithoutTrailingSeparators.Substring(root.Length)
                : string.Empty;
            string[] parts = remainder.Split(new[] { Path.DirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            string display = parts.Length <= 3
                ? fullPath
                : root + "…" + Path.DirectorySeparatorChar + string.Join(
                    Path.DirectorySeparatorChar.ToString(), parts, parts.Length - 3, 3);

            int maximumWidth = MaximumPathWidth();
            if (TextRenderer.MeasureText(display, m_pathLabel.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width <= maximumWidth)
                return display;

            string tail = Path.GetFileName(pathWithoutTrailingSeparators);
            if (string.IsNullOrEmpty(tail))
                tail = pathWithoutTrailingSeparators;

            display = root + "…" + tail;
            if (TextRenderer.MeasureText(display, m_pathLabel.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width > maximumWidth)
                display = "…" + tail;

            while (tail.Length > 1 && TextRenderer.MeasureText(display, m_pathLabel.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width > maximumWidth)
            {
                tail = tail.Substring(1);
                display = "…" + tail;
            }
            return display;
        }

        private void UpdateDisplayedPath()
        {
            if (m_pathLabel == null)
                return;
            m_pathLabel.Text = GetDisplayPath(m_fullPath);
        }

        /// <summary>
        /// Updates counter values, progress segments and the displayed path.
        /// </summary>
        public void UpdateStatus(int total, int currentFirst, int currentSecond, string path)
        {
            m_totalLabel.Text = Math.Max(0, total).ToString();
            m_currentLabel.Text = Math.Max(0, currentFirst).ToString();

            if (total > 0)
            {
                long range = (long)m_complexProgressBar.Maximum - m_complexProgressBar.Minimum;
                long firstValue = (long)Math.Max(0, currentFirst) * range / total +
                    m_complexProgressBar.Minimum;
                long secondValue = (long)Math.Max(0, currentSecond) * range / total +
                    m_complexProgressBar.Minimum;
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

            int nextCounterWidth = MeasureCounterWidth();
            bool counterWidthChanged = nextCounterWidth != m_counterWidth;
            string nextPath = path ?? string.Empty;
            bool pathChanged = !string.Equals(m_fullPath, nextPath, StringComparison.Ordinal);
            bool visibilityChanged = m_pathLabel.Visible != (nextPath.Length != 0);
            m_fullPath = nextPath;
            if (pathChanged)
            {
                UpdateDisplayedPath();
                m_pathToolTip.SetToolTip(m_pathLabel, m_fullPath);
            }
            if (visibilityChanged)
                m_pathLabel.Visible = nextPath.Length != 0;

            if (counterWidthChanged || pathChanged || visibilityChanged)
                UpdateLayoutMetrics();
        }

        private int MeasureCounterWidth()
        {
            Size totalTextSize = TextRenderer.MeasureText(
                string.IsNullOrEmpty(m_totalLabel.Text) ? "0" : m_totalLabel.Text,
                m_totalLabel.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Size currentTextSize = TextRenderer.MeasureText(
                string.IsNullOrEmpty(m_currentLabel.Text) ? "0" : m_currentLabel.Text,
                m_currentLabel.Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            return Math.Max(ScaleForDpi(32),
                Math.Max(totalTextSize.Width, currentTextSize.Width) + ScaleForDpi(12));
        }
    }
}
