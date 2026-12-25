using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    internal static class ToolTipHelper
    {
        /// <summary>
        /// Shows the same tip on a control and on everything inside it, so the
        /// tip appears over a label, its number box or a check box alike.
        /// </summary>
        public static void SetAll(ToolTip toolTip, Control control, string text)
        {
            if (toolTip == null || control == null)
                return;

            toolTip.SetToolTip(control, text);
            foreach (Control child in control.Controls)
                SetAll(toolTip, child, text);
        }
    }
}
