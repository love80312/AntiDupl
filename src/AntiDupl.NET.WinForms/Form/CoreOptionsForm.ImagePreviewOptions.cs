using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    public partial class CoreOptionsForm
    {
        private TabPage m_imagePreviewSettingsTabPage;
        private CheckBox m_hoverZoomEnabledCheckBox;
        private Label m_hoverZoomPercentLabel;
        private ComboBox m_hoverZoomPercentComboBox;
        private Label m_hoverZoomWidthLabel;
        private NumericUpDown m_hoverZoomWidthNumericUpDown;
        private Label m_hoverZoomHeightLabel;
        private NumericUpDown m_hoverZoomHeightNumericUpDown;
        private Label m_hoverZoomDelayLabel;
        private ComboBox m_hoverZoomDelayComboBox;

        // Values are percentages of the image's actual on-screen display scale.
        private static readonly int[] HOVER_ZOOM_PERCENT_VALUES = new int[] { 100, 150, 200, 300, 400, 600, 800 };
        private static readonly int[] HOVER_ZOOM_DELAY_VALUES = new int[] { 0, 100, 200, 350, 500 };

        private void InitilizeImagePreviewOptionsTabPage()
        {
            m_imagePreviewSettingsTabPage = new TabPage();
            m_mainTabControl.Controls.Add(m_imagePreviewSettingsTabPage);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.AutoScroll = true;
            layout.Padding = new Padding(12);
            layout.ColumnCount = 2;
            layout.RowCount = 5;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            for (int i = 0; i < 5; ++i)
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            m_imagePreviewSettingsTabPage.Controls.Add(layout);

            m_hoverZoomEnabledCheckBox = new CheckBox();
            m_hoverZoomEnabledCheckBox.AutoSize = true;
            m_hoverZoomEnabledCheckBox.Checked = m_options.resultsOptions.HoverZoomEnabled;
            m_hoverZoomEnabledCheckBox.CheckedChanged += OnImagePreviewOptionChanged;
            layout.Controls.Add(m_hoverZoomEnabledCheckBox, 0, 0);
            layout.SetColumnSpan(m_hoverZoomEnabledCheckBox, 2);

            m_hoverZoomPercentLabel = CreateImagePreviewOptionLabel();
            layout.Controls.Add(m_hoverZoomPercentLabel, 0, 1);
            m_hoverZoomPercentComboBox = new ComboBox();
            m_hoverZoomPercentComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            m_hoverZoomPercentComboBox.Width = 150;
            m_hoverZoomPercentComboBox.Margin = new Padding(3);
            m_hoverZoomPercentComboBox.Anchor = AnchorStyles.Left;
            foreach (int value in HOVER_ZOOM_PERCENT_VALUES)
                m_hoverZoomPercentComboBox.Items.Add(value.ToString() + "%");
            m_hoverZoomPercentComboBox.SelectedIndex = FindImagePreviewOptionIndex(
                HOVER_ZOOM_PERCENT_VALUES, m_options.resultsOptions.HoverZoomPercent, 2);
            m_hoverZoomPercentComboBox.SelectedIndexChanged += OnImagePreviewOptionChanged;
            layout.Controls.Add(m_hoverZoomPercentComboBox, 1, 1);

            m_hoverZoomWidthLabel = CreateImagePreviewOptionLabel();
            layout.Controls.Add(m_hoverZoomWidthLabel, 0, 2);
            m_hoverZoomWidthNumericUpDown = new NumericUpDown();
            m_hoverZoomWidthNumericUpDown.Minimum = 240;
            m_hoverZoomWidthNumericUpDown.Maximum = 1200;
            m_hoverZoomWidthNumericUpDown.Increment = 40;
            m_hoverZoomWidthNumericUpDown.Width = 150;
            m_hoverZoomWidthNumericUpDown.Margin = new Padding(3);
            m_hoverZoomWidthNumericUpDown.Anchor = AnchorStyles.Left;
            m_hoverZoomWidthNumericUpDown.Value = m_options.resultsOptions.HoverZoomWidth;
            m_hoverZoomWidthNumericUpDown.ValueChanged += OnImagePreviewOptionChanged;
            layout.Controls.Add(m_hoverZoomWidthNumericUpDown, 1, 2);

            m_hoverZoomHeightLabel = CreateImagePreviewOptionLabel();
            layout.Controls.Add(m_hoverZoomHeightLabel, 0, 3);
            m_hoverZoomHeightNumericUpDown = new NumericUpDown();
            m_hoverZoomHeightNumericUpDown.Minimum = 180;
            m_hoverZoomHeightNumericUpDown.Maximum = 900;
            m_hoverZoomHeightNumericUpDown.Increment = 30;
            m_hoverZoomHeightNumericUpDown.Width = 150;
            m_hoverZoomHeightNumericUpDown.Margin = new Padding(3);
            m_hoverZoomHeightNumericUpDown.Anchor = AnchorStyles.Left;
            m_hoverZoomHeightNumericUpDown.Value = m_options.resultsOptions.HoverZoomHeight;
            m_hoverZoomHeightNumericUpDown.ValueChanged += OnImagePreviewOptionChanged;
            layout.Controls.Add(m_hoverZoomHeightNumericUpDown, 1, 3);

            m_hoverZoomDelayLabel = CreateImagePreviewOptionLabel();
            layout.Controls.Add(m_hoverZoomDelayLabel, 0, 4);
            m_hoverZoomDelayComboBox = new ComboBox();
            m_hoverZoomDelayComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            m_hoverZoomDelayComboBox.Width = 150;
            m_hoverZoomDelayComboBox.Margin = new Padding(3);
            m_hoverZoomDelayComboBox.Anchor = AnchorStyles.Left;
            string[] delayLabels = new string[] { "0 ms", "100 ms", "200 ms", "350 ms", "500 ms" };
            foreach (string label in delayLabels)
                m_hoverZoomDelayComboBox.Items.Add(label);
            m_hoverZoomDelayComboBox.SelectedIndex = FindImagePreviewOptionIndex(
                HOVER_ZOOM_DELAY_VALUES, m_options.resultsOptions.HoverZoomDelay, 3);
            m_hoverZoomDelayComboBox.SelectedIndexChanged += OnImagePreviewOptionChanged;
            layout.Controls.Add(m_hoverZoomDelayComboBox, 1, 4);

            UpdateHoverZoomSettingsEnabled();
            Load += new EventHandler(OnOptionsFormLoad);
        }

        private static Label CreateImagePreviewOptionLabel()
        {
            Label label = new Label();
            label.AutoSize = true;
            label.Margin = new Padding(3);
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }

        private static int FindImagePreviewOptionIndex(int[] values, int value, int fallbackIndex)
        {
            int index = Array.IndexOf(values, value);
            return index >= 0 ? index : fallbackIndex;
        }

        private void UpdateImagePreviewOptionStrings(Strings strings)
        {
            m_imagePreviewSettingsTabPage.Text = strings.CoreOptionsForm_ImagePreviewTabPage_Text;
            m_hoverZoomEnabledCheckBox.Text = strings.CoreOptionsForm_HoverZoomEnabledCheckBox_Text;
            m_hoverZoomPercentLabel.Text = strings.CoreOptionsForm_HoverZoomPercent_Text;
            m_hoverZoomWidthLabel.Text = strings.CoreOptionsForm_HoverZoomWidth_Text;
            m_hoverZoomHeightLabel.Text = strings.CoreOptionsForm_HoverZoomHeight_Text;
            m_hoverZoomDelayLabel.Text = strings.CoreOptionsForm_HoverZoomDelay_Text;

            // If the language changes while this dialog is open, measure the
            // newly translated labels again instead of leaving old dimensions.
            if (IsHandleCreated && Visible)
                AutoFitOptionsDialog();
        }

        private void OnImagePreviewOptionChanged(object sender, EventArgs e)
        {
            if (sender == m_hoverZoomEnabledCheckBox)
                UpdateHoverZoomSettingsEnabled();

            if (m_inited && m_okButton != null)
                UpdateOkButtonEnabling();

            if (m_setDefaultButton != null)
                m_setDefaultButton.Enabled = !m_defaultCoreOptions.Equals(m_newCoreOptions) ||
                    !AreImagePreviewOptionsDefault();
        }

        private void UpdateHoverZoomSettingsEnabled()
        {
            bool enabled = m_hoverZoomEnabledCheckBox.Checked;
            m_hoverZoomPercentLabel.Enabled = enabled;
            m_hoverZoomPercentComboBox.Enabled = enabled;
            m_hoverZoomWidthLabel.Enabled = enabled;
            m_hoverZoomWidthNumericUpDown.Enabled = enabled;
            m_hoverZoomHeightLabel.Enabled = enabled;
            m_hoverZoomHeightNumericUpDown.Enabled = enabled;
            m_hoverZoomDelayLabel.Enabled = enabled;
            m_hoverZoomDelayComboBox.Enabled = enabled;
        }

        // These settings are only stored in ResultsOptions when OK is pressed,
        // so until then the controls are compared with the stored values.
        private bool ImagePreviewOptionsChanged()
        {
            if (m_hoverZoomEnabledCheckBox == null || m_hoverZoomPercentComboBox == null ||
                m_hoverZoomWidthNumericUpDown == null || m_hoverZoomHeightNumericUpDown == null ||
                m_hoverZoomDelayComboBox == null)
                return false;

            ResultsOptions options = m_options.resultsOptions;
            int zoomIndex = m_hoverZoomPercentComboBox.SelectedIndex;
            if (zoomIndex < 0 || zoomIndex >= HOVER_ZOOM_PERCENT_VALUES.Length)
                zoomIndex = 1;
            int delayIndex = m_hoverZoomDelayComboBox.SelectedIndex;
            if (delayIndex < 0 || delayIndex >= HOVER_ZOOM_DELAY_VALUES.Length)
                delayIndex = 3;

            return m_hoverZoomEnabledCheckBox.Checked != options.HoverZoomEnabled ||
                HOVER_ZOOM_PERCENT_VALUES[zoomIndex] != options.HoverZoomPercent ||
                Decimal.ToInt32(m_hoverZoomWidthNumericUpDown.Value) != options.HoverZoomWidth ||
                Decimal.ToInt32(m_hoverZoomHeightNumericUpDown.Value) != options.HoverZoomHeight ||
                HOVER_ZOOM_DELAY_VALUES[delayIndex] != options.HoverZoomDelay;
        }

        private bool AreImagePreviewOptionsDefault()
        {
            return m_hoverZoomEnabledCheckBox.Checked &&
                m_hoverZoomPercentComboBox.SelectedIndex == 2 &&
                m_hoverZoomWidthNumericUpDown.Value == 480 &&
                m_hoverZoomHeightNumericUpDown.Value == 360 &&
                m_hoverZoomDelayComboBox.SelectedIndex == 3;
        }

        private void ApplyImagePreviewOptions()
        {
            ResultsOptions options = m_options.resultsOptions;
            options.HoverZoomEnabled = m_hoverZoomEnabledCheckBox.Checked;

            int zoomIndex = m_hoverZoomPercentComboBox.SelectedIndex;
            if (zoomIndex < 0 || zoomIndex >= HOVER_ZOOM_PERCENT_VALUES.Length)
                zoomIndex = 1;
            options.HoverZoomPercent = HOVER_ZOOM_PERCENT_VALUES[zoomIndex];

            options.HoverZoomWidth = Decimal.ToInt32(m_hoverZoomWidthNumericUpDown.Value);
            options.HoverZoomHeight = Decimal.ToInt32(m_hoverZoomHeightNumericUpDown.Value);

            int delayIndex = m_hoverZoomDelayComboBox.SelectedIndex;
            if (delayIndex < 0 || delayIndex >= HOVER_ZOOM_DELAY_VALUES.Length)
                delayIndex = 3;
            options.HoverZoomDelay = HOVER_ZOOM_DELAY_VALUES[delayIndex];
        }

        private void ResetImagePreviewOptions()
        {
            m_hoverZoomEnabledCheckBox.Checked = true;
            m_hoverZoomPercentComboBox.SelectedIndex = 2;
            m_hoverZoomWidthNumericUpDown.Value = 480;
            m_hoverZoomHeightNumericUpDown.Value = 360;
            m_hoverZoomDelayComboBox.SelectedIndex = 3;
            UpdateHoverZoomSettingsEnabled();
        }


        // Keep the Options dialog usable across translations and Windows font
        // scaling. This runs once when the dialog opens, not during searching.
        private void OnOptionsFormLoad(object sender, EventArgs e)
        {
            AutoFitOptionsDialog();
        }

        private void AutoFitOptionsDialog()
        {
            if (m_mainTabControl == null || m_searchFileTypeGroupBox == null)
                return;

            AutoFitSearchFileTypeGroup();
            FitDropDownWidths(this);
            PrepareOptionPageLayouts(m_mainTabControl);
            foreach (TabPage page in m_mainTabControl.TabPages)
                page.AutoScroll = true;
            m_okButton.AutoSize = true;
            m_cancelButton.AutoSize = true;
            m_setDefaultButton.AutoSize = true;
            PerformLayout();

            int requiredWidth = FORM_WIDTH;
            int requiredPageHeight = 0;
            foreach (TabPage page in m_mainTabControl.TabPages)
            {
                page.PerformLayout();
                int pageWidth = 0;
                int pageHeight = 0;
                foreach (Control control in page.Controls)
                {
                    control.PerformLayout();
                    Size preferred = control.GetPreferredSize(Size.Empty);
                    pageWidth = Math.Max(pageWidth, preferred.Width);
                    pageHeight += preferred.Height;
                }
                requiredWidth = Math.Max(requiredWidth, pageWidth + 28);
                requiredPageHeight = Math.Max(requiredPageHeight, pageHeight + 22);
            }

            int requiredHeight = Math.Max(FORM_HEIGHT,
                (int)Math.Ceiling((requiredPageHeight + 18) / 0.89) + 52);
            int targetWidth = requiredWidth;
            int targetHeight = requiredHeight;
            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int maximumWidth = Math.Max(320, workingArea.Width - 32);
            int maximumHeight = Math.Max(300, workingArea.Height - 32);
            targetWidth = Math.Min(targetWidth, maximumWidth);
            targetHeight = Math.Min(targetHeight, maximumHeight);

            ClientSize = new Size(targetWidth, targetHeight);
            PerformLayout();

            int left = workingArea.Left + (workingArea.Width - Width) / 2;
            int top = workingArea.Top + (workingArea.Height - Height) / 2;
            Location = new Point(Math.Max(workingArea.Left, left), Math.Max(workingArea.Top, top));
        }

        private void AutoFitSearchFileTypeGroup()
        {
            m_searchFileTypeGroupBox.AutoSize = true;
            m_searchFileTypeGroupBox.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            m_searchFileTypeGroupBox.Dock = DockStyle.Top;
            m_searchFileTypeGroupBox.Padding = new Padding(10, 16, 10, 10);

            TableLayoutPanel fileTypes = null;
            foreach (Control child in m_searchFileTypeGroupBox.Controls)
            {
                fileTypes = child as TableLayoutPanel;
                if (fileTypes != null)
                    break;
            }

            if (fileTypes != null)
            {
                fileTypes.SuspendLayout();
                fileTypes.AutoSize = true;
                fileTypes.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                fileTypes.Dock = DockStyle.Top;
                fileTypes.AutoScroll = false;
                for (int column = 0; column < fileTypes.ColumnCount; ++column)
                {
                    while (fileTypes.ColumnStyles.Count <= column)
                        fileTypes.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                    fileTypes.ColumnStyles[column].SizeType = SizeType.AutoSize;
                }
                for (int row = 0; row < fileTypes.RowCount; ++row)
                {
                    while (fileTypes.RowStyles.Count <= row)
                        fileTypes.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    fileTypes.RowStyles[row].SizeType = SizeType.AutoSize;
                }
                foreach (Control child in fileTypes.Controls)
                {
                    CheckBox checkBox = child as CheckBox;
                    if (checkBox != null)
                        checkBox.AutoSize = true;
                }
                fileTypes.ResumeLayout(true);
            }

            foreach (Control control in m_searchTabPage.Controls)
            {
                TableLayoutPanel table = control as TableLayoutPanel;
                if (table == null)
                    continue;
                table.AutoSize = true;
                table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                table.Dock = DockStyle.Top;
                table.AutoScroll = false;
                for (int row = 0; row < table.RowCount; ++row)
                {
                    while (table.RowStyles.Count <= row)
                        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    table.RowStyles[row].SizeType = SizeType.AutoSize;
                }
                foreach (Control child in table.Controls)
                {
                    CheckBox checkBox = child as CheckBox;
                    if (checkBox != null)
                        checkBox.AutoSize = true;
                }
                table.PerformLayout();
            }
        }

        private static void PrepareOptionPageLayouts(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                TableLayoutPanel table = child as TableLayoutPanel;
                if (table != null)
                {
                    table.AutoSize = true;
                    table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    if (table.Parent is TabPage)
                    {
                        table.Dock = DockStyle.Top;
                        table.AutoScroll = false;
                    }

                    for (int column = 0; column < table.ColumnCount; ++column)
                    {
                        while (table.ColumnStyles.Count <= column)
                            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                        if (table.ColumnStyles[column].SizeType == SizeType.Percent)
                            table.ColumnStyles[column].SizeType = SizeType.AutoSize;
                    }
                    for (int row = 0; row < table.RowCount; ++row)
                    {
                        while (table.RowStyles.Count <= row)
                            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                        if (table.RowStyles[row].SizeType == SizeType.Percent)
                            table.RowStyles[row].SizeType = SizeType.AutoSize;
                    }
                }

                CheckBox checkBox = child as CheckBox;
                if (checkBox != null)
                    checkBox.AutoSize = true;
                Label label = child as Label;
                if (label != null)
                    label.AutoSize = true;

                if (child.HasChildren)
                    PrepareOptionPageLayouts(child);
            }
        }

        private static void FitDropDownWidths(Control parent)
        {
            foreach (Control child in parent.Controls)
            {
                ComboBox comboBox = child as ComboBox;
                if (comboBox != null && comboBox.Items.Count > 0)
                {
                    int widest = 0;
                    foreach (object item in comboBox.Items)
                        widest = Math.Max(widest, TextRenderer.MeasureText(item.ToString(), comboBox.Font).Width);

                    int neededWidth = widest + SystemInformation.VerticalScrollBarWidth + 8;
                    comboBox.DropDownWidth = Math.Max(comboBox.Width, neededWidth);
                    if (comboBox.Parent is LabeledComboBox)
                        comboBox.Width = Math.Max(comboBox.Width, neededWidth);
                }

                if (child.HasChildren)
                    FitDropDownWidths(child);
            }
        }
    }
}