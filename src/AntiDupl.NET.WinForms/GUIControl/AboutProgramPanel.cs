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
using System.Security.Policy;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public class AboutProgramPanel : Panel
    {
        private const int LOGO_SIZE = 32;

        private CoreLib m_core;
        private readonly List<Font> m_ownedFonts = new List<Font>();
        private ToolTip m_linkToolTip;
        private PictureBox m_logoPictureBox;
        private Bitmap m_logoBitmap;

        public AboutProgramPanel(CoreLib core)
        {
            m_core = core;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            AutoScroll = true;
            InitializeComponent();
        }

        private Font TrackFont(Font font)
        {
            m_ownedFonts.Add(font);
            return font;
        }

        private void InitializeComponent()
        {
            TableLayoutPanel layout = InitFactory.Layout.Create(1, 5, 5, 0);
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.AutoSize = true;
            layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            layout.Dock = DockStyle.Top;

            layout.Controls.Add(CreateLogotype(TrackFont(new Font(this.Font.FontFamily, this.Font.Size * 2.0f))), 0, 0);
            layout.Controls.Add(GetCoopyrightLabel(0), 0, 1);
            layout.Controls.Add(GetCoopyrightLabel(1), 0, 2);
            layout.Controls.Add(GetCoopyrightLabel(2), 0, 3);
            layout.Controls.Add(CreateInfoTable(Font), 0, 4);

            Controls.Add(layout);
        }

        private Label GetCoopyrightLabel(int index)
        {
            string text = null;
            switch(index)
            {
                case 0: text = Resources.Strings.Current.AboutProgramPanel_CopyrightLabel0_Text; break;
                case 1: text = Resources.Strings.Current.AboutProgramPanel_CopyrightLabel1_Text; break;
                case 2: text = Resources.Strings.Current.AboutProgramPanel_CopyrightLabel2_Text; break;
            }
            Label label = CreateLabel(text, TrackFont(new Font(this.Font.FontFamily, this.Font.Size * 1.2f)));
            label.Margin = new Padding(0, (index == 0 ? 10 : 0), 0, (index == 2 ? 10 : 0));
            return label;
        }

        private TableLayoutPanel CreateLogotype(Font font)
        {
            TableLayoutPanel layout = InitFactory.Layout.Create(4, 1, 0, 0);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            layout.AutoSize = true;
            layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;

            using (Icon icon = Resources.Icons.Get(new Size(LOGO_SIZE, LOGO_SIZE)))
                m_logoBitmap = icon.ToBitmap();
            m_logoPictureBox = new PictureBox();
            m_logoPictureBox.Location = new System.Drawing.Point(0, 0);
            m_logoPictureBox.Dock = DockStyle.Fill;
            m_logoPictureBox.Padding = new Padding(0);
            m_logoPictureBox.Margin = new Padding(0);
            m_logoPictureBox.ClientSize = m_logoBitmap.Size;
            m_logoPictureBox.Image = m_logoBitmap;
            layout.Controls.Add(m_logoPictureBox, 1, 0);

            layout.Controls.Add(CreateLinkLabel(Application.ProductName, Resources.WebLinks.GithubComAntidupl, font), 2, 0);

            return layout;
        }

        private Control CreateInfoTable(Font font)
        {
            TableLayoutPanel table = InitFactory.Layout.Create(2, 9, 0, 0);
            // AutoSize columns are required here: percentage columns can report
            // a zero preferred width before the parent form has been shown.
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            // AutoSize rows keep component/version text fully visible when the
            // application font or the selected language changes.
            for (int row = 0; row < table.RowCount; row++)
                table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.CellBorderStyle = TableLayoutPanelCellBorderStyle.Inset;
            table.Dock = DockStyle.Top;
            table.AutoSize = true;
            table.AutoSizeMode = AutoSizeMode.GrowAndShrink;

            Font boldFont = TrackFont(new Font(font, FontStyle.Bold));
            Font versionBoldFont = TrackFont(new Font(font, FontStyle.Bold));
            table.Controls.Add(CreateLabel(Resources.Strings.Current.AboutProgramPanel_ComponentLabel_Text,
                boldFont), 0, 0);
            table.Controls.Add(CreateLabel(Resources.Strings.Current.AboutProgramPanel_VersionLabel_Text,
                versionBoldFont), 1, 0);

            table.Controls.Add(CreateLinkLabel(Application.ProductName, Resources.WebLinks.GithubComAntidupl, font), 0, 1);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.AntiDupl).ToString(), font), 1, 1);
            table.Controls.Add(CreateLinkLabel("Simd", Resources.WebLinks.Simd, font), 0, 2);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.Simd).ToString(), font), 1, 2);
            table.Controls.Add(CreateLinkLabel("OpenJPEG", Resources.WebLinks.OpenJpeg, font), 0, 3);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.OpenJpeg).ToString(), font), 1, 3);
            table.Controls.Add(CreateLinkLabel("libwebp", Resources.WebLinks.LibWebp, font), 0, 4);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.Webp).ToString(), font), 1, 4);
            table.Controls.Add(CreateLinkLabel("libjpeg-turbo", Resources.WebLinks.LibJpegTurbo, font), 0, 5);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.TurboJpeg).ToString(), font), 1, 5);
            table.Controls.Add(CreateLinkLabel("libheif", Resources.WebLinks.LibHeif, font), 0, 6);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.Heif).ToString(), font), 1, 6);
            table.Controls.Add(CreateLinkLabel("libavif", Resources.WebLinks.LibAvif, font), 0, 7);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.Avif).ToString(), font), 1, 7);
            table.Controls.Add(CreateLinkLabel("libjxl", Resources.WebLinks.LibJxl, font), 0, 8);
            table.Controls.Add(CreateLabel(m_core.GetVersion(CoreDll.VersionType.Jxl).ToString(), font), 1, 8);

            return table;
        }

        private Label CreateLabel(string text, Font font)
        {
            System.Windows.Forms.Label label = new System.Windows.Forms.Label();
            label.AutoSize = true;
            label.Padding = new System.Windows.Forms.Padding(2);
            label.Font = font;
            label.Text = text;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleCenter;
            return label;
        }

        private LinkLabel CreateLinkLabel(string text, string link, Font font)
        {
            LinkLabel linkLabel = new LinkLabel();
            linkLabel.AutoSize = true;
            linkLabel.Font = font;
            linkLabel.Text = text;
            linkLabel.Dock = DockStyle.Fill;
            linkLabel.LinkBehavior = LinkBehavior.HoverUnderline;
            linkLabel.Padding = new System.Windows.Forms.Padding(2);
            if (!ThemeColors.Link.IsEmpty)
            {
                linkLabel.LinkColor = ThemeColors.Link;
                linkLabel.ActiveLinkColor = ThemeColors.Link;
                linkLabel.VisitedLinkColor = ThemeColors.Link;
            }
            linkLabel.Links.Add(new LinkLabel.Link(0, text.Length, link));
            linkLabel.LinkClicked += new LinkLabelLinkClickedEventHandler(OnLinkLabelLinkClicked);
            linkLabel.TextAlign = ContentAlignment.MiddleCenter;

            // One tooltip component serves every link in this panel. Creating
            // one ToolTip per link needlessly allocates native window state.
            if (m_linkToolTip == null)
            {
                m_linkToolTip = new ToolTip();
                m_linkToolTip.ShowAlways = true;
            }
            m_linkToolTip.SetToolTip(linkLabel, link);

            return linkLabel;
        }

        private void OnLinkLabelLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            LinkLabel linkLabel = (LinkLabel)sender;
            int linkIndex = linkLabel.Links.IndexOf(e.Link);
            LinkLabel.Link link = linkLabel.Links[linkIndex];
            link.Visited = true;
            ProcessStartInfo info = new ProcessStartInfo();
            info.FileName = link.LinkData.ToString();
            info.UseShellExecute = true;
            using (Process.Start(info))
            {
                // The process handle is no longer needed after launching the URL.
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (m_linkToolTip != null)
                {
                    m_linkToolTip.Dispose();
                    m_linkToolTip = null;
                }

                if (m_logoPictureBox != null && !m_logoPictureBox.IsDisposed)
                    m_logoPictureBox.Image = null;
                if (m_logoBitmap != null)
                {
                    m_logoBitmap.Dispose();
                    m_logoBitmap = null;
                }
            }

            try
            {
                // Child labels still reference these Font instances. Dispose
                // the controls first, then release the fonts owned by this panel.
                base.Dispose(disposing);
            }
            finally
            {
                if (disposing)
                {
                    foreach (Font font in m_ownedFonts)
                        font.Dispose();
                    m_ownedFonts.Clear();
                }
            }
        }
    }
}
