﻿/*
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
using System.ComponentModel;
using System.Globalization;

namespace AntiDupl.NET.WinForms
{
    public class LabeledIntegerEdit : TableLayoutPanel
    {
        private TextBox m_textBox;
        private Label m_label;
        private int m_value = 0;
        private int m_min = int.MinValue;
        private int m_max = int.MaxValue;
        private int m_default = 0;
        private EventHandler m_valueChangedHandler;
        private bool m_updatingText = false;

        public override String Text { get { return m_label.Text; } set { m_label.Text = value; } }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Value
        {
            get { return m_value; }
            set
            {
                if (value > m_max || value < m_min)
                {
                    m_value = m_default;
                }
                else
                {
                    m_value = value;
                }
                SetText(m_value.ToString());
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Min
        {
            get { return m_min; }
            set
            {
                m_min = value;
                m_max = Math.Max(m_max, m_min);
                m_default = Math.Max(m_default, m_min);
                m_value = Math.Max(m_value, m_min);
                SetText(m_value.ToString());
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Max
        {
            get { return m_max; }
            set
            {
                m_max = value;
                m_min = Math.Min(m_min, m_max);
                m_default = Math.Min(m_default, m_max);
                m_value = Math.Min(m_value, m_max);
                SetText(m_value.ToString());
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int Default
        {
            get { return m_default; }
            set
            {
                m_default = value;
                m_min = Math.Min(m_min, m_default);
                m_max = Math.Max(m_default, m_max);
            }
        }

        public LabeledIntegerEdit(int textBoxWidth, int textBoxHeight, EventHandler valueChangedHandler)
        {
            m_valueChangedHandler = valueChangedHandler;

            Location = new System.Drawing.Point(0, 0);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            ColumnCount = 2;
            RowCount = 1;

            m_textBox = new TextBox();
            int measuredTextHeight = TextRenderer.MeasureText("國Ag", m_textBox.Font).Height;
            int requiredHeight = measuredTextHeight + 10;
            m_textBox.Size = new System.Drawing.Size(
                textBoxWidth,
                Math.Max(textBoxHeight, requiredHeight));
            m_textBox.Padding = new Padding(0, 0, 0, 0);
            m_textBox.Margin = new Padding(0, 0, 0, 0);
            m_textBox.Multiline = false;
            // Digits only: an active Chinese (Bopomofo/Pinyin) IME turns number
            // keys into composition text, which this field cannot use.
            m_textBox.ImeMode = ImeMode.Disable;
            m_textBox.TextChanged += new EventHandler(OnTextBoxTextChanged);
            m_textBox.Leave += new EventHandler(OnTextBoxLeave);
            m_textBox.Enter += new EventHandler(OnTextBoxEnter);
            Controls.Add(ThemeColors.Framed(m_textBox), 0, 0);

            m_label = new System.Windows.Forms.Label();
            m_label.AutoSize = true;
            m_label.Padding = new Padding(0, 5, 5, 5);
            Controls.Add(m_label, 1, 0);
        }

        // Entering the field selects the number, so typing replaces it instead
        // of being appended to it (which would usually be out of range).
        private void OnTextBoxEnter(object sender, EventArgs e)
        {
            if (m_textBox.IsHandleCreated)
                m_textBox.BeginInvoke(new Action(m_textBox.SelectAll));
        }

        private void SetText(string text)
        {
            m_updatingText = true;
            try
            {
                m_textBox.Text = text;
            }
            finally
            {
                m_updatingText = false;
            }
        }

        private bool TryParse(out int parsed)
        {
            return int.TryParse(m_textBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed);
        }

        private void Commit(int newValue, object sender, EventArgs e)
        {
            if (newValue == m_value)
                return;

            m_value = newValue;
            if (m_valueChangedHandler != null)
                m_valueChangedHandler(sender, e);
        }

        // The text is never rewritten while the user types, so it can be
        // cleared and retyped freely. A complete, in-range number is accepted
        // at once; anything else is ignored until the field loses focus.
        private void OnTextBoxTextChanged(object sender, EventArgs e)
        {
            if (m_updatingText)
                return;

            int parsed;
            if (TryParse(out parsed) && parsed >= m_min && parsed <= m_max)
                Commit(parsed, sender, e);
        }

        // On leaving the field (which also happens before OK is processed) an
        // out-of-range number is clamped and an unreadable one is discarded,
        // and the box shows the value that is actually in effect.
        private void OnTextBoxLeave(object sender, EventArgs e)
        {
            int parsed;
            if (TryParse(out parsed))
                Commit(Math.Max(m_min, Math.Min(m_max, parsed)), sender, e);

            SetText(m_value.ToString());
        }
    }
}
