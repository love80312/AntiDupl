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
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    public class SelectHorizontalColumnsForm : Form
    {
        private ResultsListView m_resultsListView;
        private Options m_options;
        private ResultsOptions m_newResultOptions;
        private bool m_inited = false;

        private TableLayoutPanel m_columnsTableLayoutPanel;
        private CheckBox[] m_checkBoxes;
        private Button m_okButton;
        private Button m_cancelButton;
        private CheckBox m_autoFitColumnHeadersCheckBox;

        public SelectHorizontalColumnsForm(ResultsListView resultsListView, Options options)
        {
            if (options.resultsOptions.viewMode != ResultsOptions.ViewMode.HorizontalPairTable)
                throw new Exception("Bad view mode!");

            m_resultsListView = resultsListView;
            m_options = options;
            m_newResultOptions = new ResultsOptions(m_options.resultsOptions);
            InitializeComponents();
            ThemeColors.Apply(this);
            UpdateStrings();
            InitFactory.Layout.GrowToFit(this, m_columnsTableLayoutPanel);
            FitFormToWorkingArea();
            UpdateItemsEnabling();
            GetOptions();
            m_inited = true;
        }

        private void InitializeComponents()
        {
            ClientSize = new System.Drawing.Size(920, 480);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleMode = AutoScaleMode.Dpi;

            TableLayoutPanel mainTableLayoutPanel = InitFactory.Layout.Create(1, 3, 5);
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(mainTableLayoutPanel);

            TableLayoutPanel columnsTableLayoutPanel = InitFactory.Layout.Create(3, 8, 5);
            m_columnsTableLayoutPanel = columnsTableLayoutPanel;
            columnsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            columnsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            columnsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            columnsTableLayoutPanel.AutoSize = true;
            columnsTableLayoutPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            columnsTableLayoutPanel.AutoScroll = true;
            mainTableLayoutPanel.Controls.Add(columnsTableLayoutPanel, 0, 0);

            m_checkBoxes = new CheckBox[(int)ResultsListView.ColumnsTypeHorizontal.Size];
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Type] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Type], 0, 0);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Group] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Group], 0, 1);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.GroupSize] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.GroupSize], 0, 2);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Difference] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Difference], 0, 3);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Defect] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Defect], 0, 4);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Transform] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Transform], 0, 5);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Hint] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Hint], 0, 6);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileName] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileName], 1, 0);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileDirectory] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileDirectory], 1, 1);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageSize] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageSize], 1, 2);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageType] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageType], 1, 3);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlockiness] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlockiness], 1, 4);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlurring] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlurring], 1, 5);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileSize] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileSize], 1, 6);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileTime] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileTime], 1, 7);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileName] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileName], 2, 0);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileDirectory] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileDirectory], 2, 1);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageSize] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageSize], 2, 2);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageType] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageType], 2, 3);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlockiness] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlockiness], 2, 4);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlurring] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlurring], 2, 5);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileSize] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileSize], 2, 6);
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileTime] = InitFactory.CheckBox.Create(OnOptionChanged);
            columnsTableLayoutPanel.Controls.Add(m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileTime], 2, 7);

            m_autoFitColumnHeadersCheckBox = InitFactory.CheckBox.Create(OnOptionChanged);
            mainTableLayoutPanel.Controls.Add(m_autoFitColumnHeadersCheckBox, 0, 1);

            TableLayoutPanel buttonsTableLayoutPanel = InitFactory.Layout.Create(3, 1);
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonsTableLayoutPanel.AutoSize = true;
            buttonsTableLayoutPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            mainTableLayoutPanel.Controls.Add(buttonsTableLayoutPanel, 0, 2);

            m_okButton = new Button();
            m_okButton.AutoSize = true;
            m_okButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            m_okButton.MinimumSize = new System.Drawing.Size(88, 0);
            m_okButton.Margin = new Padding(8, 4, 8, 4);
            m_okButton.Anchor = AnchorStyles.None;
            m_okButton.Click += new System.EventHandler(OnButtonClick);
            buttonsTableLayoutPanel.Controls.Add(m_okButton, 1, 0);

            m_cancelButton = new Button();
            m_cancelButton.AutoSize = true;
            m_cancelButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            m_cancelButton.MinimumSize = new System.Drawing.Size(88, 0);
            m_cancelButton.Margin = new Padding(8, 4, 8, 4);
            m_cancelButton.Anchor = AnchorStyles.None;
            m_cancelButton.Click += new System.EventHandler(OnButtonClick);
            buttonsTableLayoutPanel.Controls.Add(m_cancelButton, 2, 0);
            CancelButton = m_cancelButton;
        }

        private void UpdateStrings()
        {
            Strings s = Resources.Strings.Current;

            Text = s.MainMenu_View_SelectColumnsMenuItem_Text;

            m_okButton.Text = s.OkButton_Text;
            m_cancelButton.Text = s.CancelButton_Text;
            m_autoFitColumnHeadersCheckBox.Text = s.SelectColumnsForm_AutoFitColumnHeadersCheckBox_Text;

            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Type].Text = s.ResultsListView_Type_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Group].Text = s.ResultsListView_Group_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.GroupSize].Text = s.ResultsListView_GroupSize_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Difference].Text = s.ResultsListView_Difference_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Defect].Text = s.ResultsListView_Defect_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Transform].Text = s.ResultsListView_Transform_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.Hint].Text = s.ResultsListView_Hint_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileName].Text = s.ResultsListView_FirstFileName_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileDirectory].Text = s.ResultsListView_FirstFileDirectory_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageSize].Text = s.ResultsListView_FirstImageSize_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstImageType].Text = s.ResultsListView_FirstImageType_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlockiness].Text = s.ResultsListView_FirstBlockiness_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstBlurring].Text = s.ResultsListView_FirstBlurring_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileSize].Text = s.ResultsListView_FirstFileSize_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.FirstFileTime].Text = s.ResultsListView_FirstFileTime_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileName].Text = s.ResultsListView_SecondFileName_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileDirectory].Text = s.ResultsListView_SecondFileDirectory_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageSize].Text = s.ResultsListView_SecondImageSize_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondImageType].Text = s.ResultsListView_SecondImageType_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlockiness].Text = s.ResultsListView_SecondBlockiness_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondBlurring].Text = s.ResultsListView_SecondBlurring_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileSize].Text = s.ResultsListView_SecondFileSize_Column_Text;
            m_checkBoxes[(int)ResultsListView.ColumnsTypeHorizontal.SecondFileTime].Text = s.ResultsListView_SecondFileTime_Column_Text;
        }

        /// <summary>
        /// Measures each checkbox label so the initial dialog width is based
        /// on localized text rather than a fixed designer size.
        /// </summary>
        private System.Drawing.Size GetColumnContentSize()
        {
            int[] columnWidths = new int[m_columnsTableLayoutPanel.ColumnCount];
            int[] rowHeights = new int[m_columnsTableLayoutPanel.RowCount];

            foreach (Control control in m_columnsTableLayoutPanel.Controls)
            {
                int column = m_columnsTableLayoutPanel.GetColumn(control);
                int row = m_columnsTableLayoutPanel.GetRow(control);
                if (column < 0 || column >= columnWidths.Length ||
                    row < 0 || row >= rowHeights.Length)
                    continue;

                System.Drawing.Size preferred = control.GetPreferredSize(System.Drawing.Size.Empty);
                columnWidths[column] = Math.Max(columnWidths[column],
                    preferred.Width + control.Margin.Horizontal);
                rowHeights[row] = Math.Max(rowHeights[row],
                    preferred.Height + control.Margin.Vertical);
            }

            int width = m_columnsTableLayoutPanel.Padding.Horizontal;
            for (int i = 0; i < columnWidths.Length; i++)
                width += columnWidths[i] + 12;

            int height = m_columnsTableLayoutPanel.Padding.Vertical;
            for (int i = 0; i < rowHeights.Length; i++)
                height += rowHeights[i] + 6;

            return new System.Drawing.Size(width, height);
        }

        private void FitFormToWorkingArea()
        {
            System.Drawing.Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int nonClientWidth = Math.Max(0, Width - ClientSize.Width);
            int nonClientHeight = Math.Max(0, Height - ClientSize.Height);
            int maxClientWidth = Math.Max(1, workingArea.Width - nonClientWidth);
            int maxClientHeight = Math.Max(1, workingArea.Height - nonClientHeight);

            System.Drawing.Size contentSize = GetColumnContentSize();
            int buttonsWidth = m_okButton.PreferredSize.Width + m_cancelButton.PreferredSize.Width +
                m_okButton.Margin.Horizontal + m_cancelButton.Margin.Horizontal + 24;
            int desiredFooterWidth = Math.Max(buttonsWidth,
                m_autoFitColumnHeadersCheckBox.GetPreferredSize(System.Drawing.Size.Empty).Width);
            int footerHeight = m_autoFitColumnHeadersCheckBox.GetPreferredSize(System.Drawing.Size.Empty).Height +
                Math.Max(m_okButton.PreferredSize.Height + m_okButton.Margin.Vertical,
                    m_cancelButton.PreferredSize.Height + m_cancelButton.Margin.Vertical) + 36;

            int desiredWidth = Math.Max(ClientSize.Width,
                Math.Max(contentSize.Width + 24, desiredFooterWidth + 24));
            int desiredHeight = Math.Max(ClientSize.Height, contentSize.Height + footerHeight);

            ClientSize = new System.Drawing.Size(
                Math.Min(desiredWidth, maxClientWidth),
                Math.Min(desiredHeight, maxClientHeight));

            // If the user's display is smaller than the complete content,
            // the table keeps its scroll bars instead of clipping labels.
            m_columnsTableLayoutPanel.AutoScroll = true;
        }

        private void OnButtonClick(object sender, EventArgs e)
        {
            Button button = (Button)sender;
            if(button == m_okButton)
            {
                m_newResultOptions.CopyTo(ref m_options.resultsOptions);
                m_resultsListView.UpdateColumnsVisibility();
            }
            Close();
        }

        private void OnOptionChanged(object sender, EventArgs e)
        {
            if (m_inited)
            {
                SetOptions();
                UpdateItemsEnabling();
            }
        }

        private void GetOptions()
        {
            for (int i = 0; i < (int)ResultsListView.ColumnsTypeHorizontal.Size; i++)
            {
                m_checkBoxes[i].Checked = m_newResultOptions.columnOptionsHorizontal[i].visible;
            }
            m_autoFitColumnHeadersCheckBox.Checked = m_newResultOptions.AutoFitColumnHeaders;
        }

        private void SetOptions()
        {
            for (int i = 0; i < (int)ResultsListView.ColumnsTypeHorizontal.Size; i++)
            {
                m_newResultOptions.columnOptionsHorizontal[i].visible = m_checkBoxes[i].Checked;
            }
            m_newResultOptions.AutoFitColumnHeaders = m_autoFitColumnHeadersCheckBox.Checked;
        }

        private void UpdateItemsEnabling()
        {
            m_okButton.Enabled = !m_newResultOptions.Equals(m_options.resultsOptions);
        }
    }
}
