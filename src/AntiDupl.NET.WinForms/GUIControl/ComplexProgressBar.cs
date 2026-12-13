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
using System.Windows.Forms;
using System.Drawing;
using System.ComponentModel;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Draws the overall progress and the secondary worker progress segment.
    /// </summary>
    public class ComplexProgressBar : ProgressBar
    {
        private int m_firstValue = 0;
        /// <summary>
        /// Gets or sets the primary progress value, expressed in the control's
        /// <see cref="ProgressBar.Minimum"/> to <see cref="ProgressBar.Maximum"/> range.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int FirstValue
        {
            get { return m_firstValue; }
            set
            {
                if (m_firstValue != value)
                {
                    m_firstValue = value;
                    Invalidate();
                }
            }
        }

        private int m_secondValue = 0;
        /// <summary>
        /// Gets or sets the secondary progress value behind the primary segment.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int SecondValue
        {
            get { return m_secondValue; }
            set
            {
                if (m_secondValue != value)
                {
                    m_secondValue = value;
                    Invalidate();
                }
            }
        }

        /// <summary>
        /// Gets or sets the foreground color used for the primary progress segment.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color FirstForeColor
        {
            get { return ForeColor; }
            set { ForeColor = value; }
        }

        private Color m_secondForeColor;
        /// <summary>
        /// Gets or sets the foreground color used for the secondary progress segment.
        /// </summary>
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Color SecondForeColor
        {
            get { return m_secondForeColor; }
            set
            {
                m_secondForeColor = value;
                Invalidate();
            }
        }

        /// <summary>
        /// Initializes a progress bar that can display a secondary progress segment.
        /// </summary>
        public ComplexProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            m_secondForeColor = Color.FromArgb(
                (ForeColor.R + BackColor.R) / 2,
                (ForeColor.G + BackColor.G) / 2,
                (ForeColor.B + BackColor.B) / 2);
        }

        private int GetSegmentWidth(int value, int availableWidth)
        {
            int range = Maximum - Minimum;
            if (range <= 0 || availableWidth <= 0)
                return 0;

            long normalized = (long)value - Minimum;
            normalized = Math.Max(0L, Math.Min((long)range, normalized));
            return (int)(normalized * availableWidth / range);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            int availableWidth = Math.Max(0, ClientSize.Width - 2);
            int availableHeight = Math.Max(0, ClientSize.Height - 2);
            if (availableWidth == 0 || availableHeight == 0 || Maximum <= Minimum)
                return;

            int secondWidth = GetSegmentWidth(SecondValue, availableWidth);
            int firstWidth = GetSegmentWidth(FirstValue, availableWidth);
            if (secondWidth > 0)
            {
                using (Brush secondBrush = new SolidBrush(SecondForeColor))
                    e.Graphics.FillRectangle(secondBrush, 1, 1, secondWidth, availableHeight);
            }
            if (firstWidth > 0)
            {
                using (Brush firstBrush = new SolidBrush(FirstForeColor))
                    e.Graphics.FillRectangle(firstBrush, 1, 1, firstWidth, availableHeight);
            }
        }
    }
}
