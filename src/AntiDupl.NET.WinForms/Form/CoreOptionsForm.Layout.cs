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
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Keeps the options dialog readable at high DPI without changing any
    /// option values or the comparison algorithms.
    /// </summary>
    public partial class CoreOptionsForm
    {
        private bool m_algorithmDescriptionSpacingInProgress;
        private bool m_algorithmDescriptionSpacingHooked;

        /// <summary>Applies content-sized button layout and readable description layout after the dialog is created.</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            NormalizeBottomButtonRow();
            FitOptionsDialogToWorkingArea();
            UpdateAlgorithmDescriptionWidth();
            UpdateDefectDescriptionWidth();

            if (m_algorithmDescriptionLabel != null && !m_algorithmDescriptionSpacingHooked)
            {
                // The selected algorithm can change while the dialog is open.
                // Reformat every new description, not just the initial one.
                m_algorithmDescriptionSpacingHooked = true;
                m_algorithmDescriptionLabel.TextChanged +=
                    new EventHandler(OnAlgorithmDescriptionTextChanged);
            }

            ApplyDescriptionSpacing(m_algorithmDescriptionLabel);
            ApplyDescriptionSpacing(m_defectDescriptionLabel);

            if (m_compareTabPage != null)
                m_compareTabPage.PerformLayout();
            if (m_defectTabPage != null)
                m_defectTabPage.PerformLayout();
            PerformLayout();
        }

        /// <summary>
        /// Replaces the percentage-sized footer with a content-sized button row.
        /// The options pages receive all remaining height; the buttons stay grouped
        /// at the lower-right edge without a reserved empty band below them.
        /// </summary>
        private void NormalizeBottomButtonRow()
        {
            TableLayoutPanel mainTable = null;
            foreach (Control child in Controls)
            {
                mainTable = child as TableLayoutPanel;
                if (mainTable != null)
                    break;
            }

            if (mainTable == null || mainTable.RowCount < 2)
                return;

            TableLayoutPanel buttons = mainTable.GetControlFromPosition(0, 1) as TableLayoutPanel;
            if (buttons == null || buttons.RowCount < 1)
                return;

            Control okButton = m_okButton;
            Control cancelButton = m_cancelButton;
            Control defaultButton = m_setDefaultButton;
            if (okButton == null || cancelButton == null || defaultButton == null)
                return;

            mainTable.SuspendLayout();
            buttons.SuspendLayout();
            try
            {
                mainTable.RowCount = 2;
                mainTable.RowStyles.Clear();
                mainTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
                mainTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                buttons.Controls.Clear();
                buttons.Dock = DockStyle.None;
                buttons.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                buttons.AutoSize = true;
                buttons.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                buttons.Margin = new Padding(0, ScaleForDpi(6), ScaleForDpi(12), ScaleForDpi(6));
                buttons.Padding = Padding.Empty;
                buttons.ColumnCount = 3;
                buttons.RowCount = 1;
                buttons.ColumnStyles.Clear();
                buttons.RowStyles.Clear();
                buttons.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

                ConfigureFooterButton(okButton);
                ConfigureFooterButton(cancelButton);
                ConfigureFooterButton(defaultButton);
                buttons.Controls.Add(okButton, 0, 0);
                buttons.Controls.Add(cancelButton, 1, 0);
                buttons.Controls.Add(defaultButton, 2, 0);
                mainTable.SetCellPosition(buttons, new TableLayoutPanelCellPosition(0, 1));
                buttons.PerformLayout();
            }
            finally
            {
                buttons.ResumeLayout(true);
                mainTable.ResumeLayout(true);
            }
        }

        private static void ConfigureFooterButton(Control control)
        {
            Button button = control as Button;
            if (button == null)
                return;

            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.Anchor = AnchorStyles.None;
            button.Margin = new Padding(4, 0, 4, 0);
        }

        private int ScaleForDpi(int logicalPixels)
        {
            int dpi = DeviceDpi > 0 ? DeviceDpi : 96;
            return Math.Max(1, (int)Math.Round(logicalPixels * dpi / 96.0));
        }

        /// <summary>
        /// Caps old saved dimensions to the current display so a dialog
        /// previously saved at a smaller DPI cannot fill a 1080p display.
        /// Its tab pages already provide scrolling for the remaining content.
        /// </summary>
        private void FitOptionsDialogToWorkingArea()
        {
            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int minimumWidth = Math.Min(400, workingArea.Width);
            int minimumHeight = Math.Min(380, workingArea.Height);
            int maximumWidth = Math.Max(minimumWidth,
                (int)Math.Floor(workingArea.Width * 0.90));
            int maximumHeight = Math.Max(minimumHeight,
                (int)Math.Floor(workingArea.Height * 0.84));

            MinimumSize = new Size(minimumWidth, minimumHeight);
            Size = new Size(
                Math.Min(Width, maximumWidth),
                Math.Min(Height, maximumHeight));

            int maxLeft = Math.Max(workingArea.Left, workingArea.Right - Width);
            int maxTop = Math.Max(workingArea.Top, workingArea.Bottom - Height);
            Left = Math.Max(workingArea.Left, Math.Min(Left, maxLeft));
            Top = Math.Max(workingArea.Top, Math.Min(Top, maxTop));
        }

        private void OnAlgorithmDescriptionTextChanged(object sender, EventArgs e)
        {
            if (m_algorithmDescriptionSpacingInProgress)
                return;

            ApplyDescriptionSpacing(m_algorithmDescriptionLabel);
        }

        /// <summary>
        /// Turns single resource line breaks into readable paragraph spacing.
        /// Repeated blank lines are normalized, rather than multiplied.
        /// </summary>
        private void ApplyDescriptionSpacing(Label label)
        {
            if (label == null || string.IsNullOrWhiteSpace(label.Text))
                return;

            string formatted = FormatDescriptionForReading(label.Text);
            if (label.Text != formatted)
            {
                if (label == m_algorithmDescriptionLabel)
                    m_algorithmDescriptionSpacingInProgress = true;
                try
                {
                    label.Text = formatted;
                }
                finally
                {
                    if (label == m_algorithmDescriptionLabel)
                        m_algorithmDescriptionSpacingInProgress = false;
                }
            }

            label.AutoSize = true;
            label.Padding = new Padding(6, 4, 6, 4);
            label.Margin = new Padding(8, 10, 8, 14);
        }

        private static string FormatDescriptionForReading(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return value;

            string[] paragraphs = value.Replace("\r\n", "\n")
                .Replace('\r', '\n')
                .Split(new char[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

            return string.Join(
                Environment.NewLine + Environment.NewLine,
                paragraphs);
        }
    }
}
