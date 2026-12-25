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
    /// View → Theme: System, Light, Dark or Eye-care. A theme change applies
    /// after restarting because WinForms chooses its renderer at start-up.
    /// </summary>
    public class ColorModeMenuItem : ToolStripMenuItem
    {
        private Options m_options;

        private ToolStripMenuItem m_systemMenuItem;
        private ToolStripMenuItem m_lightMenuItem;
        private ToolStripMenuItem m_darkMenuItem;
        private ToolStripMenuItem m_eyeCareMenuItem;

        private Image m_trueIcon;
        private Image m_falseIcon;

        public ColorModeMenuItem(Options options)
        {
            m_options = options;
            InitializeComponents();
            UpdateStrings();
            UpdateIcons();
            Resources.Strings.OnCurrentChange += new Resources.Strings.CurrentChangeHandler(UpdateStrings);
        }

        private void InitializeComponents()
        {
            m_trueIcon = Resources.Images.GetImageWithCircle(16, 16, 3.5);
            m_falseIcon = Resources.Images.GetNullImage();

            m_systemMenuItem = InitFactory.MenuItem.Create(null, SystemColorMode.System, OnClick);
            m_lightMenuItem = InitFactory.MenuItem.Create(null, SystemColorMode.Classic, OnClick);
            m_darkMenuItem = InitFactory.MenuItem.Create(null, SystemColorMode.Dark, OnClick);
            m_eyeCareMenuItem = new ToolStripMenuItem();
            m_eyeCareMenuItem.Click += OnClick;

            DropDownItems.Add(m_systemMenuItem);
            DropDownItems.Add(m_lightMenuItem);
            DropDownItems.Add(m_darkMenuItem);
            DropDownItems.Add(new ToolStripSeparator());
            DropDownItems.Add(m_eyeCareMenuItem);
        }

        private void OnClick(object sender, EventArgs e)
        {
            bool changed;
            if (sender == m_eyeCareMenuItem)
            {
                changed = !m_options.eyeCareMode || m_options.colorMode != SystemColorMode.Classic;
                m_options.eyeCareMode = true;
                m_options.colorMode = SystemColorMode.Classic;
            }
            else
            {
                SystemColorMode colorMode = (SystemColorMode)((ToolStripMenuItem)sender).Tag;
                changed = m_options.eyeCareMode || colorMode != m_options.colorMode;
                m_options.eyeCareMode = false;
                m_options.colorMode = colorMode;
            }

            if (!changed)
                return;

            UpdateIcons();
            MessageDialog.Show(Resources.Strings.Current.ColorModeMenuItem_RestartMessage, Resources.ProductName,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            Text = s.ColorModeMenuItem_Text;
            m_systemMenuItem.Text = s.ColorModeMenuItem_SystemMenuItem_Text;
            m_lightMenuItem.Text = s.ColorModeMenuItem_LightMenuItem_Text;
            m_darkMenuItem.Text = s.ColorModeMenuItem_DarkMenuItem_Text;
            m_eyeCareMenuItem.Text = s.ColorModeMenuItem_EyeCareMenuItem_Text;
        }

        private void UpdateIcons()
        {
            m_systemMenuItem.Image = !m_options.eyeCareMode && m_options.colorMode == SystemColorMode.System ? m_trueIcon : m_falseIcon;
            m_lightMenuItem.Image = !m_options.eyeCareMode && m_options.colorMode == SystemColorMode.Classic ? m_trueIcon : m_falseIcon;
            m_darkMenuItem.Image = !m_options.eyeCareMode && m_options.colorMode == SystemColorMode.Dark ? m_trueIcon : m_falseIcon;
            m_eyeCareMenuItem.Image = m_options.eyeCareMode ? m_trueIcon : m_falseIcon;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Resources.Strings.OnCurrentChange -= new Resources.Strings.CurrentChangeHandler(UpdateStrings);
                if (m_systemMenuItem != null) m_systemMenuItem.Image = null;
                if (m_lightMenuItem != null) m_lightMenuItem.Image = null;
                if (m_darkMenuItem != null) m_darkMenuItem.Image = null;
                if (m_eyeCareMenuItem != null) m_eyeCareMenuItem.Image = null;
                m_trueIcon?.Dispose();
                m_falseIcon?.Dispose();
                m_trueIcon = null;
                m_falseIcon = null;
            }
            base.Dispose(disposing);
        }
    }
}
