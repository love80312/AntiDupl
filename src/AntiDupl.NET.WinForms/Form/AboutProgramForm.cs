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

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Enums;

namespace AntiDupl.NET.WinForms
{
    public class AboutProgramForm : Form
    {
        private CoreLib m_core;

        private AboutProgramPanel m_aboutProgramPanel;
        private Button m_okButton;

        public AboutProgramForm(CoreLib core)
        {
            m_core = core;
            InitializeComponent();
            ThemeColors.Apply(this);
            UpdateStrings();
            FitToWorkingArea();
            UpdateAboutProgramScrollExtent();
        }

        private void InitializeComponent()
        {
            // The content area is a scrolling viewport. Keeping the action
            // button in its own AutoSize row prevents it from being pushed out
            // of view when localized text or DPI scaling increases the content.
            ClientSize = new System.Drawing.Size(560, 620);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;

            TableLayoutPanel mainTableLayoutPanel = InitFactory.Layout.Create(1, 2, 5);
            mainTableLayoutPanel.Dock = DockStyle.Fill;
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(mainTableLayoutPanel);

            m_aboutProgramPanel = new AboutProgramPanel(m_core);
            m_aboutProgramPanel.AutoSize = false;
            m_aboutProgramPanel.AutoScroll = true;
            m_aboutProgramPanel.Location = new System.Drawing.Point(0, 0);
            m_aboutProgramPanel.Dock = DockStyle.Fill;
            m_aboutProgramPanel.Margin = new Padding(0);
            mainTableLayoutPanel.Controls.Add(m_aboutProgramPanel, 0, 0);

            TableLayoutPanel okButtonTableLayoutPanel = InitFactory.Layout.Create(3, 1);
            okButtonTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            okButtonTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            okButtonTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            okButtonTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.Controls.Add(okButtonTableLayoutPanel, 0, 1);

            m_okButton = new Button();
            m_okButton.AutoSize = true;
            m_okButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            m_okButton.Margin = new Padding(12, 5, 12, 5);
            m_okButton.Click += new System.EventHandler(OnOkButtonClick);
            okButtonTableLayoutPanel.Controls.Add(m_okButton, 1, 0);
            CancelButton = m_okButton; // the only button, so Esc closes the window

            PerformLayout();
        }

        private void FitToWorkingArea()
        {
            System.Drawing.Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int nonClientWidth = Math.Max(0, Width - ClientSize.Width);
            int nonClientHeight = Math.Max(0, Height - ClientSize.Height);
            int maxClientWidth = Math.Max(1, workingArea.Width - nonClientWidth - 24);
            int maxClientHeight = Math.Max(1, workingArea.Height - nonClientHeight - 24);

            ClientSize = new System.Drawing.Size(
                Math.Min(ClientSize.Width, maxClientWidth),
                Math.Min(ClientSize.Height, maxClientHeight));

            PerformLayout();
        }

        private void UpdateAboutProgramScrollExtent()
        {
            if (m_aboutProgramPanel == null || m_aboutProgramPanel.IsDisposed)
                return;

            m_aboutProgramPanel.PerformLayout();
            int contentRight = 0;
            int contentBottom = 0;
            foreach (Control child in m_aboutProgramPanel.Controls)
            {
                child.PerformLayout();
                contentRight = Math.Max(contentRight, child.Right);
                contentBottom = Math.Max(contentBottom, child.Bottom);
            }

            // A zero width would make the scroll area collapse on the first
            // layout pass. Keep at least the viewport width and calculate the
            // full virtual height from the AutoSize content table.
            m_aboutProgramPanel.AutoScrollMinSize = new System.Drawing.Size(
                Math.Max(m_aboutProgramPanel.ClientSize.Width, contentRight + m_aboutProgramPanel.Padding.Horizontal),
                Math.Max(m_aboutProgramPanel.ClientSize.Height, contentBottom + m_aboutProgramPanel.Padding.Vertical + 8));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            UpdateAboutProgramScrollExtent();
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            Text = s.AboutProgramForm_Text;
            m_okButton.Text = s.OkButton_Text;
        }

        private void OnOkButtonClick(object sender, EventArgs e)
        {
            Close();
        }
    }
}
