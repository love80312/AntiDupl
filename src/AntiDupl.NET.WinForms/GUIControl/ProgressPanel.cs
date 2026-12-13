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
    /// </summary>
    public class ProgressPanel : Panel
    {
        private const int MINIMUM_PROGRESS_WIDTH = 160;
        private const int MAXIMUM_PATH_DISPLAY_WIDTH = 280;

        private readonly Label m_totalLabel;
        private readonly Label m_currentLabel;
        private readonly ComplexProgressBar m_complexProgressBar;
        private readonly Label m_pathLabel;
        private readonly ToolTip m_pathToolTip;
        private readonly TableLayoutPanel m_tableLayoutPanel;
        private string m_fullPath = string.Empty;
        private int m_pathColumnWidth;
        private int m_counterWidth;
        private bool m_updatingMetrics;

        /// <summary>
        /// Initializes the compact progress, counters and optional path display.
        /// </summary>
        public ProgressPanel()
        {
            InitializeComponent();
            MinimumSizeChanged += ProgressPanel_MinimumSizeChanged;
            UpdateLayoutMetrics();
        }

        private void InitializeComponent()
        {
            ThemeColors.SetBorder(this);
            Location = new Point(0, 0);
            Dock = DockStyle.Fill;
            Margin = new Padding(0);
            Padding = new Padding(0);

            // Counters and the progress bar share the first row. The path is
            // content-sized at the right and disappears completely when empty.
            m_tableLayoutPanel = InitFactory.Layout.Create(4, 1);
            m_tableLayoutPanel.Dock = DockStyle.Fill;
            m_tableLayoutPanel.Margin = new Padding(0);
            m_tableLayoutPanel.Padding = new Padding(0);
            m_tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Controls.Add(m_tableLayoutPanel);

            m_totalLabel = CreateCounterLabel();
            m_totalLabel.Margin = new Padding(0, 0, 1, 0);
            m_tableLayoutPanel.Controls.Add(m_totalLabel, 0, 0);

            m_currentLabel = CreateCounterLabel();
            m_currentLabel.Margin = new Padding(0, 0, 1, 0);
            m_tableLayoutPanel.Controls.Add(m_currentLabel, 1, 0);

            m_complexProgressBar = new ComplexProgressBar();
            m_complexProgressBar.Location = new Point(0, 0);
            m_complexProgressBar.Dock = DockStyle.Fill;
            m_complexProgressBar.Margin = new Padding(2, 1, 4, 1);
            m_tableLayoutPanel.Controls.Add(m_complexProgressBar, 2, 0);

            m_pathLabel = new Label();
            m_pathLabel.AutoSize = true;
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
            label.AutoSize = true;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleCenter;
            ThemeColors.SetBorder(label);
            return label;
        }

        /// <summary>
        /// Measures counters and the optional path with the active font and DPI.
        /// The progress bar receives all remaining width instead of an arbitrary
        /// percentage split with an often-empty path column.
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
                Size totalTextSize = TextRenderer.MeasureText(
                    string.IsNullOrEmpty(m_totalLabel.Text) ? "0" : m_totalLabel.Text,
                    m_totalLabel.Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                Size currentTextSize = TextRenderer.MeasureText(
                    string.IsNullOrEmpty(m_currentLabel.Text) ? "0" : m_currentLabel.Text,
                    m_currentLabel.Font, Size.Empty,
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                Size sampleTextSize = TextRenderer.MeasureText("國Ag", m_totalLabel.Font);

                int counterWidth = Math.Max(32, Math.Max(totalTextSize.Width, currentTextSize.Width) + 12);
                m_counterWidth = counterWidth;
                int rowHeight = Math.Max(26, sampleTextSize.Height + 8);
                m_totalLabel.MinimumSize = new Size(counterWidth, rowHeight);
                m_currentLabel.MinimumSize = new Size(counterWidth, rowHeight);
                int minimumProgressWidth = MinimumProgressWidth();
                m_complexProgressBar.MinimumSize = new Size(minimumProgressWidth, 0);

                if (m_pathLabel.Visible)
                {
                    // Keep the widest path observed during this operation so
                    // the dialog does not jitter as the active file changes.
                    m_pathColumnWidth = Math.Max(m_pathColumnWidth,
                        Math.Min(MaximumPathWidth(), m_pathLabel.PreferredSize.Width));
                    m_pathLabel.MinimumSize = new Size(m_pathColumnWidth, 0);
                }
                else
                {
                    m_pathColumnWidth = 0;
                    m_pathLabel.MinimumSize = Size.Empty;
                }
                // Control width and its Margin are separate in TableLayoutPanel;
                // include the margin once in the shared spacing calculation below.
                int pathWidth = m_pathColumnWidth;
                int pathMargins = m_pathLabel.Visible ? m_pathLabel.Margin.Horizontal : 0;
                int margins = m_totalLabel.Margin.Horizontal + m_currentLabel.Margin.Horizontal +
                    m_complexProgressBar.Margin.Horizontal + pathMargins;
                int minimumWidth = counterWidth * 2 + minimumProgressWidth + margins + pathWidth + 8;
                Size nextMinimumSize = new Size(minimumWidth, rowHeight);
                minimumSizeChanged = MinimumSize != nextMinimumSize;
                MinimumSize = nextMinimumSize;
                Height = rowHeight;
                m_tableLayoutPanel.PerformLayout();
                PerformLayout();
            }
            finally
            {
                m_updatingMetrics = false;
            }

            // MinimumSizeChanged is ignored while metrics are being calculated
            // to avoid recursive layout. Schedule one resize after the new
            // measurements have settled instead.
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
            RequestContainingDialogLayout();
        }

        private void ProgressPanel_MinimumSizeChanged(object sender, EventArgs e)
        {
            if (!m_updatingMetrics)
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
        /// Returns a readable tail of a long path, limited by measured pixel width.
        /// The exact path remains available through the tooltip.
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
                long firstValue = (long)Math.Max(0, currentFirst) * range / total + m_complexProgressBar.Minimum;
                long secondValue = (long)Math.Max(0, currentSecond) * range / total + m_complexProgressBar.Minimum;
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
            return Math.Max(32, Math.Max(totalTextSize.Width, currentTextSize.Width) + 12);
        }
    }
}
