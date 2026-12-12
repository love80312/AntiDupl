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
    /// Displays counters, progress and the current path in a DPI-aware row.
    /// </summary>
    public class ProgressPanel : Panel
    {
        private const int MINIMUM_PROGRESS_WIDTH = 120;
        private const int MINIMUM_PATH_WIDTH = 160;

        private Label m_totalLabel;
        private Label m_currentLabel;
        private ComplexProgressBar m_complexProgressBar;
        private Label m_pathLabel;
        private ToolTip m_pathToolTip;
        private TableLayoutPanel m_tableLayoutPanel;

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
            Padding = new Padding(0);

            m_tableLayoutPanel = InitFactory.Layout.Create(4, 1);
            m_tableLayoutPanel.Dock = DockStyle.Fill;
            m_tableLayoutPanel.Margin = new Padding(0);
            m_tableLayoutPanel.Padding = new Padding(0);
            m_tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
            m_tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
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
            m_pathLabel.Location = new Point(0, 0);
            m_pathLabel.Dock = DockStyle.Fill;
            m_pathLabel.AutoEllipsis = true;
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
        /// Recalculates the row's minimum dimensions using the active font and DPI.
        /// TextRenderer already returns device-pixel dimensions for the supplied font.
        /// </summary>
        private void UpdateLayoutMetrics()
        {
            if (m_totalLabel == null || m_currentLabel == null ||
                m_complexProgressBar == null || m_pathLabel == null)
                return;

            Size countTextSize = TextRenderer.MeasureText(
                "2147483647",
                m_totalLabel.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Size sampleTextSize = TextRenderer.MeasureText("國Ag", m_totalLabel.Font);

            int counterWidth = Math.Max(32, countTextSize.Width + 12);
            int rowHeight = Math.Max(26, sampleTextSize.Height + 8);
            m_totalLabel.MinimumSize = new Size(counterWidth, rowHeight);
            m_currentLabel.MinimumSize = new Size(counterWidth, rowHeight);

            // These minimums keep both elements usable when the dialog is
            // narrowed; the remaining width is shared proportionally with path.
            m_complexProgressBar.MinimumSize = new Size(MINIMUM_PROGRESS_WIDTH, 0);
            m_pathLabel.MinimumSize = new Size(MINIMUM_PATH_WIDTH, 0);

            int margins = m_totalLabel.Margin.Horizontal + m_currentLabel.Margin.Horizontal +
                m_complexProgressBar.Margin.Horizontal + m_pathLabel.Margin.Horizontal;
            int minimumWidth = counterWidth * 2 + MINIMUM_PROGRESS_WIDTH + MINIMUM_PATH_WIDTH + margins + 8;
            MinimumSize = new Size(minimumWidth, rowHeight);
            Height = rowHeight;
            PerformLayout();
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

        /// <summary>
        /// Shortens a long path while retaining its root and the nearest three
        /// path components. The complete path remains available through a tooltip.
        /// </summary>
        private static string GetDisplayPath(string fullPath)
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

            if (parts.Length <= 3)
                return fullPath;

            string tail = string.Join(Path.DirectorySeparatorChar.ToString(), parts,
                parts.Length - 3, 3);
            return root + "…" + Path.DirectorySeparatorChar + tail;
        }

        /// <summary>
        /// Updates counter values, progress segments and the displayed path.
        /// </summary>
        public void UpdateStatus(int total, int currentFirst, int currentSecond, string path)
        {
            m_totalLabel.Text = total.ToString();
            m_currentLabel.Text = currentFirst.ToString();
            if (total > 0)
            {
                int range = m_complexProgressBar.Maximum - m_complexProgressBar.Minimum;
                long firstValue = (long)currentFirst * range / total;
                long secondValue = (long)currentSecond * range / total;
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

            string fullPath = path ?? string.Empty;
            m_pathLabel.Text = GetDisplayPath(fullPath);
            m_pathToolTip.SetToolTip(m_pathLabel, fullPath);
        }
    }
}
