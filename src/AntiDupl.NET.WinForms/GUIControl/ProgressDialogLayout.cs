using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Builds and sizes the operation progress dialog with the same responsive row rules as the search dialog.
    /// </summary>
    internal static class ProgressDialogLayout
    {
        private const int INITIAL_CLIENT_WIDTH = 860;
        private const int INITIAL_CLIENT_HEIGHT = 88;
        private const int SCREEN_MARGIN = 24;

        /// <summary>
        /// Creates a progress row followed by a centered, content-sized button row.
        /// </summary>
        public static TableLayoutPanel Create(ProgressPanel progressPanel, params Button[] buttons)
        {
            if (progressPanel == null)
                throw new ArgumentNullException(nameof(progressPanel));
            if (buttons == null)
                throw new ArgumentNullException(nameof(buttons));

            TableLayoutPanel root = InitFactory.Layout.Create(1, 2);
            root.Padding = new Padding(1, 5, 1, 0);
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            progressPanel.Dock = DockStyle.Fill;
            progressPanel.Margin = new Padding(0);
            root.Controls.Add(progressPanel, 0, 0);

            TableLayoutPanel buttonLayout = InitFactory.Layout.Create(buttons.Length + 2, 1);
            buttonLayout.Dock = DockStyle.Fill;
            buttonLayout.AutoSize = true;
            buttonLayout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonLayout.Margin = new Padding(0, 6, 0, 5);
            buttonLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            buttonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

            for (int i = 0; i < buttons.Length; ++i)
            {
                Button button = buttons[i];
                if (button == null)
                    throw new ArgumentException("Progress dialog buttons cannot contain null values.", nameof(buttons));

                button.AutoSize = true;
                button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                button.Anchor = AnchorStyles.None;
                button.Margin = new Padding(4, 0, 4, 0);
                buttonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                buttonLayout.Controls.Add(button, i + 1, 0);
            }

            buttonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            root.Controls.Add(buttonLayout, 0, 1);
            return root;
        }

        /// <summary>
        /// Grows the dialog to fit localized content, then clamps only to the
        /// actual monitor work area and centers it relative to the owner when given.
        /// </summary>
        public static void FitToWorkingArea(Form form, TableLayoutPanel layout, Control screenReference)
        {
            if (form == null)
                throw new ArgumentNullException(nameof(form));
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));
            if (form.IsDisposed || layout.IsDisposed)
                return;

            if (form.ClientSize.Width < INITIAL_CLIENT_WIDTH || form.ClientSize.Height < INITIAL_CLIENT_HEIGHT)
                form.ClientSize = new Size(
                    Math.Max(form.ClientSize.Width, INITIAL_CLIENT_WIDTH),
                    Math.Max(form.ClientSize.Height, INITIAL_CLIENT_HEIGHT));

            InitFactory.Layout.GrowToFit(form, layout);

            Rectangle workingArea;
            if (screenReference != null && !screenReference.IsDisposed && screenReference.IsHandleCreated)
                workingArea = Screen.FromControl(screenReference).WorkingArea;
            else if (form.IsHandleCreated)
                workingArea = Screen.FromControl(form).WorkingArea;
            else
                workingArea = Screen.PrimaryScreen.WorkingArea;

            int nonClientWidth = Math.Max(0, form.Width - form.ClientSize.Width);
            int nonClientHeight = Math.Max(0, form.Height - form.ClientSize.Height);
            int maxClientWidth = Math.Max(1, workingArea.Width - nonClientWidth - SCREEN_MARGIN);
            int maxClientHeight = Math.Max(1, workingArea.Height - nonClientHeight - SCREEN_MARGIN);

            form.ClientSize = new Size(
                Math.Min(form.ClientSize.Width, maxClientWidth),
                Math.Min(form.ClientSize.Height, maxClientHeight));
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(
                workingArea.Left + Math.Max(0, (workingArea.Width - form.Width) / 2),
                workingArea.Top + Math.Max(0, (workingArea.Height - form.Height) / 2));
            form.PerformLayout();
        }
    }
}
