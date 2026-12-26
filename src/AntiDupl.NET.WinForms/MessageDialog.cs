using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// A message box with a larger font than the system one, in the program's
    /// colours (eye-care, dark). Only the OK and OK/Cancel button sets are
    /// supported here; any other set uses the standard Windows message box.
    /// </summary>
    internal static class MessageDialog
    {
        private const float MIN_FONT_SIZE = 12F;
        private const float FONT_FACTOR = 1.1F;

        public static Font CreateFont()
        {
            Font baseFont = Control.DefaultFont;
            return new Font(baseFont.FontFamily, Math.Max(MIN_FONT_SIZE, baseFont.SizeInPoints * FONT_FACTOR),
                FontStyle.Regular, GraphicsUnit.Point);
        }

        public static DialogResult Show(string text)
        {
            return Show(null, text, Resources.ProductName, MessageBoxButtons.OK, MessageBoxIcon.None);
        }

        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return Show(null, text, caption, buttons, icon);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption,
            MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            if (buttons != MessageBoxButtons.OK && buttons != MessageBoxButtons.OKCancel)
                return MessageBox.Show(owner, text, caption, buttons, icon);

            Strings strings = Resources.Strings.Current ?? new Strings();
            using (Form dialog = new Form())
            using (Font font = CreateFont())
            {
                float scale = dialog.DeviceDpi / 96F;
                dialog.Font = font;
                dialog.Text = caption ?? Resources.ProductName;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = owner != null ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                dialog.ShowInTaskbar = owner == null;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;
                dialog.AutoSize = true;
                dialog.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                dialog.Padding = new Padding((int)(16 * scale));

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.AutoSize = true;
                layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                layout.Dock = DockStyle.Fill;
                layout.ColumnCount = 2;
                layout.RowCount = 2;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                dialog.Controls.Add(layout);

                Icon systemIcon = SystemIconFor(icon);
                int column = 0;
                if (systemIcon != null)
                {
                    PictureBox picture = new PictureBox();
                    int side = (int)(44 * scale);
                    picture.Size = new Size(side, side);
                    picture.SizeMode = PictureBoxSizeMode.Zoom;
                    picture.Image = systemIcon.ToBitmap();
                    picture.Margin = new Padding(0, (int)(4 * scale), (int)(16 * scale), (int)(16 * scale));
                    layout.Controls.Add(picture, 0, 0);
                    column = 1;
                }

                Label label = new Label();
                label.AutoSize = true;
                label.Text = AllowWrapAtSeparators(text);
                label.MaximumSize = new Size((int)(520 * scale), 0);
                label.Margin = new Padding(4, (int)(4 * scale), 4, (int)(16 * scale));
                layout.Controls.Add(label, column, 0);
                if (column == 0)
                    layout.SetColumnSpan(label, 2);

                FlowLayoutPanel buttonPanel = new FlowLayoutPanel();
                buttonPanel.AutoSize = true;
                buttonPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                buttonPanel.Dock = DockStyle.Fill;
                buttonPanel.FlowDirection = FlowDirection.RightToLeft;
                buttonPanel.WrapContents = false;
                layout.Controls.Add(buttonPanel, 0, 1);
                layout.SetColumnSpan(buttonPanel, 2);

                Button cancelButton = null;
                if (buttons == MessageBoxButtons.OKCancel)
                {
                    cancelButton = CreateButton(strings.CancelButton_Text, DialogResult.Cancel, scale);
                    buttonPanel.Controls.Add(cancelButton);
                }
                Button okButton = CreateButton(strings.OkButton_Text, DialogResult.OK, scale);
                buttonPanel.Controls.Add(okButton);

                dialog.AcceptButton = okButton;
                dialog.CancelButton = cancelButton ?? okButton;
                ThemeColors.Apply(dialog);
                return owner != null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
            }
        }

        // A path has no spaces, so it would not wrap and the window would grow
        // as wide as the longest line. Allow a line break after each separator.
        private static string AllowWrapAtSeparators(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;
            return text.Replace("\\", "\\\u200B").Replace("/", "/\u200B");
        }

        private static Button CreateButton(string text, DialogResult result, float scale)
        {
            Button button = new Button();
            button.Text = text;
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.MinimumSize = new Size((int)(110 * scale), 0);
            button.DialogResult = result;
            button.Padding = new Padding((int)(6 * scale), (int)(3 * scale), (int)(6 * scale), (int)(3 * scale));
            return button;
        }

        private static Icon SystemIconFor(MessageBoxIcon icon)
        {
            switch (icon)
            {
                case MessageBoxIcon.Error: return SystemIcons.Error;
                case MessageBoxIcon.Warning: return SystemIcons.Warning;
                case MessageBoxIcon.Information: return SystemIcons.Information;
                case MessageBoxIcon.Question: return SystemIcons.Question;
                default: return null;
            }
        }
    }
}
