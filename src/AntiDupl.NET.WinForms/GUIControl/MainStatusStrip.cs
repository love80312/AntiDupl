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
using System.Text;
using System.Windows.Forms;
using System.Drawing;

namespace AntiDupl.NET.WinForms
{
    class MainStatusStrip : StatusStrip
    {
        private MainSplitContainer m_mainSplitContainer;
        private Options m_options;

        private ToolStripStatusLabel m_totalLabel;
        private ToolStripStatusLabel m_currentLabel;
        private ToolStripStatusLabel m_selectedLabel;

        private string m_totalText;
        private string m_currentText;
        private string m_selectedText;

        public MainStatusStrip(MainSplitContainer mainSplitContainer, Options options)
        {
            m_mainSplitContainer = mainSplitContainer;
            m_options = options;
            InitializeComponents();
            UpdateStrings();
            UpdateResults();
        }

        private void InitializeComponents()
        {
            Dock = DockStyle.Bottom;
            AutoSize = true;
            SizingGrip = false;
            Visible = m_options.mainFormOptions.statusStripView;
            LayoutStyle = ToolStripLayoutStyle.HorizontalStackWithOverflow;

            // Keep all three counters on the visible status strip. Allowing
            // overflow can move one or more labels into the hidden chevron menu
            // after a resize or DPI change, making the lower-left values appear
            // to be missing. Their measured text widths already fit the main
            // form's supported minimum width, so an overflow menu is not needed.
            CanOverflow = false;
            ShowItemToolTips = true;

            // Preserve the native Windows status strip in the ordinary light
            // theme. The custom palette only needs its compact themed metrics.
            if (ThemeColors.IsCustomRendererEnabled)
            {
                GripStyle = ToolStripGripStyle.Hidden;
                Padding = new Padding(7, 2, 7, 2);
                BackColor = ThemeColors.ToolStripBackground;
                ForeColor = ThemeColors.Text;
            }

            m_totalLabel = CreateStatusLabel();
            m_currentLabel = CreateStatusLabel();
            m_selectedLabel = CreateStatusLabel();

            Items.Add(m_totalLabel);
            Items.Add(m_currentLabel);
            Items.Add(m_selectedLabel);

            ResumeLayout(false);
            PerformLayout();

            Resources.Strings.OnCurrentChange += new Resources.Strings.CurrentChangeHandler(UpdateStrings);
            m_mainSplitContainer.OnUpdateResults += new MainSplitContainer.UpdateResultsHandler(UpdateResults);
            m_mainSplitContainer.OnSelectedResultsChanged += new MainSplitContainer.SelectedResultsChangedHandler(SelectionChanged);
            m_mainSplitContainer.OnCurrentResultChanged += new MainSplitContainer.CurrentResultChangedHandler(CurrentResultChanged);
            m_options.mainFormOptions.OnStatusStripVisibleChange += new Options.VisibleChangeHandler(OnVisibleChanged);
        }

        private static ToolStripStatusLabel CreateStatusLabel()
        {
            ToolStripStatusLabel label = new ToolStripStatusLabel();
            bool themed = ThemeColors.IsCustomRendererEnabled;
            ThemeColors.SetBorder(label);
            label.Margin = themed ? new Padding(3, 1, 3, 1) : new Padding(0, 2, 2, 0);
            label.Padding = themed ? new Padding(7, 1, 7, 1) : Padding.Empty;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.AutoSize = true;
            label.Overflow = ToolStripItemOverflow.AsNeeded;
            label.Spring = false;
            label.TextDirection = ToolStripTextDirection.Horizontal;
            return label;
        }

        private static void UpdateFullTextToolTip(ToolStripStatusLabel label)
        {
            label.ToolTipText = label.Text;
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            m_totalText = s.MainStatusStrip_TotalLabel_Text;
            m_currentText = s.MainStatusStrip_CurrentLabel_Text;
            m_selectedText = s.MainStatusStrip_SelectedLabel_Text;

            UpdateResults();
        }

        private void UpdateResults()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(m_totalText);
            builder.Append(m_mainSplitContainer.resultsListView.GetTotalResultCount());
            m_totalLabel.Text = builder.ToString();
            UpdateFullTextToolTip(m_totalLabel);

            CurrentResultChanged();
            SelectionChanged();
        }

        private void SelectionChanged()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(m_selectedText);
            int selectedResultCount = m_mainSplitContainer.resultsListView.GetSelectedResultCount();
            if (m_mainSplitContainer.resultsListView.GetTotalResultCount() > 0)
                builder.Append(selectedResultCount);
            else
                builder.Append(0);
            m_selectedLabel.Text = builder.ToString();
            UpdateFullTextToolTip(m_selectedLabel);
        }

        private void OnVisibleChanged(bool visible)
        {
            Visible = visible;
        }

        private void CurrentResultChanged()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(m_currentText);
            builder.Append(m_mainSplitContainer.resultsListView.GetTotalResultCount() > 0 ? m_mainSplitContainer.resultsListView.GetCurrentRowIndex() + 1 : 0);
            m_currentLabel.Text = builder.ToString();
            UpdateFullTextToolTip(m_currentLabel);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Resources.Strings.OnCurrentChange -= new Resources.Strings.CurrentChangeHandler(UpdateStrings);
                if (m_mainSplitContainer != null)
                {
                    m_mainSplitContainer.OnUpdateResults -= new MainSplitContainer.UpdateResultsHandler(UpdateResults);
                    m_mainSplitContainer.OnSelectedResultsChanged -= new MainSplitContainer.SelectedResultsChangedHandler(SelectionChanged);
                    m_mainSplitContainer.OnCurrentResultChanged -= new MainSplitContainer.CurrentResultChangedHandler(CurrentResultChanged);
                }
                if (m_options != null && m_options.mainFormOptions != null)
                    m_options.mainFormOptions.OnStatusStripVisibleChange -= new Options.VisibleChangeHandler(OnVisibleChanged);
            }
            base.Dispose(disposing);
        }
    }
}
