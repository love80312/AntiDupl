using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Builds and sizes progress dialogs from their measured content.
    /// </summary>
    internal static class ProgressDialogLayout
    {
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
        /// Sizes to measured content first, then clamps to the active monitor.
        /// This intentionally replaces the former fixed 860-pixel minimum width.
        /// </summary>
        public static void FitToWorkingArea(Form form, TableLayoutPanel layout, Control screenReference)
        {
            if (form == null)
                throw new ArgumentNullException(nameof(form));
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));
            if (form.IsDisposed || layout.IsDisposed)
                return;

            // Reset the previous fixed/oversized bounds before measuring. The
            // GrowToFit helper then expands only to the current content, which
            // also allows the search dialog to shrink from its old 860px width.
            form.ClientSize = new Size(1, 1);
            InitFactory.Layout.GrowToFit(form, layout);
            layout.PerformLayout();
            int requestedWidth = Math.Max(1, form.ClientSize.Width);
            int requestedHeight = Math.Max(1, form.ClientSize.Height);

            Control reference = screenReference != null && !screenReference.IsDisposed &&
                screenReference.IsHandleCreated ? screenReference : null;
            Rectangle workingArea;
            if (reference != null)
                workingArea = Screen.FromControl(reference).WorkingArea;
            else if (form.IsHandleCreated)
                workingArea = Screen.FromControl(form).WorkingArea;
            else
                workingArea = Screen.PrimaryScreen.WorkingArea;

            int nonClientWidth = Math.Max(0, form.Width - form.ClientSize.Width);
            int nonClientHeight = Math.Max(0, form.Height - form.ClientSize.Height);
            int maxClientWidth = Math.Max(1, workingArea.Width - nonClientWidth - SCREEN_MARGIN);
            int maxClientHeight = Math.Max(1, workingArea.Height - nonClientHeight - SCREEN_MARGIN);

            form.ClientSize = new Size(
                Math.Min(requestedWidth, maxClientWidth),
                Math.Min(requestedHeight, maxClientHeight));
            form.StartPosition = FormStartPosition.Manual;

            Rectangle referenceBounds = reference != null
                ? reference.RectangleToScreen(reference.ClientRectangle)
                : workingArea;
            int x = referenceBounds.Left + (referenceBounds.Width - form.Width) / 2;
            int y = referenceBounds.Top + (referenceBounds.Height - form.Height) / 2;
            x = Math.Max(workingArea.Left, Math.Min(workingArea.Right - form.Width, x));
            y = Math.Max(workingArea.Top, Math.Min(workingArea.Bottom - form.Height, y));
            form.Location = new Point(x, y);
            form.PerformLayout();
        }
    }
}
