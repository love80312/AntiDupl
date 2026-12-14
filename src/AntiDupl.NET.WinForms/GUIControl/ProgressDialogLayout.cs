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
        /// Creates a compact progress row followed by a centered button row.
        /// Both rows are AutoSize: the dialog must not allocate unused height to
        /// a Percent row after content measurement.
        /// </summary>
        public static TableLayoutPanel Create(ProgressPanel progressPanel, params Button[] buttons)
        {
            if (progressPanel == null)
                throw new ArgumentNullException(nameof(progressPanel));
            if (buttons == null)
                throw new ArgumentNullException(nameof(buttons));

            TableLayoutPanel root = InitFactory.Layout.Create(1, 2);
            root.AutoSize = true;
            root.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            root.Padding = new Padding(1, 5, 1, 0);
            // Keep both rows content-sized. Do not restore the former
            // RowStyle(SizeType.Percent, 100F) progress row: it created blank
            // vertical space after the dialog was measured.
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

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
        /// Measures the current child layout, then clamps it to the monitor work
        /// area. The one-pixel start and GrowToFit pass are used only before the
        /// form creates its handle; later updates never reset the visible dialog.
        /// </summary>
        public static void FitToWorkingArea(Form form, TableLayoutPanel layout, Control screenReference)
        {
            if (form == null)
                throw new ArgumentNullException(nameof(form));
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));
            if (form.IsDisposed || layout.IsDisposed)
                return;

            if (!form.IsHandleCreated)
            {
                form.ClientSize = new Size(1, 1);
                InitFactory.Layout.GrowToFit(form, layout);
            }

            layout.PerformLayout();
            Size preferredSize = layout.GetPreferredSize(Size.Empty);
            int requestedWidth = Math.Max(layout.MinimumSize.Width, preferredSize.Width);
            int requestedHeight = Math.Max(layout.MinimumSize.Height, preferredSize.Height);
            requestedWidth = Math.Max(1, requestedWidth);
            requestedHeight = Math.Max(1, requestedHeight);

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
