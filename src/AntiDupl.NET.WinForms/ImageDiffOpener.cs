using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    static public class ImageDiffOpener
    {
        /// <summary>
        /// Opens two images in the configured external difference tool. A tool
        /// that is not set or cannot be found is reported in the interface language.
        /// </summary>
        static public void OpenFiles(string filePathFirstImage, string filePathSecondImage, string executablePath, string executableArguments)
        {
            Strings strings = Resources.Strings.Current ?? new Strings();

            string program = (executablePath ?? string.Empty).Trim().Trim('"').Trim();
            if (program.Length == 0)
            {
                MessageDialog.Show(strings.ImageDiffOpener_NotConfigured);
                return;
            }
            if (Path.IsPathRooted(program) && !File.Exists(program))
            {
                MessageDialog.Show(string.Format(strings.ImageDiffOpener_ProgramNotFound, program));
                return;
            }

            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = program;
                startInfo.Arguments = (executableArguments ?? string.Empty)
                    .Replace("%1", filePathFirstImage ?? string.Empty)
                    .Replace("%2", filePathSecondImage ?? string.Empty);
                startInfo.WindowStyle = ProcessWindowStyle.Maximized;
                using (Process.Start(startInfo))
                {
                    Thread.Sleep(TimeSpan.FromMilliseconds(100));
                }
            }
            catch (Exception exception)
            {
                MessageDialog.Show(exception.Message);
            }
        }
    }
}
