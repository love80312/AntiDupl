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
    /// Central palette and lightweight control styling for every WinForms view.
    /// The default light palette uses a quiet neutral workspace, white content
    /// surfaces, clear text contrast and restrained selection accents. Dark and
    /// soft-green eye-care modes remain available without changing app settings.
    /// </summary>
    static public class ThemeColors
    {
        static private bool m_eyeCareMode;
        static private bool Dark { get { return Application.IsDarkModeEnabled; } }
        static private bool EyeCare { get { return m_eyeCareMode && !Dark; } }

        // Modern light surfaces.
        static private readonly Color LightWindow = Color.FromArgb(0xF3, 0xF5, 0xF8);
        static private readonly Color LightSurface = Color.FromArgb(0xFF, 0xFF, 0xFF);
        static private readonly Color LightInput = Color.FromArgb(0xFF, 0xFF, 0xFF);
        static private readonly Color LightText = Color.FromArgb(0x1F, 0x29, 0x37);
        static private readonly Color LightMutedText = Color.FromArgb(0x5F, 0x6B, 0x7A);
        static private readonly Color LightBorder = Color.FromArgb(0xD8, 0xDE, 0xE8);
        static private readonly Color LightSelection = Color.FromArgb(0xE4, 0xEE, 0xFF);
        static private readonly Color LightSelectionText = Color.FromArgb(0x18, 0x3D, 0x73);
        static private readonly Color LightPreview = Color.FromArgb(0xED, 0xF1, 0xF5);
        static private readonly Color LightToolStrip = Color.FromArgb(0xF8, 0xFA, 0xFC);
        static private readonly Color LightAlternateRow = Color.FromArgb(0xF7, 0xF9, 0xFC);
        static private readonly Color LightAccent = Color.FromArgb(0x25, 0x63, 0xEB);

        // Existing eye-care palette.
        static private readonly Color EyeCareWindow = Color.FromArgb(0xE9, 0xEF, 0xE4);
        static private readonly Color EyeCareSurface = Color.FromArgb(0xE3, 0xEB, 0xDE);
        static private readonly Color EyeCareInput = Color.FromArgb(0xF6, 0xF8, 0xF2);
        static private readonly Color EyeCareText = Color.FromArgb(0x2B, 0x3A, 0x2E);
        static private readonly Color EyeCareBorder = Color.FromArgb(0xB7, 0xC5, 0xB2);
        static private readonly Color EyeCareSelection = Color.FromArgb(0xC9, 0xDD, 0xC2);
        static private readonly Color EyeCarePreview = Color.FromArgb(0xDB, 0xE4, 0xD7);
        static private readonly Color EyeCareToolStrip = Color.FromArgb(0xE0, 0xE9, 0xDB);

        static private Color BorderColor
        {
            get
            {
                if (EyeCare) return EyeCareBorder;
                if (Dark) return Color.FromArgb(0x4B, 0x55, 0x63);
                return LightBorder;
            }
        }

        /// <summary>True when the soft-green eye-care palette is active.</summary>
        static public bool IsEyeCareModeEnabled { get { return EyeCare; } }

        /// <summary>True when the application uses its shared palette renderer.</summary>
        static public bool IsCustomRendererEnabled { get { return true; } }

        /// <summary>Choose the application palette before the first Form is created.</summary>
        static public void SetEyeCareMode(bool enabled)
        {
            m_eyeCareMode = enabled;
        }

        /// <summary>Background used by menus and toolbars.</summary>
        static public Color ToolStripBackground
        {
            get
            {
                if (EyeCare) return EyeCareToolStrip;
                if (Dark) return Color.FromArgb(0x26, 0x2B, 0x33);
                return LightToolStrip;
            }
        }

        /// <summary>Primary foreground colour for application controls.</summary>
        static public Color Text
        {
            get
            {
                if (EyeCare) return EyeCareText;
                if (Dark) return Color.FromArgb(0xF3, 0xF4, 0xF6);
                return LightText;
            }
        }

        /// <summary>Secondary text colour for subdued status information.</summary>
        static public Color MutedText
        {
            get
            {
                if (EyeCare) return Color.FromArgb(0x5B, 0x6A, 0x5C);
                if (Dark) return Color.FromArgb(0xB6, 0xC0, 0xCE);
                return LightMutedText;
            }
        }

        /// <summary>Default content surface for panels, tabs and groups.</summary>
        static public Color SurfaceBackground
        {
            get
            {
                if (EyeCare) return EyeCareSurface;
                if (Dark) return Color.FromArgb(0x2D, 0x34, 0x3F);
                return LightSurface;
            }
        }

        /// <summary>Input control background.</summary>
        static public Color InputBackground
        {
            get
            {
                if (EyeCare) return EyeCareInput;
                if (Dark) return Color.FromArgb(0x20, 0x25, 0x2D);
                return LightInput;
            }
        }

        /// <summary>Selected rows and controls.</summary>
        static public Color Selection
        {
            get
            {
                if (EyeCare) return EyeCareSelection;
                if (Dark) return Color.FromArgb(0x1E, 0x4C, 0x8A);
                return LightSelection;
            }
        }

        /// <summary>Text colour used on selected controls.</summary>
        static public Color SelectionText
        {
            get
            {
                if (EyeCare) return EyeCareText;
                if (Dark) return Text;
                return LightSelectionText;
            }
        }

        /// <summary>Selected rows in the results table.</summary>
        static public Color GridSelection { get { return Selection; } }

        /// <summary>Selected row text in the results table.</summary>
        static public Color GridSelectionText { get { return SelectionText; } }

        /// <summary>Draw a subtle outline around the current row in light themes.</summary>
        static public bool CurrentRowOutline { get { return !Dark; } }

        /// <summary>
        /// Applies the shared palette after a form has constructed its controls.
        /// Styling is performed once per form and uses native WinForms controls;
        /// no animation, timer or per-frame drawing is introduced.
        /// </summary>
        static public void Apply(Form form)
        {
            if (form == null || form.IsDisposed)
                return;

            form.BackColor = WindowBackground;
            form.ForeColor = Text;
            ApplyToControls(form);

            if (Dark)
                HideUntilPainted(form);
        }

        static private Color WindowBackground
        {
            get
            {
                if (EyeCare) return EyeCareWindow;
                if (Dark) return Color.FromArgb(0x20, 0x25, 0x2D);
                return LightWindow;
            }
        }

        static private void ApplyToControls(Control parent)
        {
            foreach (Control control in parent.Controls)
            {
                control.ForeColor = Text;

                if (control.ContextMenuStrip != null)
                {
                    ApplyToolStrip(control.ContextMenuStrip);
                }

                if (control is ToolStrip toolStrip)
                {
                    ApplyToolStrip(toolStrip);
                }
                else if (control is PictureBoxPanel)
                {
                    control.BackColor = PreviewBackground;
                }
                else if (control is TextBoxBase || control is ComboBox || control is NumericUpDown || control is ListBox)
                {
                    control.BackColor = InputBackground;
                    if (control is ComboBox comboBox)
                    {
                        comboBox.FlatStyle = FlatStyle.Flat;
                        comboBox.IntegralHeight = true;
                    }
                }
                else if (control is DataGridView grid)
                {
                    grid.BackgroundColor = SurfaceBackground;
                    grid.GridColor = CellSeparator;
                    grid.BorderStyle = ResultsTableBorder;
                    grid.DefaultCellStyle.BackColor = InputBackground;
                    grid.DefaultCellStyle.ForeColor = Text;
                    grid.DefaultCellStyle.SelectionBackColor = GridSelection;
                    grid.DefaultCellStyle.SelectionForeColor = GridSelectionText;
                    grid.AlternatingRowsDefaultCellStyle.BackColor = EyeCare ? EyeCareWindow :
                        (Dark ? Color.FromArgb(0x27, 0x2E, 0x38) : LightAlternateRow);
                    grid.ColumnHeadersDefaultCellStyle.BackColor = SurfaceBackground;
                    grid.ColumnHeadersDefaultCellStyle.ForeColor = Text;
                    grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceBackground;
                    grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Text;
                    grid.EnableHeadersVisualStyles = false;
                }
                else if (control is ListView listView)
                {
                    listView.BackColor = InputBackground;
                    listView.ForeColor = Text;
                }
                else if (control is Button button)
                {
                    button.BackColor = SurfaceBackground;
                    button.ForeColor = Text;
                    button.FlatStyle = FlatStyle.Flat;
                    button.UseVisualStyleBackColor = false;
                    button.FlatAppearance.BorderColor = BorderColor;
                    button.FlatAppearance.BorderSize = 1;
                    button.FlatAppearance.MouseOverBackColor = Selection;
                    button.FlatAppearance.MouseDownBackColor = Selection;
                }
                else if (control is CheckBox checkBox)
                {
                    checkBox.BackColor = control.Parent == null ? WindowBackground : control.Parent.BackColor;
                    checkBox.UseVisualStyleBackColor = false;
                }
                else if (control is RadioButton radioButton)
                {
                    radioButton.BackColor = control.Parent == null ? WindowBackground : control.Parent.BackColor;
                    radioButton.UseVisualStyleBackColor = false;
                }
                else if (control is TabPage || control is GroupBox || control is UserControl || control is Panel)
                {
                    control.BackColor = SurfaceBackground;
                }
                else if (control is TabControl tabControl)
                {
                    control.BackColor = WindowBackground;
                    if (Dark)
                        tabControl.HandleCreated += new EventHandler(OnTabControlHandleCreated);
                }
                else if (control is Form)
                {
                    control.BackColor = WindowBackground;
                }
                else if (control is Label label && label.BackColor != Color.Transparent)
                {
                    label.BackColor = control.Parent == null ? WindowBackground : control.Parent.BackColor;
                }

                if (control.HasChildren)
                    ApplyToControls(control);
            }
        }

        static private void ApplyToolStrip(ToolStrip toolStrip)
        {
            toolStrip.BackColor = ToolStripBackground;
            toolStrip.ForeColor = Text;
            toolStrip.ShowItemToolTips = true;
            foreach (ToolStripItem item in toolStrip.Items)
            {
                ToolStripControlHost host = item as ToolStripControlHost;
                if (host == null || host.Control == null)
                    continue;

                host.Control.BackColor = InputBackground;
                host.Control.ForeColor = Text;
                ComboBox comboBox = host.Control as ComboBox;
                if (comboBox != null)
                {
                    comboBox.FlatStyle = FlatStyle.Flat;
                    comboBox.IntegralHeight = true;
                }
            }

            // Preserve per-toolbar renderer state, such as the checked-state
            // frame used by the difference-highlight command button.
            if (!(toolStrip.Renderer is ThemedToolStripRenderer))
                ThemedToolStripRenderer.Set(toolStrip);
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static private extern int SetWindowTheme(IntPtr hwnd, string appName, string idList);

        static private void OnTabControlHandleCreated(object sender, EventArgs e)
        {
            TabControl tabControl = sender as TabControl;
            if (tabControl == null || tabControl.IsDisposed || !tabControl.IsHandleCreated)
                return;

            try
            {
                tabControl.BeginInvoke(new Action(() => SetComboBoxTheme(tabControl)));
            }
            catch (InvalidOperationException)
            {
                // The tab control can be disposed before the native theme pass is queued.
            }
        }

        static private void SetComboBoxTheme(Control parent)
        {
            if (parent == null || parent.IsDisposed)
                return;

            foreach (Control control in parent.Controls)
            {
                ComboBox comboBox = control as ComboBox;
                if (comboBox != null && comboBox.IsHandleCreated)
                {
                    try
                    {
                        SetWindowTheme(comboBox.Handle, "DarkMode_CFD", null);
                        comboBox.Invalidate();
                    }
                    catch (DllNotFoundException)
                    {
                        // Keep controls usable where the native theme API is unavailable.
                    }
                    catch (EntryPointNotFoundException)
                    {
                        // Keep controls usable where the native theme API is unavailable.
                    }
                }
                if (control.HasChildren)
                    SetComboBoxTheme(control);
            }
        }

        [DllImport("dwmapi.dll")]
        static private extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        static private extern bool RedrawWindow(IntPtr hwnd, IntPtr rect, IntPtr region, uint flags);

        private const int DWMWA_CLOAK = 13;
        private const uint RDW_INVALIDATE = 0x0001, RDW_ALLCHILDREN = 0x0080, RDW_UPDATENOW = 0x0100;

        // Avoid a white flash before a dark window and its child controls paint.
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
                if (!form.IsDisposed && form.IsHandleCreated)
                {
                    try
                    {
                        form.BeginInvoke(new Action(() =>
                        {
                            if (form.IsDisposed || !form.IsHandleCreated)
                                return;
                            RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero,
                                RDW_INVALIDATE | RDW_ALLCHILDREN | RDW_UPDATENOW);
                            SetCloak(form, false);
                        }));
                    }
                    catch (InvalidOperationException)
                    {
                        // The form may be closing while its first paint is queued.
                    }
                }
            };
        }

        static private void SetCloak(Form form, bool cloak)
        {
            if (form == null || form.IsDisposed || !form.IsHandleCreated)
                return;
            try
            {
                int value = cloak ? 1 : 0;
                DwmSetWindowAttribute(form.Handle, DWMWA_CLOAK, ref value, sizeof(int));
            }
            catch (DllNotFoundException)
            {
                // DWM is not available in some remote/legacy desktop sessions.
            }
            catch (EntryPointNotFoundException)
            {
                // Keep the form usable when a desktop compositor API is absent.
            }
        }

        static public Color Worse
        {
            get
            {
                if (EyeCare) return Color.FromArgb(0xB4, 0x4F, 0x48);
                if (Dark) return Color.FromArgb(0xFF, 0x70, 0x70);
                return Color.FromArgb(0xC4, 0x2B, 0x32);
            }
        }

        /// <summary>Returns a selection-safe version of a diagnostic colour.</summary>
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
            Func<int, double> lin = v =>
            {
                double x = v / 255.0;
                return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
            };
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

        static public Color PreviewBackground
        {
            get
            {
                if (EyeCare) return EyeCarePreview;
                if (Dark) return Color.FromArgb(0x1B, 0x20, 0x27);
                return LightPreview;
            }
        }

        static public Color CellSeparator
        {
            get
            {
                if (EyeCare) return EyeCareBorder;
                if (Dark) return Color.FromArgb(0x4B, 0x55, 0x63);
                return LightBorder;
            }
        }

        static public Color Link
        {
            get
            {
                if (EyeCare) return Color.FromArgb(0x4C, 0x70, 0x53);
                if (Dark) return Color.FromArgb(0x67, 0xB0, 0xFF);
                return LightAccent;
            }
        }

        static public void SetBorder(Label label)
        {
            if (label == null) return;
            label.BorderStyle = BorderStyle.None;
            SetLine(label);
        }

        static public void SetBorder(Panel panel)
        {
            if (panel == null) return;
            panel.Padding = new Padding(1);
            SetLine(panel);
        }

        static public void SetBorder(PictureBox pictureBox)
        {
            if (pictureBox == null) return;
            pictureBox.BorderStyle = BorderStyle.None;
            SetLine(pictureBox);
        }

        static private void SetLine(Control control)
        {
            control.Paint += new PaintEventHandler(OnPaintLine);
            control.Resize += new EventHandler(OnResizeLine);
        }

        static private void OnPaintLine(object sender, PaintEventArgs e)
        {
            Control control = (Control)sender;
            if (control.Width <= 1 || control.Height <= 1)
                return;
            using (Pen pen = new Pen(BorderColor))
                e.Graphics.DrawRectangle(pen, 0, 0, control.Width - 1, control.Height - 1);
        }

        static private void OnResizeLine(object sender, EventArgs e)
        {
            ((Control)sender).Invalidate();
        }

        static public BorderStyle SplitContainerBorder { get { return BorderStyle.None; } }
        static public BorderStyle ResultsTableBorder { get { return BorderStyle.FixedSingle; } }

        static public void SetBorder(ToolStripStatusLabel label)
        {
            if (label == null) return;
            label.BorderSides = ToolStripStatusLabelBorderSides.None;
            label.DisplayStyle = ToolStripItemDisplayStyle.None;
            label.Paint += new PaintEventHandler(OnPaintStatusLabel);
        }

        static private void OnPaintStatusLabel(object sender, PaintEventArgs e)
        {
            ToolStripItem item = (ToolStripItem)sender;
            Rectangle text = new Rectangle(2, 0, Math.Max(0, item.Width - 5), item.Height);
            TextRenderer.DrawText(e.Graphics, item.Text, item.Font, text, Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            using (Pen pen = new Pen(BorderColor))
                e.Graphics.DrawLine(pen, item.Width - 1, 3, item.Width - 1, item.Height - 4);
        }

        static public Control Framed(TextBox textBox)
        {
            if (textBox == null || !IsCustomRendererEnabled)
                return textBox;
            int height = textBox.PreferredHeight;
            textBox.BorderStyle = BorderStyle.None;
            return new FrameHost(textBox, height);
        }

        static public Control Framed(NumericUpDown numericUpDown)
        {
            if (numericUpDown == null || !IsCustomRendererEnabled)
                return numericUpDown;
            int height = numericUpDown.PreferredHeight;
            numericUpDown.BorderStyle = BorderStyle.None;
            return new FrameHost(numericUpDown, height);
        }

        static public Control Framed(ListBox listBox)
        {
            if (listBox == null || !IsCustomRendererEnabled)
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
                BackColor = InputBackground;
                ResizeRedraw = true;
                inner.Margin = new Padding(0);
                inner.Dock = DockStyle.None;
                inner.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                inner.BackColor = InputBackground;
                inner.BackColorChanged += new EventHandler(OnInnerBackColorChanged);
                Controls.Add(inner);
            }

            private void OnInnerBackColorChanged(object sender, EventArgs e)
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
                    public IntPtr hwnd, hwndInsertAfter;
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
                if (Width > 1 && Height > 1)
                    using (Pen pen = new Pen(BorderColor))
                        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
        }
    }
}
