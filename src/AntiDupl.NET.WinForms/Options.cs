/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar.
*
* Permission is hereby granted, free of charge, to any person obtaining a copy
* of this software and associated documentation files (the "Software"), to deal
* in the Software without restriction, including without limitation the rights
* to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
* copies of the Software, and to permit persons to whom the Software is
* furnished to do so, subject to the following conditions:
*
* The above copyright notice and this permission notice shall be included in
* all copies or substantial portions of the Software.
*
* THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
* IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
* FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
* AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
* LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
* OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
* SOFTWARE.
*/
using System;
using System.Collections.Generic;
using System.Text;
using System.Xml;
using System.Xml.Serialization;
using System.IO;
using System.Windows.Forms;

namespace AntiDupl.NET.WinForms
{
    public class Options
    {
        public delegate void VisibleChangeHandler(bool visible);

        public delegate void ChangeHandler();
        public event ChangeHandler OnChange;
        public void Change()
        {
            if (OnChange != null)
                OnChange();
        }

        private string m_language = StringsDefaultEnglish.Get().Name;
        public string Language
        {
            get
            {
                return m_language;
            }
            set
            {
                if (m_language != value)
                {
                    m_language = value;
                    Resources.Strings.SetCurrent(m_language);
                }
            }
        }

        public bool onePath = false;
        public bool checkingForUpdates = true;
        public bool useImageDataBase = true;
        public bool checkResultsAtLoading = true;
        public bool checkMistakesAtLoading = true;
        public bool loadProfileOnLoading = true;
        public bool saveProfileOnClosing = true;
        public string imageDiffExecutablePath = "";
        public string imageDiffExecutableArguments = "";
        public string imageDiff2ExecutablePath = "";
        public string imageDiff2ExecutableArguments = "";
        /// <summary>Light (Classic), Dark or as Windows is set (System); applied at start-up.</summary>
        public SystemColorMode colorMode = SystemColorMode.Classic;
        /// <summary>Uses the application's soft-green eye-care palette instead of the framework theme.</summary>
        public bool eyeCareMode = false;

        /// <summary>Last normal size of the core options dialog.</summary>
        public System.Drawing.Size coreOptionsFormSize = System.Drawing.Size.Empty;

        public MainFormOptions mainFormOptions = new MainFormOptions();
        public ResultsOptions resultsOptions = new ResultsOptions();
        public HotKeyOptions hotKeyOptions = new HotKeyOptions();

        public string coreOptionsFileName = GetDefaultCoreOptionsFileName();

        /// <summary>Set when Load fell back to the defaults.</summary>
        [XmlIgnore]
        public UnreadableSettingsFile LoadProblem;

        public string GetResultsFileName()
        {
            return Path.ChangeExtension(coreOptionsFileName, ".adr");
        }

        static public Options Load()
        {
            FileInfo fileInfo = new FileInfo(Options.GetOptionsFileName());
            if (fileInfo.Exists)
            {
                FileStream fileStream = null;
                try
                {
                    XmlSerializer xmlSerializer = new XmlSerializer(typeof(Options));
                    fileStream = new FileStream(Options.GetOptionsFileName(), FileMode.Open, FileAccess.Read);
                    Options options = (Options)xmlSerializer.Deserialize(fileStream);
                    if (options.resultsOptions == null)
                        options.resultsOptions = new ResultsOptions();
                    else
                        options.resultsOptions.Check();
                    if (options.hotKeyOptions == null)
                        options.hotKeyOptions = new HotKeyOptions();
                    else
                        options.hotKeyOptions.Check();
                    options.coreOptionsFileName = ResolveCoreOptionsFileName(options.coreOptionsFileName);
                    fileStream.Close();
                    return options;
                }
                catch (Exception exception)
                {
                    if (fileStream != null)
                        fileStream.Close();
                    Options options = new Options();
                    options.LoadProblem = new UnreadableSettingsFile(Options.GetOptionsFileName(), exception);
                    return options;
                }
            }
            else
                return new Options();
        }

        public Options()
        {
        }

        public Options(Options options)
        {
            resultsOptions = new ResultsOptions(options.resultsOptions);
            mainFormOptions = new MainFormOptions(options.mainFormOptions);
            hotKeyOptions = new HotKeyOptions(options.hotKeyOptions);
            coreOptionsFileName = (string)options.coreOptionsFileName.Clone();

            Language = options.Language;
            onePath = options.onePath;
            checkingForUpdates = options.checkingForUpdates;
            useImageDataBase = options.useImageDataBase;
            checkResultsAtLoading = options.checkResultsAtLoading;
            checkMistakesAtLoading = options.checkMistakesAtLoading;
            loadProfileOnLoading = options.loadProfileOnLoading;
            saveProfileOnClosing = options.saveProfileOnClosing;
            imageDiffExecutablePath = options.imageDiffExecutablePath;
            imageDiffExecutableArguments = options.imageDiffExecutableArguments;
            imageDiff2ExecutablePath = options.imageDiff2ExecutablePath;
            imageDiff2ExecutableArguments = options.imageDiff2ExecutableArguments;
            colorMode = options.colorMode;
            eyeCareMode = options.eyeCareMode;
            coreOptionsFormSize = options.coreOptionsFormSize;
        }

        /// <summary>
        /// Saves application settings to a temporary file and atomically replaces
        /// the previous settings file. If the write cannot be completed, the
        /// existing file is left untouched and the failure is reported to the user.
        /// </summary>
        public void Save()
        {
            string fileName = Options.GetOptionsFileName();
            string inMemoryProfile = coreOptionsFileName;
            try
            {
                // A profile inside the user folder is stored relative to it, so
                // moving the program folder does not leave options.xml pointing
                // at the old location. The in-memory value stays absolute.
                coreOptionsFileName = ToStoredCoreOptionsFileName(inMemoryProfile);
                XmlSettingsPersistence.Save(fileName, this);
            }
            catch (Exception exception)
            {
                MessageDialog.Show(
                    string.Format("無法儲存程式設定。\r\n\r\n檔案：{0}\r\n錯誤：{1}", fileName, exception.Message),
                    Resources.ProductName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                coreOptionsFileName = inMemoryProfile;
            }
        }

        public Options Clone()
        {
            return new Options(this);
        }

        public void CopyTo(ref Options options)
        {
            resultsOptions.CopyTo(ref options.resultsOptions);
            mainFormOptions.CopyTo(ref options.mainFormOptions);
            hotKeyOptions.CopyTo(ref options.hotKeyOptions);
            options.coreOptionsFileName = (string)coreOptionsFileName.Clone();

            options.Language = Language;
            options.onePath = onePath;
            options.checkingForUpdates = checkingForUpdates;
            options.useImageDataBase = useImageDataBase;
            options.checkResultsAtLoading = checkResultsAtLoading;
            options.checkMistakesAtLoading = checkMistakesAtLoading;
            options.loadProfileOnLoading = loadProfileOnLoading;
            options.saveProfileOnClosing = saveProfileOnClosing;
            options.imageDiffExecutablePath = imageDiffExecutablePath;
            options.imageDiffExecutableArguments = imageDiffExecutableArguments;
            options.imageDiff2ExecutablePath = imageDiff2ExecutablePath;
            options.imageDiff2ExecutableArguments = imageDiff2ExecutableArguments;
            options.colorMode = colorMode;
            options.eyeCareMode = eyeCareMode;
            options.coreOptionsFormSize = coreOptionsFormSize;
        }

        public static void PathCopy(string[] source, ref string[] destination)
        {
            if (source == null)
            {
                destination = new string[0];
                return;
            }

            destination = new string[source.GetLength(0)];
            for (int i = 0; i < source.GetLength(0); ++i)
                destination[i] = source[i] == null ? null : (string)source[i].Clone();
        }

        public static string[] PathClone(string[] path)
        {
            string[] clone = new string[0];
            PathCopy(path, ref clone);
            return clone;
        }

        public static bool Equals(string[] path1, string[] path2)
        {
            if (ReferenceEquals(path1, path2))
                return true;
            if (path1 == null || path2 == null || path1.Length != path2.Length)
                return false;
            for (int i = 0; i < path1.Length; ++i)
            {
                if (!string.Equals(path1[i], path2[i], StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        static public string GetOptionsFileName()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Resources.UserPath);
            builder.Append("\\options.xml");
            return builder.ToString();
        }

        static public string GetMistakeDataBaseFileName()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(Resources.UserPath);
            builder.Append("\\mistakes.adm");
            return builder.ToString();
        }

        static public string GetDefaultCoreOptionsFileName()
        {
            return string.Format("{0}\\default.xml", Resources.ProfilesPath);
        }

        private const string ProfilesFolderName = "profiles";
        private const string UserFolderName = "user";

        private static string UserPathPrefix()
        {
            return Path.GetFullPath(Resources.UserPath).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        }

        /// <summary>
        /// Converts a profile path inside the user folder to a path relative to
        /// it. Profiles elsewhere (chosen by the user) stay absolute.
        /// </summary>
        public static string ToStoredCoreOptionsFileName(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrEmpty(Resources.UserPath))
                return fileName;
            try
            {
                string prefix = UserPathPrefix();
                string full = Path.GetFullPath(fileName);
                if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return full.Substring(prefix.Length);
            }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            catch (PathTooLongException) { }
            return fileName;
        }

        /// <summary>
        /// Resolves the stored profile path against the current user folder.
        /// Relative paths are taken from it. An absolute path to a default-style
        /// ...\profiles folder of another (moved or copied) program location is
        /// redirected to this one, so default.xml and default.adr follow the
        /// program. Any other absolute path the user chose is kept.
        /// </summary>
        public static string ResolveCoreOptionsFileName(string stored)
        {
            string fallback = GetDefaultCoreOptionsFileName();
            if (string.IsNullOrWhiteSpace(stored))
                return fallback;
            try
            {
                if (!Path.IsPathRooted(stored))
                    return Path.GetFullPath(Path.Combine(Resources.UserPath, stored));

                string full = Path.GetFullPath(stored);
                if (full.StartsWith(UserPathPrefix(), StringComparison.OrdinalIgnoreCase))
                    return full;

                string directory = Path.GetDirectoryName(full);
                string name = Path.GetFileName(full);
                if (string.IsNullOrEmpty(directory) || string.IsNullOrEmpty(name))
                    return fallback;

                if (string.Equals(Path.GetFileName(directory), ProfilesFolderName, StringComparison.OrdinalIgnoreCase))
                {
                    string parent = Path.GetFileName(Path.GetDirectoryName(directory) ?? string.Empty);
                    if (string.Equals(parent, UserFolderName, StringComparison.OrdinalIgnoreCase) ||
                        !Directory.Exists(directory))
                        return Path.Combine(Resources.ProfilesPath, name);
                }
                return full;
            }
            catch (ArgumentException) { }
            catch (NotSupportedException) { }
            catch (PathTooLongException) { }
            return fallback;
        }

        public bool Equals(Options options)
        {
            if (options == null)
                return false;
            if (checkingForUpdates != options.checkingForUpdates)
                return false;
            if (onePath != options.onePath)
                return false;
            if (useImageDataBase != options.useImageDataBase)
                return false;
            if (checkResultsAtLoading != options.checkResultsAtLoading)
                return false;
            if (checkMistakesAtLoading != options.checkMistakesAtLoading)
                return false;
            if (loadProfileOnLoading != options.loadProfileOnLoading)
                return false;
            if (saveProfileOnClosing != options.saveProfileOnClosing)
                return false;
            if (imageDiffExecutablePath != options.imageDiffExecutablePath)
                return false;
            if (imageDiffExecutableArguments != options.imageDiffExecutableArguments)
                return false;
            if (imageDiff2ExecutablePath != options.imageDiff2ExecutablePath)
                return false;
            if (imageDiff2ExecutableArguments != options.imageDiff2ExecutableArguments)
                return false;
            if (m_language != options.m_language)
                return false;
            if (colorMode != options.colorMode)
                return false;
            if (eyeCareMode != options.eyeCareMode)
                return false;
            if (!resultsOptions.Equals(options.resultsOptions))
                return false;
            if (!mainFormOptions.Equals(options.mainFormOptions))
                return false;
            if (!hotKeyOptions.Equals(options.hotKeyOptions))
                return false;
            if (!string.Equals(coreOptionsFileName, options.coreOptionsFileName, StringComparison.Ordinal))
                return false;
            if (coreOptionsFormSize != options.coreOptionsFormSize)
                return false;
            return true;
        }

    }

    /// <summary>
    /// Writes XML settings beside the destination and atomically replaces the
    /// previous file only after serialization and disk flushing have succeeded.
    /// </summary>
    internal static class XmlSettingsPersistence
    {
        public static void Save<T>(string fileName, T value)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("設定檔路徑不可為空。", nameof(fileName));

            string fullPath = Path.GetFullPath(fileName);
            string directory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(directory))
                directory = Environment.CurrentDirectory;

            Directory.CreateDirectory(directory);

            string temporaryFileName = Path.Combine(
                directory,
                string.Format(".{0}.{1}.tmp", Path.GetFileName(fullPath), Guid.NewGuid().ToString("N")));

            try
            {
                XmlSerializer serializer = new XmlSerializer(typeof(T));
                using (FileStream stream = new FileStream(
                    temporaryFileName,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None))
                {
                    XmlWriterSettings settings = new XmlWriterSettings
                    {
                        Encoding = new UTF8Encoding(false),
                        Indent = true,
                        CloseOutput = false
                    };

                    using (XmlWriter writer = XmlWriter.Create(stream, settings))
                    {
                        serializer.Serialize(writer, value);
                        writer.Flush();
                    }

                    stream.Flush(true);
                }

                if (File.Exists(fullPath))
                    File.Replace(temporaryFileName, fullPath, null);
                else
                    File.Move(temporaryFileName, fullPath);
            }
            finally
            {
                if (File.Exists(temporaryFileName))
                {
                    try
                    {
                        File.Delete(temporaryFileName);
                    }
                    catch
                    {
                        // Cleanup must not hide the original serialization or replace error.
                    }
                }
            }
        }
    }
}
