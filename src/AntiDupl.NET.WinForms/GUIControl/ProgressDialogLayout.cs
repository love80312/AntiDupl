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
        /// Both rows are AutoSize so the dialog does not reserve unused height.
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
            // InitFactory.Layout.Create defaults to Dock=Fill. A content-sized
            // dialog must not measure a root whose size is being dictated by its
            // parent form; detach it before asking TableLayoutPanel for PreferredSize.
            root.Dock = DockStyle.None;
            root.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            root.Location = Point.Empty;
            root.Padding = new Padding(1, 5, 1, 0);
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            progressPanel.Dock = DockStyle.Fill;
            progressPanel.Margin = new Padding(0);
            root.Controls.Add(progressPanel, 0, 0);

            TableLayoutPanel buttonLayout = InitFactory.Layout.Create(buttons.Length + 2, 1);
            buttonLayout.Dock = DockStyle.None;
            buttonLayout.Anchor = AnchorStyles.None;
            buttonLayout.AutoSize = true;
            buttonLayout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonLayout.Margin = new Padding(0, 6, 0, 5);
            buttonLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            buttonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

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

            buttonLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            root.Controls.Add(buttonLayout, 0, 1);
            return root;
        }

        /// <summary>
        /// Measures the child layout, then clamps it to the monitor work area.
        /// The layout is kept independent from the form client size so a previous
        /// window size cannot feed back into the next preferred-size measurement.
        /// </summary>
        public static void FitToWorkingArea(Form form, TableLayoutPanel layout, Control screenReference)
        {
            if (form == null)
                throw new ArgumentNullException(nameof(form));
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));
            if (form.IsDisposed || layout.IsDisposed)
                return;

            layout.Dock = DockStyle.None;
            layout.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            layout.Location = Point.Empty;
            layout.AutoSize = true;
            layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;

            // Normalize nested content-sized tables as well. SearchExecuterForm
            // builds its own button table (unlike ProgressForm.Create), and the
            // factory initially docks it to Fill. Leaving that Dock setting in an
            // AutoSize row can feed the form's old client height back into the
            // preferred-size calculation.
            foreach (Control child in layout.Controls)
            {
                TableLayoutPanel childLayout = child as TableLayoutPanel;
                if (childLayout != null && childLayout.AutoSize)
                {
                    childLayout.Dock = DockStyle.None;
                    childLayout.Anchor = AnchorStyles.None;
                }
            }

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
            layout.Location = Point.Empty;
            layout.PerformLayout();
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
