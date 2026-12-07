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
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Colours with a meaning that the system colours don't cover, and
    /// borders, for the light, dark and soft-green eye-care modes.
    /// </summary>
    static public class ThemeColors
    {
        static private bool m_eyeCareMode;
        static private bool Dark { get { return Application.IsDarkModeEnabled; } }
        static private bool EyeCare { get { return m_eyeCareMode && !Dark; } }
        static private bool Themed { get { return Dark || EyeCare; } }

        static private readonly Color EyeCareWindow = Color.FromArgb(0xE9, 0xEF, 0xE4);
        static private readonly Color EyeCareSurface = Color.FromArgb(0xE3, 0xEB, 0xDE);
        static private readonly Color EyeCareInput = Color.FromArgb(0xF6, 0xF8, 0xF2);
        static private readonly Color EyeCareText = Color.FromArgb(0x2B, 0x3A, 0x2E);
        static private readonly Color EyeCareBorder = Color.FromArgb(0xB7, 0xC5, 0xB2);
        static private readonly Color EyeCareSelection = Color.FromArgb(0xC9, 0xDD, 0xC2);
        static private readonly Color EyeCarePreview = Color.FromArgb(0xDB, 0xE4, 0xD7);
        static private readonly Color EyeCareToolStrip = Color.FromArgb(0xE0, 0xE9, 0xDB);

        static public bool IsEyeCareModeEnabled { get { return EyeCare; } }

        /// <summary>Choose the application palette before the first Form is created.</summary>
        static public void SetEyeCareMode(bool enabled)
        {
            m_eyeCareMode = enabled;
        }

        static private Color BorderColor { get { return EyeCare ? EyeCareBorder : SystemColors.ControlDark; } }
        static public Color ToolStripBackground { get { return EyeCare ? EyeCareToolStrip : (Dark ? Color.FromArgb(0x2B, 0x2B, 0x2B) : SystemColors.Control); } }

        /// <summary>Text colour for themed controls.</summary>
        static public Color Text { get { return EyeCare ? EyeCareText : (Dark ? Color.FromArgb(0xF8, 0xF8, 0xF8) : SystemColors.ControlText); } }

        /// <summary>Selected rows and controls.</summary>
        static public Color Selection { get { return EyeCare ? EyeCareSelection : (Dark ? Color.FromArgb(0x1E, 0x4C, 0x8A) : SystemColors.Highlight); } }
        static public Color SelectionText { get { return EyeCare ? EyeCareText : (Dark ? Text : SystemColors.HighlightText); } }

        /// <summary>Selected rows of the results table.</summary>
        static public Color GridSelection { get { return EyeCare ? EyeCareSelection : Color.FromArgb(0x1E, 0x4C, 0x8A); } }
        static public Color GridSelectionText { get { return EyeCare ? EyeCareText : Color.FromArgb(0xF8, 0xF8, 0xF8); } }

        static public bool CurrentRowOutline { get { return !Dark; } }

        /// <summary>Apply the selected app palette to a completed Form.</summary>
        static public void Apply(Form form)
        {
            if (EyeCare)
            {
                form.BackColor = EyeCareWindow;
                form.ForeColor = Text;
                ApplyEyeCareToControls(form);
                return;
            }

            if (!Dark)
                return;
            form.ForeColor = Text;
            ApplyToControls(form);
            HideUntilPainted(form);
        }

        static private void ApplyEyeCareToControls(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                control.ForeColor = Text;

                // ContextMenuStrip is a component associated with a control,
                // not necessarily a child in Controls. Theme it explicitly.
                if (control.ContextMenuStrip != null)
                {
                    control.ContextMenuStrip.BackColor = ToolStripBackground;
                    control.ContextMenuStrip.ForeColor = Text;
                    ThemedToolStripRenderer.Set(control.ContextMenuStrip);
                }

                if (control is ToolStrip toolStrip)
                {
                    toolStrip.BackColor = ToolStripBackground;
                    toolStrip.ForeColor = Text;
                    ThemedToolStripRenderer.Set(toolStrip);
                }
                else if (control is PictureBoxPanel)
                {
                    control.BackColor = PreviewBackground;
                }
                else if (control is TextBoxBase || control is ComboBox || control is NumericUpDown || control is ListBox)
                {
                    control.BackColor = EyeCareInput;
                    if (control is ComboBox comboBox)
                        comboBox.FlatStyle = FlatStyle.Flat;
                }
                else if (control is DataGridView grid)
                {
                    grid.BackgroundColor = EyeCareSurface;
                    grid.GridColor = EyeCareBorder;
                    grid.DefaultCellStyle.BackColor = EyeCareInput;
                    grid.DefaultCellStyle.ForeColor = Text;
                    grid.DefaultCellStyle.SelectionBackColor = Selection;
                    grid.DefaultCellStyle.SelectionForeColor = SelectionText;
                    grid.AlternatingRowsDefaultCellStyle.BackColor = EyeCareWindow;
                    grid.ColumnHeadersDefaultCellStyle.BackColor = EyeCareSurface;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
                    grid.RowHeadersDefaultCellStyle.BackColor = EyeCareSurface;
                    grid.RowHeadersDefaultCellStyle.ForeColor = Text;
                    grid.EnableHeadersVisualStyles = false;
                }
                else if (control is ListView listView)
                {
                    listView.BackColor = EyeCareInput;
                }
                else if (control is Button button)
                {
                    button.BackColor = EyeCareSurface;
                    button.FlatStyle = FlatStyle.Flat;
                    button.UseVisualStyleBackColor = false;
                    button.FlatAppearance.BorderColor = EyeCareBorder;
                }
                else if (control is CheckBox || control is RadioButton)
                {
                    control.BackColor = control.Parent == null ? EyeCareWindow : control.Parent.BackColor;
                    if (control is CheckBox checkBox)
                        checkBox.UseVisualStyleBackColor = false;
                    if (control is RadioButton radioButton)
                        radioButton.UseVisualStyleBackColor = false;
                }
                else if (control is Form || control is Panel || control is TabPage ||
                    control is TabControl || control is SplitContainer || control is UserControl || control is GroupBox)
                {
                    control.BackColor = EyeCareSurface;
                }
                else if (control is Label && control.BackColor != Color.Transparent)
                {
                    control.BackColor = EyeCareSurface;
                }

                if (control.HasChildren)
                    ApplyEyeCareToControls(control);
            }
        }

        [DllImport("dwmapi.dll")]
        static private extern int DwmSetWindowAttribute(System.IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        static private extern bool RedrawWindow(System.IntPtr hwnd, System.IntPtr rect, System.IntPtr region, uint flags);

        private const int DWMWA_CLOAK = 13;
        private const uint RDW_INVALIDATE = 0x0001, RDW_ALLCHILDREN = 0x0080, RDW_UPDATENOW = 0x0100;

        // Avoid a white flash before a dark window and all its controls have painted.
        static private void HideUntilPainted(Form form)
        {
            bool shown = false;
            form.HandleCreated += delegate
            {
                if (!shown)
                    SetCloak(form, true);
            };
            form.Shown += delegate
            {
                shown = true;
                form.BeginInvoke(new System.Action(() =>
                {
                    if (form.IsDisposed || !form.IsHandleCreated)
                        return;
                    RedrawWindow(form.Handle, System.IntPtr.Zero, System.IntPtr.Zero, RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW);
                    SetCloak(form, false);
                }));
            };
        }

        static private void SetCloak(Form form, bool cloak)
        {
            int value = cloak ? 1 : 0;
            DwmSetWindowAttribute(form.Handle, DWMWA_CLOAK, ref value, sizeof(int));
        }

        static private void ApplyToControls(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is Button button)
                    button.FlatStyle = FlatStyle.Flat;
                if (control is TabControl tabControl)
                    tabControl.HandleCreated += new System.EventHandler(OnTabControlHandleCreated);
                ApplyToControls(control);
            }
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static private extern int SetWindowTheme(System.IntPtr hwnd, string appName, string idList);

        static private void OnTabControlHandleCreated(object sender, System.EventArgs e)
        {
            TabControl tabControl = (TabControl)sender;
            tabControl.BeginInvoke(new System.Action(() => SetComboBoxTheme(tabControl)));
        }

        static private void SetComboBoxTheme(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is ComboBox && control.IsHandleCreated)
                {
                    SetWindowTheme(control.Handle, "DarkMode_CFD", null);
                    control.Invalidate();
                }
                SetComboBoxTheme(control);
            }
        }

        static public Color Worse { get { return EyeCare ? Color.FromArgb(0xB4, 0x4F, 0x48) : (Dark ? Color.FromArgb(0xFF, 0x70, 0x70) : Color.Red); } }

        static public Color OnSelection(Color color)
        {
            if (color.IsEmpty || color.GetSaturation() < 0.25f || IsGreyish(color))
                return Color.Empty;
            int argb = color.ToArgb();
            if (argb == Color.Red.ToArgb())
                return EyeCare ? Color.FromArgb(0xA8, 0x4A, 0x43) : Color.FromArgb(0xFF, 0x70, 0x70);
            if (argb == Color.Green.ToArgb())
                return EyeCare ? Color.FromArgb(0x3C, 0x70, 0x4A) : Color.LightGreen;
            if (argb == Color.FromArgb(0xB3, 0x59, 0x00).ToArgb())
                return EyeCare ? Color.FromArgb(0x8D, 0x5B, 0x2B) : Color.FromArgb(0xFF, 0xB3, 0x66);
            Color back = GridSelection;
            if (Contrast(color, back) >= SELECTION_CONTRAST)
                return color;
            bool darken = Contrast(Color.Black, back) >= Contrast(Color.White, back);
            float h = color.GetHue(), s = color.GetSaturation(), l = color.GetBrightness();
            Color candidate = color;
            for (int step = 1; step <= 100; ++step)
            {
                float l2 = darken ? l * (1 - step / 100f) : l + (1 - l) * step / 100f;
                candidate = FromHsl(h, s, l2);
                if (Contrast(candidate, back) >= SELECTION_CONTRAST)
                    break;
            }
            return candidate;
        }

        const double SELECTION_CONTRAST = 3.0;

        static bool IsGreyish(Color c)
        {
            return Math.Max(c.R, Math.Max(c.G, c.B)) - Math.Min(c.R, Math.Min(c.G, c.B)) < 32;
        }

        static double Luminance(Color c)
        {
            Func<int, double> lin = v => { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * lin(c.R) + 0.7152 * lin(c.G) + 0.0722 * lin(c.B);
        }

        static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        static Color FromHsl(float h, float s, float l)
        {
            float c = (1 - Math.Abs(2 * l - 1)) * s;
            float x = c * (1 - Math.Abs(h / 60f % 2 - 1));
            float m = l - c / 2;
            float r, g, b;
            if (h < 60) { r = c; g = x; b = 0; }
            else if (h < 120) { r = x; g = c; b = 0; }
            else if (h < 180) { r = 0; g = c; b = x; }
            else if (h < 240) { r = 0; g = x; b = c; }
            else if (h < 300) { r = x; g = 0; b = c; }
            else { r = c; g = 0; b = x; }
            Func<float, int> to = v => Math.Max(0, Math.Min(255, (int)Math.Round((v + m) * 255)));
            return Color.FromArgb(to(r), to(g), to(b));
        }

        static public Color PreviewBackground { get { return EyeCare ? EyeCarePreview : (Dark ? Color.FromArgb(0x2B, 0x2B, 0x2B) : Color.DarkGray); } }
        static public Color CellSeparator { get { return EyeCare ? EyeCareBorder : (Dark ? SystemColors.ControlDark : Color.LightGray); } }
        static public Color Link { get { return EyeCare ? Color.FromArgb(0x4C, 0x70, 0x53) : (Dark ? Color.FromArgb(0x4D, 0xA3, 0xFF) : Color.Empty); } }

        static public void SetBorder(Label label)
        {
            if (Themed)
                SetLine(label);
            else
                label.BorderStyle = BorderStyle.Fixed3D;
        }

        static public void SetBorder(Panel panel)
        {
            if (Themed)
            {
                panel.Padding = new Padding(1);
                SetLine(panel);
            }
            else
                panel.BorderStyle = BorderStyle.Fixed3D;
        }

        static public void SetBorder(PictureBox pictureBox)
        {
            if (Themed)
                SetLine(pictureBox);
            else
                pictureBox.BorderStyle = BorderStyle.Fixed3D;
        }

        static private void SetLine(Control control)
        {
            control.Paint += new PaintEventHandler(OnPaintLine);
            control.Resize += new System.EventHandler(OnResizeLine);
        }

        static private void OnPaintLine(object sender, PaintEventArgs e)
        {
            Control control = (Control)sender;
            using (Pen pen = new Pen(BorderColor))
                e.Graphics.DrawRectangle(pen, 0, 0, control.Width - 1, control.Height - 1);
        }

        static private void OnResizeLine(object sender, System.EventArgs e)
        {
            ((Control)sender).Invalidate();
        }

        static public BorderStyle SplitContainerBorder { get { return Themed ? BorderStyle.None : BorderStyle.Fixed3D; } }
        static public BorderStyle ResultsTableBorder { get { return Themed ? BorderStyle.None : BorderStyle.FixedSingle; } }

        static public void SetBorder(ToolStripStatusLabel label)
        {
            if (Themed)
            {
                label.BorderSides = ToolStripStatusLabelBorderSides.None;
                label.DisplayStyle = ToolStripItemDisplayStyle.None;
                label.Paint += new PaintEventHandler(OnPaintStatusLabel);
            }
            else
            {
                label.BorderStyle = Border3DStyle.SunkenOuter;
                label.BorderSides = ToolStripStatusLabelBorderSides.All;
            }
        }

        static private void OnPaintStatusLabel(object sender, PaintEventArgs e)
        {
            ToolStripItem item = (ToolStripItem)sender;
            Rectangle text = new Rectangle(2, 0, item.Width - 5, item.Height);
            TextRenderer.DrawText(e.Graphics, item.Text, item.Font, text, Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using (Pen pen = new Pen(BorderColor))
                e.Graphics.DrawLine(pen, item.Width - 1, 2, item.Width - 1, item.Height - 3);
        }

        static public Control Framed(TextBox textBox)
        {
            if (!Themed)
                return textBox;
            int height = textBox.PreferredHeight;
            textBox.BorderStyle = BorderStyle.None;
            return new FrameHost(textBox, height);
        }

        static public Control Framed(NumericUpDown numericUpDown)
        {
            if (!Themed)
                return numericUpDown;
            int height = numericUpDown.PreferredHeight;
            numericUpDown.BorderStyle = BorderStyle.None;
            return new FrameHost(numericUpDown, height);
        }

        static public Control Framed(ListBox listBox)
        {
            if (!Themed)
                return listBox;
            listBox.BorderStyle = BorderStyle.None;
            return new FrameHost(listBox, listBox.Height);
        }

        private class FrameHost : Panel
        {
            private readonly Control m_inner;
            private readonly TextPartPlacer m_textPart;

            public FrameHost(Control inner, int height)
            {
                m_inner = inner;
                if (inner is UpDownBase)
                    foreach (Control child in inner.Controls)
                        if (child is TextBoxBase)
                            m_textPart = new TextPartPlacer(child);
                Margin = inner.Margin;
                Dock = inner.Dock;
                Anchor = inner.Anchor;
                Size = new Size(inner.Width, height);
                BackColor = inner.BackColor;
                ResizeRedraw = true;
                inner.Margin = new Padding(0);
                inner.Dock = DockStyle.None;
                inner.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                inner.BackColorChanged += new System.EventHandler(OnInnerBackColorChanged);
                Controls.Add(inner);
            }

            private void OnInnerBackColorChanged(object sender, System.EventArgs e)
            {
                BackColor = m_inner.BackColor;
            }

            protected override void OnLayout(LayoutEventArgs e)
            {
                base.OnLayout(e);
                if (m_inner is ListBox)
                {
                    m_inner.SetBounds(1, 1, Width - 2, Height - 2);
                    return;
                }
                int line = m_inner.Font.Height;
                int lineTop = (Height - line + 1) / 2;
                if (m_textPart != null)
                {
                    m_inner.SetBounds(3, (Height - m_inner.Height) / 2, Width - 5, m_inner.Height);
                    m_textPart.Place(lineTop - m_inner.Top, line);
                }
                else
                    m_inner.SetBounds(3, lineTop, Width - 5, line);
            }

            private class TextPartPlacer : NativeWindow
            {
                private const int WM_WINDOWPOSCHANGING = 0x0046;
                private const int SWP_NOSIZE = 0x0001;
                private const int SWP_NOMOVE = 0x0002;

                [StructLayout(LayoutKind.Sequential)]
                private struct WINDOWPOS
                {
                    public System.IntPtr hwnd, hwndInsertAfter;
                    public int x, y, cx, cy, flags;
                }

                private readonly Control m_control;
                private int m_top, m_height;

                public TextPartPlacer(Control control)
                {
                    m_control = control;
                    control.HandleCreated += delegate { AssignHandle(control.Handle); };
                    control.HandleDestroyed += delegate { ReleaseHandle(); };
                    if (control.IsHandleCreated)
                        AssignHandle(control.Handle);
                }

                public void Place(int top, int height)
                {
                    m_top = top;
                    m_height = height;
                    if (m_control.Top != top || m_control.Height != height)
                        m_control.SetBounds(m_control.Left, top, m_control.Width, height);
                }

                protected override void WndProc(ref Message m)
                {
                    if (m.Msg == WM_WINDOWPOSCHANGING && m_height > 0)
                    {
                        WINDOWPOS pos = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
                        if ((pos.flags & SWP_NOMOVE) != 0)
                            pos.x = m_control.Left;
                        if ((pos.flags & SWP_NOSIZE) != 0)
                            pos.cx = m_control.Width;
                        pos.y = m_top;
                        pos.cy = m_height;
                        pos.flags &= ~(SWP_NOMOVE | SWP_NOSIZE);
                        Marshal.StructureToPtr(pos, m.LParam, false);
                    }
                    base.WndProc(ref m);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                using (Pen pen = new Pen(BorderColor))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
