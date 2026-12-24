using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Optional timing log, off by default. Creating an empty file named
    /// perf-trace.on in the user folder records elapsed times of the marked
    /// steps (for example while closing) into perf-trace.log in that folder.
    /// </summary>
    internal static class PerfTrace
    {
        private static readonly object s_lock = new object();
        private static Stopwatch s_watch;
        private static bool s_checked;
        private static bool s_enabled;

        private static bool Enabled
        {
            get
            {
                if (!s_checked)
                {
                    s_checked = true;
                    try
                    {
                        s_enabled = !string.IsNullOrEmpty(Resources.UserPath) &&
                            File.Exists(Path.Combine(Resources.UserPath, "perf-trace.on"));
                    }
                    catch (Exception)
                    {
                        s_enabled = false;
                    }
                }
                return s_enabled;
            }
        }

        /// <summary>
        /// Logs when each control (below root) is hidden, loses focus, loses its
        /// window handle or is disposed, to show which one is slow while the
        /// main window closes. Does nothing unless the trace is enabled.
        /// </summary>
        public static void HookControls(Control root)
        {
            if (root == null || !Enabled)
                return;

            string name = root.GetType().Name + (string.IsNullOrEmpty(root.Name) ? string.Empty : "(" + root.Name + ")");
            root.VisibleChanged += (sender, e) => Mark(name + " VisibleChanged visible=" + root.Visible);
            root.Leave += (sender, e) => Mark(name + " Leave");
            root.HandleDestroyed += (sender, e) => Mark(name + " HandleDestroyed");
            root.Disposed += (sender, e) => Mark(name + " Disposed");

            foreach (Control child in root.Controls)
                HookControls(child);
        }

        public static void Mark(string what)
        {
            lock (s_lock)
            {
                if (!Enabled)
                    return;
                if (s_watch == null)
                    s_watch = Stopwatch.StartNew();
                try
                {
                    File.AppendAllText(
                        Path.Combine(Resources.UserPath, "perf-trace.log"),
                        string.Format("{0:HH:mm:ss.fff} +{1,6} ms  {2}\r\n", DateTime.Now, s_watch.ElapsedMilliseconds, what));
                }
                catch (Exception)
                {
                }
            }
        }
    }
}
