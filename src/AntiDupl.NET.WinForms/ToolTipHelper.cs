using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    internal static class ToolTipHelper
    {
        private const float MIN_FONT_SIZE = 12F;
        private const float FONT_FACTOR = 1.1F;
        private const int MAX_WIDTH = 520;
        private const int PADDING = 8;

        private const TextFormatFlags FLAGS =
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;

        private static Font s_font;

        private static Font TipFont
        {
            get
            {
                if (s_font == null)
                {
                    Font baseFont = Control.DefaultFont;
                    s_font = new Font(baseFont.FontFamily,
                        Math.Max(MIN_FONT_SIZE, baseFont.SizeInPoints * FONT_FACTOR),
                        FontStyle.Regular, GraphicsUnit.Point);
                }
                return s_font;
            }
        }

        /// <summary>
        /// A tool tip drawn by the program: the standard one uses a small
        /// fixed system font. Wraps long text and follows the colour theme.
        /// </summary>
        public static ToolTip Create()
        {
            ToolTip toolTip = new ToolTip();
            toolTip.AutoPopDelay = 30000;
            toolTip.InitialDelay = 300;
            toolTip.ReshowDelay = 100;
            toolTip.OwnerDraw = true;
            toolTip.Popup += OnPopup;
            toolTip.Draw += OnDraw;
            return toolTip;
        }

        /// <summary>
        /// Shows the same tip on a control and on everything inside it, so the
        /// tip appears over a label, its number box or a check box alike.
        /// </summary>
        public static void SetAll(ToolTip toolTip, Control control, string text)
        {
            if (toolTip == null || control == null)
                return;

            toolTip.SetToolTip(control, text);
            foreach (Control child in control.Controls)
                SetAll(toolTip, child, text);
        }

        private static float Scale(Control control)
        {
            return control != null ? control.DeviceDpi / 96F : 1F;
        }

        private static void OnPopup(object sender, PopupEventArgs e)
        {
            ToolTip toolTip = (ToolTip)sender;
            string text = toolTip.GetToolTip(e.AssociatedControl) ?? string.Empty;
            float scale = Scale(e.AssociatedControl);
            int padding = (int)(PADDING * scale);
            Size size = TextRenderer.MeasureText(text, TipFont, new Size((int)(MAX_WIDTH * scale), 0), FLAGS);
            e.ToolTipSize = new Size(size.Width + padding * 2, size.Height + padding * 2);
        }

        private static void OnDraw(object sender, DrawToolTipEventArgs e)
        {
            bool themed = ThemeColors.IsCustomRendererEnabled;
            Color back = themed ? ThemeColors.ToolStripBackground : SystemColors.Info;
            Color fore = themed ? ThemeColors.Text : SystemColors.InfoText;
            int padding = (int)(PADDING * Scale(e.AssociatedControl));

            using (SolidBrush brush = new SolidBrush(back))
                e.Graphics.FillRectangle(brush, e.Bounds);
            ControlPaint.DrawBorder(e.Graphics, e.Bounds, ControlPaint.Dark(back), ButtonBorderStyle.Solid);
            Rectangle textBounds = Rectangle.Inflate(e.Bounds, -padding, -padding);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, TipFont, textBounds, fore, FLAGS);
        }
    }
}
