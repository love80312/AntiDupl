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
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Keeps the normal Windows renderer for system/light mode and applies
    /// the application's selection and surface colours in dark/eye-care mode.
    /// </summary>
    public class ThemedToolStripRenderer : ToolStripSystemRenderer
    {
        private const int FRAME_WIDTH = 3;
        private Rectangle m_frameDrawing;

        /// <summary>Assign the shared renderer to a menu or toolbar.</summary>
        static public void Set(ToolStrip toolStrip)
        {
            if (toolStrip != null)
                toolStrip.Renderer = new ThemedToolStripRenderer();
        }

        /// <summary>
        /// A menu item whose sub-menu is still open while the pointer has
        /// moved to another item. Do not leave the old item highlighted.
        /// </summary>
        static private bool Left(ToolStripItem item)
        {
            if (item == null || item.Selected || !item.Pressed || !item.IsOnDropDown || item.Owner == null)
                return false;

            foreach (ToolStripItem other in item.Owner.Items)
            {
                if (other != item && other.Selected)
                    return true;
            }
            return false;
        }

        static private bool Themed
        {
            get { return Application.IsDarkModeEnabled || ThemeColors.IsEyeCareModeEnabled; }
        }

        static private bool Highlighted(ToolStripItem item)
        {
            return Themed && item != null && item.Enabled &&
                (item.Selected || item.Pressed) && !Left(item);
        }

        static private void Fill(Graphics graphics, Rectangle bounds, Color color)
        {
            using (SolidBrush brush = new SolidBrush(color))
                graphics.FillRectangle(brush, bounds);
        }

        /// <summary>
        /// A button whose checked state lights only a frame around its image.
        /// </summary>
        public ToolStripButton FramedWhenChecked { get; set; }

        private static Rectangle DrawingBounds(Image image)
        {
            if (image == null)
                return Rectangle.Empty;

            using (Bitmap bitmap = new Bitmap(image))
            {
                int left = bitmap.Width, top = bitmap.Height, right = 0, bottom = 0;
                for (int y = 0; y < bitmap.Height; y++)
                {
                    for (int x = 0; x < bitmap.Width; x++)
                    {
                        if (bitmap.GetPixel(x, y).A != 0)
                        {
                            left = Math.Min(left, x);
                            top = Math.Min(top, y);
                            right = Math.Max(right, x + 1);
                            bottom = Math.Max(bottom, y + 1);
                        }
                    }
                }

                return right > left && bottom > top
                    ? Rectangle.FromLTRB(left, top, right, bottom)
                    : Rectangle.Empty;
            }
        }

        private Region Frame(ToolStripItem item)
        {
            if (m_frameDrawing.IsEmpty)
                m_frameDrawing = DrawingBounds(item.Image);

            Rectangle drawing = m_frameDrawing;
            drawing.Offset((item.Width - item.Image.Width) / 2, (item.Height - item.Image.Height) / 2);
            Rectangle outer = drawing;
            outer.Inflate(FRAME_WIDTH, FRAME_WIDTH);
            Region frame = new Region(outer);
            frame.Exclude(drawing);
            return frame;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            if (ThemeColors.IsEyeCareModeEnabled)
                Fill(e.Graphics, e.AffectedBounds, ThemeColors.ToolStripBackground);
            else
                base.OnRenderToolStripBackground(e);
        }

        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            bool framed = e.Item == FramedWhenChecked && FramedWhenChecked.Checked;
            Region originalClip = framed ? e.Graphics.Clip : null;
            if (framed)
            {
                using (Region frame = Frame(e.Item))
                    e.Graphics.SetClip(frame, CombineMode.Intersect);
            }

            if (Highlighted(e.Item))
                Fill(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), ThemeColors.Selection);
            else if (ThemeColors.IsEyeCareModeEnabled)
                Fill(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), ThemeColors.ToolStripBackground);
            else
                base.OnRenderButtonBackground(e);

            if (framed)
            {
                e.Graphics.Clip = originalClip;
                originalClip.Dispose();
            }
        }

        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (Highlighted(e.Item))
                Fill(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), ThemeColors.Selection);
            else if (ThemeColors.IsEyeCareModeEnabled)
                Fill(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), ThemeColors.ToolStripBackground);
            else
                base.OnRenderDropDownButtonBackground(e);
        }

        protected override void OnRenderSplitButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (Highlighted(e.Item))
                Fill(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), ThemeColors.Selection);
            else if (ThemeColors.IsEyeCareModeEnabled)
                Fill(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), ThemeColors.ToolStripBackground);
            else
                base.OnRenderSplitButtonBackground(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (Highlighted(e.Item))
            {
                Rectangle bounds = new Rectangle(Point.Empty, e.Item.Size);
                if (e.Item.IsOnDropDown)
                    bounds.Inflate(-2, 0);
                Fill(e.Graphics, bounds, ThemeColors.Selection);
            }
            else if (ThemeColors.IsEyeCareModeEnabled)
            {
                Fill(e.Graphics, new Rectangle(Point.Empty, e.Item.Size), ThemeColors.ToolStripBackground);
            }
            else if (!Left(e.Item))
            {
                base.OnRenderMenuItemBackground(e);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (Highlighted(e.Item))
                e.TextColor = ThemeColors.SelectionText;
            else if (ThemeColors.IsEyeCareModeEnabled)
                e.TextColor = ThemeColors.Text;
            else if (Left(e.Item))
                e.TextColor = e.Item.ForeColor;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            if (Highlighted(e.Item))
                e.ArrowColor = ThemeColors.SelectionText;
            else if (ThemeColors.IsEyeCareModeEnabled)
                e.ArrowColor = ThemeColors.Text;
            else if (Left(e.Item))
                e.ArrowColor = e.Item.ForeColor;
            base.OnRenderArrow(e);
        }
    }
}
