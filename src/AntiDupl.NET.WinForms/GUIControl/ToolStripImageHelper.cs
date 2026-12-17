using System;
using System.Drawing;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Replaces ToolStrip images that were freshly created for one item.
    /// ToolStripItem does not own/dispose externally assigned Image instances.
    /// Do not use this helper for images intentionally shared by several items.
    /// </summary>
    internal static class ToolStripImageHelper
    {
        internal static void SetOwnedImage(ToolStripItem item, Image image)
        {
            if (item == null)
            {
                image?.Dispose();
                return;
            }

            Image previous = item.Image;
            if (ReferenceEquals(previous, image))
                return;

            try
            {
                item.Image = image;
            }
            catch
            {
                image?.Dispose();
                throw;
            }

            previous?.Dispose();
        }


        /// <summary>
        /// Removes and disposes separators created dynamically for a rebuilt
        /// ToolStrip menu or layout. Removing an item alone does not dispose it.
        /// </summary>
        internal static void ClearOwnedSeparators(ToolStripItemCollection items)
        {
            if (items == null)
                return;

            for (int index = items.Count - 1; index >= 0; --index)
            {
                ToolStripItem item = items[index];
                if (item is ToolStripSeparator)
                {
                    items.RemoveAt(index);
                    item.Dispose();
                }
            }
        }

        internal static void ClearOwnedImage(ToolStripItem item)
        {
            if (item == null)
                return;

            Image previous = item.Image;
            item.Image = null;
            previous?.Dispose();
        }
    }
}
