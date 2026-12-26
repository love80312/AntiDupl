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
using System.IO;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Enums;

namespace AntiDupl.NET.WinForms
{
    public class CoreOptions
    {
        public CoreSearchOptions searchOptions;
        public CoreCompareOptions compareOptions;
        public CoreDefectOptions defectOptions;
        public CoreAdvancedOptions advancedOptions;

        public CorePathWithSubFolder[] searchPath;
        public CorePathWithSubFolder[] ignorePath;
        public CorePathWithSubFolder[] validPath;
        public CorePathWithSubFolder[] deletePath;
        public string ignoreFilenameFilter; // Regular expression pattern to filter files in ignore paths

        /// <summary>
        /// While the command line's -search replaces the search folders for
        /// one run: the profile's own folders, which Save writes instead, so
        /// the profile keeps them. Null otherwise. Neither copied nor saved.
        /// </summary>
        [XmlIgnore]
        public CorePathWithSubFolder[] profileSearchPath;

        /// <summary>The same for the ignore list, which -ignore adds to.</summary>
        [XmlIgnore]
        public CorePathWithSubFolder[] profileIgnorePath;

        /// <summary>Whether the command line changes the profile's folders for this run.</summary>
        public bool IsOneOffRun { get { return profileSearchPath != null || profileIgnorePath != null; } }

        /// <summary>
        /// Makes the folders in use the profile's own, e.g. after a profile
        /// is opened or the one-off folders are saved as a profile.
        /// </summary>
        public void EndOneOffRun()
        {
            profileSearchPath = null;
            profileIgnorePath = null;
        }

        /// <summary>Set when Load fell back to the defaults.</summary>
        [XmlIgnore]
        public UnreadableSettingsFile LoadProblem;

        public CoreOptions()
        {
            searchOptions = new CoreSearchOptions();
            compareOptions = new CoreCompareOptions();
            defectOptions = new CoreDefectOptions();
            advancedOptions = new CoreAdvancedOptions();

            searchPath = new CorePathWithSubFolder[1];
            ignorePath = new CorePathWithSubFolder[0];
            validPath = new CorePathWithSubFolder[0];
            deletePath = new CorePathWithSubFolder[0];
            ignoreFilenameFilter = "";
        }

        public CoreOptions(CoreLib core, bool onePath)
            : this()
        {
            SetDefault(core, onePath);
        }

        public CoreOptions(CoreLib core)
            : this(core, false)
        {
        }

        public CoreOptions(CoreOptions options)
        {
            searchOptions = options.searchOptions.Clone();
            compareOptions = options.compareOptions.Clone();
            NormalizeUnsupportedAlgorithm();
            defectOptions = options.defectOptions.Clone();
            advancedOptions = options.advancedOptions.Clone();

            searchPath = PathClone(options.searchPath);
            ignorePath = PathClone(options.ignorePath);
            validPath = PathClone(options.validPath);
            deletePath = PathClone(options.deletePath);
            ignoreFilenameFilter = options.ignoreFilenameFilter ?? "";
        }

        public void SetDefault(CoreLib core, bool onePath)
        {
            ArgumentNullException.ThrowIfNull(core);
            CoreOptions old = new CoreOptions();
            old.Get(core, onePath);
            try
            {
                if (!core.SetDefaultOptions())
                    throw new InvalidOperationException((Resources.Strings.Current ?? new Strings()).CoreError_DefaultOptionsFailed);
                Get(core, onePath);
            }
            finally
            {
                // Restore the active options even when reading the defaults fails.
                old.Set(core, onePath);
            }

            ignorePath = new CorePathWithSubFolder[1];
            ignorePath[0] = new CorePathWithSubFolder();
            ignorePath[0].path = Resources.DataPath;
        }

        /// <summary>
        /// Copies the current core values into this options object. Path entries
        /// are cloned because CorePathWithSubFolder is a mutable reference type.
        /// </summary>
        public void Get(CoreLib core, bool onePath)
        {
            ArgumentNullException.ThrowIfNull(core);
            searchOptions = core.searchOptions.Clone();
            compareOptions = core.compareOptions.Clone();
            NormalizeUnsupportedAlgorithm();
            defectOptions = core.defectOptions.Clone();
            advancedOptions = core.advancedOptions.Clone();
            if (onePath)
            {
                if (searchPath == null || searchPath.Length == 0)
                    searchPath = new CorePathWithSubFolder[1];

                searchPath[0] = core.searchPath != null && core.searchPath.Length > 0
                    ? ClonePath(core.searchPath[0])
                    : null;
            }
            else
            {
                searchPath = PathClone(core.searchPath);
                ignorePath = PathClone(core.ignorePath);
                validPath = PathClone(core.validPath);
                deletePath = PathClone(core.deletePath);
            }
            ignoreFilenameFilter = core.ignoreFilenameFilter ?? "";
        }

        /// <summary>
        /// Sets the core options. Arrays and path entries are copied so the
        /// native/core session cannot mutate the profile's managed path objects.
        /// </summary>
        public void Set(CoreLib core, bool onePath)
        {
            ArgumentNullException.ThrowIfNull(core);
            ArgumentNullException.ThrowIfNull(searchOptions);
            ArgumentNullException.ThrowIfNull(compareOptions);
            ArgumentNullException.ThrowIfNull(defectOptions);
            ArgumentNullException.ThrowIfNull(advancedOptions);

            NormalizeUnsupportedAlgorithm();
            core.searchOptions = searchOptions.Clone();
            core.compareOptions = compareOptions.Clone();
            core.defectOptions = defectOptions.Clone();
            core.advancedOptions = advancedOptions.Clone();
            if (onePath)
            {
                CorePathWithSubFolder[] tmpSearch = new CorePathWithSubFolder[1];
                CorePathWithSubFolder[] tmpOther = new CorePathWithSubFolder[0];
                CorePathWithSubFolder firstPath = searchPath != null && searchPath.Length > 0
                    ? searchPath[0]
                    : null;

                if (firstPath != null && !string.IsNullOrWhiteSpace(firstPath.path) && Directory.Exists(firstPath.path))
                    tmpSearch[0] = firstPath.Clone();
                else
                    tmpSearch[0] = new CorePathWithSubFolder { path = Application.StartupPath };

                core.searchPath = tmpSearch;
                core.ignorePath = tmpOther;
                core.validPath = tmpOther;
                core.deletePath = tmpOther;
            }
            else
            {
                core.searchPath = PathClone(searchPath);
                core.ignorePath = PathClone(ignorePath);
                core.validPath = PathClone(validPath);
                core.deletePath = PathClone(deletePath);
                core.ignoreFilenameFilter = ignoreFilenameFilter ?? "";
            }
        }

        /// <summary>
        /// Migrates the legacy Dinov2 setting to SSIM. Dinov2 keeps its numeric
        /// enum slot for profile compatibility, but this CPU-only WinForms branch
        /// does not expose or run that algorithm; the native comparer also routes
        /// this legacy value through its SSIM fallback.
        /// </summary>
        private void NormalizeUnsupportedAlgorithm()
        {
            if (compareOptions != null && compareOptions.algorithmComparing == AlgorithmComparing.Dinov2)
                compareOptions.algorithmComparing = AlgorithmComparing.SSIM;
        }

        public void Validate(CoreLib core, bool onePath)
        {
            Set(core, onePath);
            Get(core, onePath);
        }

        public CoreOptions Clone()
        {
            return new CoreOptions(this);
        }

        public void CopyTo(ref CoreOptions options)
        {
            options.searchOptions = searchOptions.Clone();
            options.compareOptions = compareOptions.Clone();
            options.NormalizeUnsupportedAlgorithm();
            options.defectOptions = defectOptions.Clone();
            options.advancedOptions = advancedOptions.Clone();

            PathCopy(searchPath, ref options.searchPath);
            PathCopy(ignorePath, ref options.ignorePath);
            PathCopy(validPath, ref options.validPath);
            PathCopy(deletePath, ref options.deletePath);
            options.ignoreFilenameFilter = ignoreFilenameFilter ?? "";
        }

        public static void PathCopy(string[] source, ref string[] destination)
        {
            destination = Options.PathClone(source);
        }

        /// <summary>
        /// Deep-copies path entries. CorePathWithSubFolder is a class, so an
        /// array-only clone would leave the source and destination sharing the
        /// same mutable path objects.
        /// </summary>
        public static void PathCopy(CorePathWithSubFolder[] source, ref CorePathWithSubFolder[] destination)
        {
            if (source == null)
            {
                destination = new CorePathWithSubFolder[0];
                return;
            }

            destination = new CorePathWithSubFolder[source.Length];
            for (int i = 0; i < source.Length; ++i)
                destination[i] = ClonePath(source[i]);
        }

        public static string[] PathClone(string[] path)
        {
            return Options.PathClone(path);
        }

        public static CorePathWithSubFolder[] PathClone(CorePathWithSubFolder[] path)
        {
            CorePathWithSubFolder[] clone = new CorePathWithSubFolder[0];
            PathCopy(path, ref clone);
            return clone;
        }

        private static CorePathWithSubFolder ClonePath(CorePathWithSubFolder path)
        {
            return path == null ? null : path.Clone();
        }

        public static bool Equals(string[] path1, string[] path2)
        {
            return Options.Equals(path1, path2);
        }

        /// <summary>Compares path arrays by their values rather than array identity.</summary>
        public static bool Equals(CorePathWithSubFolder[] path1, CorePathWithSubFolder[] path2)
        {
            if (ReferenceEquals(path1, path2))
                return true;
            if (path1 == null || path2 == null || path1.Length != path2.Length)
                return false;

            for (int i = 0; i < path1.Length; ++i)
            {
                if (path1[i] == null || path2[i] == null)
                {
                    if (path1[i] != path2[i])
                        return false;
                }
                else if (!path1[i].Equals(path2[i]))
                {
                    return false;
                }
            }
            return true;
        }

        public bool Equals(CoreOptions options)
        {
            if (options == null)
                return false;
            if (!searchOptions.Equals(options.searchOptions))
                return false;
            if (!compareOptions.Equals(options.compareOptions))
                return false;
            if (!defectOptions.Equals(options.defectOptions))
                return false;
            if (!advancedOptions.Equals(options.advancedOptions))
                return false;
            if (!Equals(searchPath, options.searchPath))
                return false;
            if (!Equals(ignorePath, options.ignorePath))
                return false;
            if (!Equals(validPath, options.validPath))
                return false;
            if (!Equals(deletePath, options.deletePath))
                return false;
            if (ignoreFilenameFilter != options.ignoreFilenameFilter)
                return false;

            return true;
        }

        static public CoreOptions Load(string fileName, CoreLib core, bool onePath)
        {
            FileInfo fileInfo = new FileInfo(fileName);
            if (fileInfo.Exists)
            {
                FileStream fileStream = null;
                try
                {
                    XmlSerializer xmlSerializer = new XmlSerializer(typeof(CoreOptions));
                    fileStream = new FileStream(fileName, FileMode.Open, FileAccess.Read);
                    CoreOptions coreOptions = (CoreOptions)xmlSerializer.Deserialize(fileStream);
                    fileStream.Close();
                    coreOptions.Validate(core, onePath);
                    return coreOptions;
                }
                catch (Exception exception)
                {
                    if (fileStream != null)
                        fileStream.Close();
                    CoreOptions coreOptions = new CoreOptions(core);
                    coreOptions.LoadProblem = new UnreadableSettingsFile(fileName, exception);
                    return coreOptions;
                }
            }
            else
                return new CoreOptions(core);
        }

        /// <summary>
        /// Saves a profile atomically. During a command-line one-off run, the
        /// original profile folders are written to disk without temporarily
        /// mutating this live CoreOptions instance.
        /// </summary>
        public void Save(string fileName)
        {
            try
            {
                CoreOptions optionsToSave = new CoreOptions(this);
                if (profileSearchPath != null)
                    optionsToSave.searchPath = PathClone(profileSearchPath);
                if (profileIgnorePath != null)
                    optionsToSave.ignorePath = PathClone(profileIgnorePath);

                XmlSettingsPersistence.Save(fileName, optionsToSave);
            }
            catch (Exception exception)
            {
                MessageDialog.Show(
                    string.Format("無法儲存設定檔。\r\n\r\n檔案：{0}\r\n錯誤：{1}", fileName, exception.Message),
                    Resources.ProductName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        public string GetImageDataBasePath()
        {
            string directory = string.Format("{0}\\images\\{1}x{1}", Resources.UserPath, advancedOptions.reducedImageSize);
            DirectoryInfo directoryInfo = new DirectoryInfo(directory);
            if (!directoryInfo.Exists)
                directoryInfo.Create();
            return directory;
        }
    }
}
