
/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar, 2013-2018 Borisov Dmitry.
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
using System.Runtime.InteropServices;

using AntiDupl.NET.Core.Enums;

namespace AntiDupl.NET.Core.Original
{
    /// <summary>
    /// Provides the managed declarations for the native AntiDupl.dll API.
    /// </summary>
    public class CoreDll : DynamicModule
    {
        /// <summary>
        /// Initializes the native AntiDupl.dll module wrapper.
        /// </summary>
        public CoreDll()
            : base("AntiDupl.dll")
        {
        }

        //-----------API constants:--------------------------------------------

        /// <summary>
        /// Native API value representing false.
        /// </summary>
        public const int FALSE = 0;
        /// <summary>
        /// Native API value representing true.
        /// </summary>
        public const int TRUE = 1;

        /// <summary>
        /// Maximum length of a conventional Windows path buffer.
        /// </summary>
        public const int MAX_PATH = 260;
        /// <summary>
        /// Maximum length of an extended Windows path buffer.
        /// </summary>
        public const int MAX_PATH_EX = 32768;

        //-----------API enumerations------------------------------------------

        /// <summary>
        /// Identifies the category of path list managed by the native API.
        /// </summary>
        public enum PathType : int
        {
            /// <summary>Paths used as search roots.</summary>
            Search = 0,
            /// <summary>Paths excluded from searching.</summary>
            Ignore = 1,
            /// <summary>Paths considered valid targets.</summary>
            Valid = 2,
            /// <summary>Paths designated for deletion.</summary>
            Delete = 3,
        }

        /// <summary>
        /// Identifies the option group read or written through the native API.
        /// </summary>
        public enum OptionsType : int
        {
            /// <summary>Restore default values for all options.</summary>
            SetDefault = -1,
            /// <summary>Search options.</summary>
            Search = 0,
            /// <summary>Image comparison options.</summary>
            Compare = 1,
            /// <summary>Image defect detection options.</summary>
            Defect = 2,
            /// <summary>Advanced processing options.</summary>
            Advanced = 3,
        }

        /// <summary>
        /// Identifies the type of file handled by native load, save, and clear operations.
        /// </summary>
        public enum FileType : int
        {
            /// <summary>Application options file.</summary>
            Options = 0,
            /// <summary>Search result file.</summary>
            Result = 1,
            /// <summary>Image mistake database file.</summary>
            MistakeDataBase = 2,
            /// <summary>Image database file.</summary>
            ImageDataBase = 3,
            /// <summary>Temporary data file.</summary>
            Temporary = 4,
        }

        /// <summary>
        /// Identifies the field used to sort search results.
        /// </summary>
        public enum SortType : int
        {
            /// <summary>Sort by result type.</summary>
            ByType = 0,
            /// <summary>Sort by the sorted path.</summary>
            BySortedPath = 1,
            /// <summary>Sort by the sorted file name.</summary>
            BySortedName = 2,
            /// <summary>Sort by the sorted directory.</summary>
            BySortedDirectory = 3,
            /// <summary>Sort by the sorted file size.</summary>
            BySortedSize = 4,
            /// <summary>Sort by the sorted file time.</summary>
            BySortedTime = 5,
            /// <summary>Sort by the sorted image type.</summary>
            BySortedType = 6,
            /// <summary>Sort by the sorted image width.</summary>
            BySortedWidth = 7,
            /// <summary>Sort by the sorted image height.</summary>
            BySortedHeight = 8,
            /// <summary>Sort by the sorted image area.</summary>
            BySortedArea = 9,
            /// <summary>Sort by the sorted image ratio.</summary>
            BySortedRatio = 10,
            /// <summary>Sort by the sorted image blockiness.</summary>
            BySortedBlockiness = 11,
            /// <summary>Sort by the sorted image blurring.</summary>
            BySortedBlurring = 12,
            /// <summary>Sort by the first image path.</summary>
            ByFirstPath = 13,
            /// <summary>Sort by the first image file name.</summary>
            ByFirstName = 14,
            /// <summary>Sort by the first image directory.</summary>
            ByFirstDirectory = 15,
            /// <summary>Sort by the first image file size.</summary>
            ByFirstSize = 16,
            /// <summary>Sort by the first image file time.</summary>
            ByFirstTime = 17,
            /// <summary>Sort by the first image type.</summary>
            ByFirstType = 18,
            /// <summary>Sort by the first image width.</summary>
            ByFirstWidth = 19,
            /// <summary>Sort by the first image height.</summary>
            ByFirstHeight = 20,
            /// <summary>Sort by the first image area.</summary>
            ByFirstArea = 21,
            /// <summary>Sort by the first image ratio.</summary>
            ByFirstRatio = 22,
            /// <summary>Sort by the first image blockiness.</summary>
            ByFirstBlockiness = 23,
            /// <summary>Sort by the first image blurring.</summary>
            ByFirstBlurring = 24,
            /// <summary>Sort by the second image path.</summary>
            BySecondPath = 25,
            /// <summary>Sort by the second image file name.</summary>
            BySecondName = 26,
            /// <summary>Sort by the second image directory.</summary>
            BySecondDirectory = 27,
            /// <summary>Sort by the second image file size.</summary>
            BySecondSize = 28,
            /// <summary>Sort by the second image file time.</summary>
            BySecondTime = 29,
            /// <summary>Sort by the second image type.</summary>
            BySecondType = 30,
            /// <summary>Sort by the second image width.</summary>
            BySecondWidth = 31,
            /// <summary>Sort by the second image height.</summary>
            BySecondHeight = 32,
            /// <summary>Sort by the second image area.</summary>
            BySecondArea = 33,
            /// <summary>Sort by the second image ratio.</summary>
            BySecondRatio = 34,
            /// <summary>Sort by the second image blockiness.</summary>
            BySecondBlockiness = 35,
            /// <summary>Sort by the second image blurring.</summary>
            BySecondBlurring = 36,
            /// <summary>Sort by the detected defect.</summary>
            ByDefect = 37,
            /// <summary>Sort by the image difference value.</summary>
            ByDifference = 38,
            /// <summary>Sort by the image transformation.</summary>
            ByTransform = 39,
            /// <summary>Sort by group identifier.</summary>
            ByGroup = 40,
            /// <summary>Sort by group size.</summary>
            ByGroupSize = 41,
            /// <summary>Sort by the result hint.</summary>
            ByHint = 42,
        }

        /// <summary>
        /// Identifies an operation applied globally to search results.
        /// </summary>
        public enum GlobalActionType : int
        {
            /// <summary>Set a hint for the applicable results.</summary>
            SetHint = 0,
            /// <summary>Set a group for the applicable results.</summary>
            SetGroup = 1,
            /// <summary>Refresh the result state.</summary>
            Refresh = 2,
            /// <summary>Undo the previous operation.</summary>
            Undo = 3,
            /// <summary>Redo the previously undone operation.</summary>
            Redo = 4,
        }

        /// <summary>
        /// Identifies an operation applied to an individual result or image.
        /// </summary>
        public enum LocalActionType : int //то же что и  enum adLocalActionType : adInt32, также еще в class HotKeyOptions enum Action
        {
            /// <summary>Delete the defective image.</summary>
            DeleteDefect = 0,
            /// <summary>Delete the first image.</summary>
            DeleteFirst = 1,
            /// <summary>Delete the second image.</summary>
            DeleteSecond = 2,
            /// <summary>Delete both images.</summary>
            DeleteBoth = 3,
            /// <summary>Rename the first image to the second image name.</summary>
            RenameFirstToSecond = 4,
            /// <summary>Rename the second image to the first image name.</summary>
            RenameSecondToFirst = 5,
            /// <summary>Rename the first image using the second image name as a pattern.</summary>
            RenameFirstLikeSecond = 6,
            /// <summary>Rename the second image using the first image name as a pattern.</summary>
            RenameSecondLikeFirst = 7,
            /// <summary>Move the first image to the second image directory.</summary>
            MoveFirstToSecond = 8,
            /// <summary>Move the second image to the first image directory.</summary>
            MoveSecondToFirst = 9,
            /// <summary>Move and rename the first image to match the second image.</summary>
            MoveAndRenameFirstToSecond = 10,
            /// <summary>Move and rename the second image to match the first image.</summary>
            MoveAndRenameSecondToFirst = 11,
            /// <summary>Perform the hint associated with the result.</summary>
            PerformHint = 12,
            /// <summary>Mark the result as a mistake.</summary>
            Mistake = 13,
        }

        /// <summary>
        /// Identifies the condition used to check whether an action is enabled.
        /// </summary>
        public enum ActionEnableType : int
        {
            /// <summary>Check whether any action is available.</summary>
            Any = 0,
            /// <summary>Check whether a defect action is available.</summary>
            Defect = 1,
            /// <summary>Check whether a duplicate-pair action is available.</summary>
            DuplPair = 2,
            /// <summary>Check whether the result hint can be performed.</summary>
            PerformHint = 3,
            /// <summary>Check whether undo is available.</summary>
            Undo = 4,
            /// <summary>Check whether redo is available.</summary>
            Redo = 5,
        }

        /// <summary>
        /// Identifies whether an operation targets the current item or selected items.
        /// </summary>
        public enum TargetType : int
        {
            /// <summary>Target the current item.</summary>
            Current = 0,
            /// <summary>Target the selected items.</summary>
            Selected = 1,
        }

        /// <summary>
        /// Identifies which image in the current pair is renamed.
        /// </summary>
        public enum RenameCurrentType : int
        {
            /// <summary>Rename the first image.</summary>
            First = 0,
            /// <summary>Rename the second image.</summary>
            Second = 1,
        }

        /// <summary>
        /// Represents the execution state reported by a native worker thread.
        /// </summary>
        public enum StateType : int
        {
            /// <summary>No active state.</summary>
            None = 0,
            /// <summary>The thread is working.</summary>
            Work = 1,
            /// <summary>The thread is waiting.</summary>
            Wait = 2,
            /// <summary>The thread has stopped.</summary>
            Stop = 3,
        }

        /// <summary>
        /// Identifies the type of a search result.
        /// </summary>
        public enum ResultType : int
        {
            /// <summary>No result type.</summary>
            None = 0,
            /// <summary>A result representing a defective image.</summary>
            DefectImage = 1,
            /// <summary>A result representing a duplicate image pair.</summary>
            DuplImagePair = 2,
        }

        /// <summary>
        /// Identifies an image file format supported by the native core.
        /// </summary>
        public enum ImageType : int
        {
            /// <summary>Unknown or unspecified image format.</summary>
            None = 0,
            /// <summary>Windows Bitmap format.</summary>
            Bmp = 1,
            /// <summary>Graphics Interchange Format.</summary>
            Gif = 2,
            /// <summary>JPEG image format.</summary>
            Jpeg = 3,
            /// <summary>Portable Network Graphics format.</summary>
            Png = 4,
            /// <summary>Tagged Image File Format.</summary>
            Tiff = 5,
            /// <summary>Enhanced Metafile format.</summary>
            Emf = 6,
            /// <summary>Windows Metafile format.</summary>
            Wmf = 7,
            /// <summary>Exchangeable Image File Format.</summary>
            Exif = 8,
            /// <summary>Windows icon format.</summary>
            Icon = 9,
            /// <summary>JPEG 2000 format.</summary>
            Jp2 = 10,
            /// <summary>Adobe Photoshop document format.</summary>
            Psd = 11,
            /// <summary>DirectDraw Surface format.</summary>
            Dds = 12,
            /// <summary>Targa image format.</summary>
            Tga = 13,
            /// <summary>WebP image format.</summary>
            Webp = 14,
            /// <summary>High Efficiency Image File format.</summary>
            Heif = 15,
            /// <summary>AV1 Image File format.</summary>
            Avif = 16,
            /// <summary>JPEG XL image format.</summary>
            Jxl = 17,
        }

        /// <summary>
        /// Identifies a detected image defect.
        /// </summary>
        public enum DefectType : int
        {
            /// <summary>No defect.</summary>
            None = 0,
            /// <summary>Unknown defect.</summary>
            Unknown = 1,
            /// <summary>The JPEG end marker is missing.</summary>
            JpegEndMarkerIsAbsent = 2,
            /// <summary>Blockiness defect.</summary>
            Blockiness = 3,
            /// <summary>Blurring defect.</summary>
            Blurring = 4,
        }

        /// <summary>
        /// Identifies the rotation and mirroring transformation of an image.
        /// </summary>
        public enum TransformType : int
        {
            /// <summary>No rotation or mirroring.</summary>
            Turn_0 = 0,
            /// <summary>Rotate by 90 degrees.</summary>
            Turn_90 = 1,
            /// <summary>Rotate by 180 degrees.</summary>
            Turn_180 = 2,
            /// <summary>Rotate by 270 degrees.</summary>
            Turn_270 = 3,
            /// <summary>Mirror without rotation.</summary>
            MirrorTurn_0 = 4,
            /// <summary>Mirror and rotate by 90 degrees.</summary>
            MirrorTurn_90 = 5,
            /// <summary>Mirror and rotate by 180 degrees.</summary>
            MirrorTurn_180 = 6,
            /// <summary>Mirror and rotate by 270 degrees.</summary>
            MirrorTurn_270 = 7,
        }

        /// <summary>
        /// Identifies the recommended action for a result.
        /// </summary>
        public enum HintType : int
        {
            /// <summary>No hint.</summary>
            None = 0,
            /// <summary>Delete the first image.</summary>
            DeleteFirst = 1,
            /// <summary>Delete the second image.</summary>
            DeleteSecond = 2,
            /// <summary>Rename the first image to the second image name.</summary>
            RenameFirstToSecond = 3,
            /// <summary>Rename the second image to the first image name.</summary>
            RenameSecondToFirst = 4,
        }

        /// <summary>
        /// Identifies the pixel format used by a native bitmap.
        /// </summary>
        public enum PixelFormatType : int
        {
            /// <summary>No pixel format.</summary>
            None = 0,
            /// <summary>32-bit ARGB pixel format.</summary>
            Argb32 = 1,
        }

        /// <summary>
        /// Identifies a worker thread in the native core.
        /// </summary>
        public enum ThreadType : int
        {
            /// <summary>Main processing thread.</summary>
            Main = 0,
            /// <summary>Image collection thread.</summary>
            Collect = 1,
            /// <summary>Image comparison thread.</summary>
            Compare = 2,
        }

        /// <summary>
        /// Identifies the component whose version is requested from the native core.
        /// </summary>
        public enum VersionType : int
        {
            /// <summary>AntiDupl core version.</summary>
            AntiDupl = 0,
            /// <summary>SIMD implementation version.</summary>
            Simd = 1,
            /// <summary>OpenJPEG library version.</summary>
            OpenJpeg = 2,
            /// <summary>WebP library version.</summary>
            Webp = 3,
            /// <summary>TurboJPEG library version.</summary>
            TurboJpeg = 4,
            /// <summary>HEIF library version.</summary>
            Heif = 5,
            /// <summary>AVIF library version.</summary>
            Avif = 6,
            /// <summary>JPEG XL library version.</summary>
            Jxl = 7,
        }

        /// <summary>
        /// Identifies a selection operation for image items.
        /// </summary>
        public enum SelectionType : int
        {
            /// <summary>Select the current image.</summary>
            SelectCurrent = 0,
            /// <summary>Clear the selection of the current image.</summary>
            UnselectCurrent = 1,
            /// <summary>Select all images.</summary>
            SelectAll = 2,
            /// <summary>Clear the selection of all images.</summary>
            UnselectAll = 3,
            /// <summary>Select all images except the specified image.</summary>
            SelectAllButThis = 4,
        }

        //-----------API structures--------------------------------------------

        /// <summary>
        /// Native-compatible options controlling which image formats and file categories are searched.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct adSearchOptions
        {
            /// <summary>Whether system files are included.</summary>
            public int system;
            /// <summary>Whether hidden files are included.</summary>
            public int hidden;
            /// <summary>Whether JPEG files are searched.</summary>
            public int JPEG;
            /// <summary>Whether BMP files are searched.</summary>
            public int BMP;
            /// <summary>Whether GIF files are searched.</summary>
            public int GIF;
            /// <summary>Whether PNG files are searched.</summary>
            public int PNG;
            /// <summary>Whether TIFF files are searched.</summary>
            public int TIFF;
            /// <summary>Whether EMF files are searched.</summary>
            public int EMF;
            /// <summary>Whether WMF files are searched.</summary>
            public int WMF;
            /// <summary>Whether EXIF files are searched.</summary>
            public int EXIF;
            /// <summary>Whether icon files are searched.</summary>
            public int ICON;
            /// <summary>Whether JPEG 2000 files are searched.</summary>
            public int JP2;
            /// <summary>Whether PSD files are searched.</summary>
            public int PSD;
            /// <summary>Whether DDS files are searched.</summary>
            public int DDS;
            /// <summary>Whether TGA files are searched.</summary>
            public int TGA;
            /// <summary>Whether WebP files are searched.</summary>
            public int WEBP;
            /// <summary>Whether HEIF files are searched.</summary>
            public int HEIF;
            /// <summary>Whether AVIF files are searched.</summary>
            public int AVIF;
            /// <summary>Whether JPEG XL files are searched.</summary>
            public int JXL;
        }

        /// <summary>
        /// Native-compatible options controlling image comparison.
        /// Field order must remain synchronized with the native adCompareOptions structure.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct adCompareOptions
        {
            /// <summary>Whether exact equality is checked.</summary>
            public int checkOnEquality;
            /// <summary>Whether transformed images are considered.</summary>
            public int transformedImage;
            /// <summary>Whether shifted images are considered.</summary>
            public int shiftedImage;
            /// <summary>Whether image size is used as a comparison control.</summary>
            public int sizeControl;
            /// <summary>Whether image type is used as a comparison control.</summary>
            public int typeControl;
            /// <summary>Whether image aspect ratio is used as a comparison control.</summary>
            public int ratioControl;
            /// <summary>Threshold used to determine the permitted image difference.</summary>
            public double thresholdDifference;
            /// <summary>Minimum image size accepted for comparison.</summary>
            public int minimalImageSize;
            /// <summary>Maximum image size accepted for comparison.</summary>
            public int maximalImageSize;
            /// <summary>Whether images in the same folder may be compared.</summary>
            public int compareInsideOneFolder;
            /// <summary>Whether images in the same search path may be compared.</summary>
            public int compareInsideOneSearchPath;
            /// <summary>Algorithm used to compare images.</summary>
            public AlgorithmComparing algorithmComparing;
            /// <summary>Whether hard-linked files are skipped.</summary>
            public int skipHardlinks;

            // Must match the final field of native adCompareOptions in AntiDupl.h.
            /// <summary>Whether files with identical names are compared.</summary>
            public int compareSameFileName;
        }

        /// <summary>
        /// Native-compatible options controlling image defect detection.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct adDefectOptions
        {
            /// <summary>Whether defect detection is enabled.</summary>
            public int checkOnDefect;
            /// <summary>Whether blockiness detection is enabled.</summary>
            public int checkOnBlockiness;
            /// <summary>Threshold used for blockiness detection.</summary>
            public int blockinessThreshold;
            /// <summary>Whether blockiness detection is restricted to non-JPEG images.</summary>
            public int checkOnBlockinessOnlyNotJpeg;
            /// <summary>Whether blurring detection is enabled.</summary>
            public int checkOnBlurring;
            /// <summary>Threshold used for blurring detection.</summary>
            public int blurringThreshold;
        }

        /// <summary>
        /// Native-compatible advanced processing options.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct adAdvancedOptions
        {
            /// <summary>Whether deleted files are moved to the recycle bin.</summary>
            public int deleteToRecycleBin;
            /// <summary>Whether the mistake database is enabled.</summary>
            public int mistakeDataBase;
            /// <summary>Resolution used for image ratio calculations.</summary>
            public int ratioResolution;
            /// <summary>Number of image comparison worker threads.</summary>
            public int compareThreadCount;
            /// <summary>Number of image collection worker threads.</summary>
            public int collectThreadCount;
            /// <summary>Reduced image size used by the processing pipeline.</summary>
            public int reducedImageSize;
            /// <summary>Maximum number of operations retained in the undo queue.</summary>
            public int undoQueueSize;
            /// <summary>Maximum number of search results.</summary>
            public int resultCountMax;
            /// <summary>Width of the image frame ignored during processing.</summary>
            public int ignoreFrameWidth;
            /// <summary>Whether the libjpeg-turbo implementation is used.</summary>
            public int useLibJpegTurbo;
        }

        /// <summary>
        /// Native-compatible counters describing the current search and processing statistics.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct adStatistic
        {
            /// <summary>Number of scanned folders.</summary>
            public UIntPtr scanedFolderNumber;
            /// <summary>Number of images found during searching.</summary>
            public UIntPtr searchedImageNumber;
            /// <summary>Total size of images found during searching.</summary>
            public ulong searchedImageSize;
            /// <summary>Number of images collected for processing.</summary>
            public UIntPtr collectedImageNumber;
            /// <summary>Number of images processed by comparison.</summary>
            public UIntPtr comparedImageNumber;
            /// <summary>Number of active collection threads.</summary>
            public UIntPtr collectThreadCount;
            /// <summary>Number of active comparison threads.</summary>
            public UIntPtr compareThreadCount;
            /// <summary>Number of defective images found.</summary>
            public UIntPtr defectImageNumber;
            /// <summary>Number of duplicate image pairs found.</summary>
            public UIntPtr duplImagePairNumber;
            /// <summary>Number of images renamed.</summary>
            public UIntPtr renamedImageNumber;
            /// <summary>Number of images deleted.</summary>
            public UIntPtr deletedImageNumber;
            /// <summary>Total size of deleted images.</summary>
            public ulong deletedImageSize;
        };

        /// <summary>
        /// Native-compatible status information for a worker thread.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct adStatusW
        {
            /// <summary>Current execution state of the thread.</summary>
            public StateType state;
            /// <summary>Path currently being processed by the thread.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            public string path;
            /// <summary>Current progress position.</summary>
            public UIntPtr current;
            /// <summary>Total amount of work reported for the current operation.</summary>
            public UIntPtr total;
        }

        /// <summary>
        /// Maximum number of characters reserved for each EXIF text field.
        /// </summary>
        public const int MAX_EXIF_SIZE = 260;
        // Она же class TImageExif decimal в dll
        /// <summary>
        /// Native-compatible collection of textual EXIF metadata fields.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct adImageExifW
        {
            /// <summary>Indicates whether the EXIF information is empty.</summary>
            public int isEmpty;
            /// <summary>Image description from EXIF metadata.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            public string imageDescription;
            /// <summary>Camera or equipment manufacturer.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            public string equipMake;
            /// <summary>Camera or equipment model.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            public string equipModel;
            /// <summary>Software used to process the image.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            public string softwareUsed;
            /// <summary>Date and time recorded in EXIF metadata.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            public string dateTime;
            /// <summary>Artist or creator recorded in EXIF metadata.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            public string artist;
            /// <summary>User comment recorded in EXIF metadata.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            public string userComment;
        }

        // Она же структура TImageInfo в dll.
        /// <summary>
        /// Native-compatible metadata for an image in the search results.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct adImageInfoW
        {
            /// <summary>Native identifier of the image.</summary>
            public IntPtr id;
            /// <summary>Full image file path.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            public string path;
            /// <summary>Image file size in bytes.</summary>
            public ulong size;
            /// <summary>Image file time value.</summary>
            public ulong time;
            /// <summary>Image content hash.</summary>
            public uint hash;
            /// <summary>Image file format.</summary>
            public ImageType type;
            /// <summary>Image width in pixels.</summary>
            public uint width;
            /// <summary>Image height in pixels.</summary>
            public uint height;
            /// <summary>Measured image blockiness value.</summary>
            public double blockiness;
            /// <summary>Measured image blurring value.</summary>
            public double blurring;
            /// <summary>EXIF metadata associated with the image.</summary>
            public adImageExifW exifInfo;
            /// <summary>JPEG peak information returned by the native core.</summary>
            public uint jpegPeaks;
        }

        /// <summary>
        /// Native-compatible description of a defect or duplicate-pair result.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public class adResultW
        {
            /// <summary>Type of search result.</summary>
            public ResultType type;
            /// <summary>First image associated with the result.</summary>
            [MarshalAs(UnmanagedType.Struct)]
            public adImageInfoW first;
            /// <summary>Second image associated with the result.</summary>
            [MarshalAs(UnmanagedType.Struct)]
            public adImageInfoW second;
            /// <summary>Detected defect type.</summary>
            public DefectType defect;
            /// <summary>Difference value between the images.</summary>
            public double difference;
            /// <summary>Transformation relating the images.</summary>
            public TransformType transform;
            /// <summary>Native identifier of the result group.</summary>
            public IntPtr group;
            /// <summary>Number of items in the result group.</summary>
            public IntPtr groupSize;
            /// <summary>Recommended action associated with the result.</summary>
            public HintType hint;
        }

        /// <summary>
        /// Native-compatible identifier and size information for a result group.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct adGroup
        {
            /// <summary>Native identifier of the group.</summary>
            public IntPtr id;
            /// <summary>Number of results in the group.</summary>
            public IntPtr size;
        }

        /// <summary>
        /// Native-compatible description of a pixel bitmap.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct adBitmap
        {
            /// <summary>Bitmap width in pixels.</summary>
            public uint width;
            /// <summary>Bitmap height in pixels.</summary>
            public uint height;
            /// <summary>Number of bytes between consecutive bitmap rows.</summary>
            public int stride;
            /// <summary>Pixel format used by the bitmap data.</summary>
            public PixelFormatType format;
            /// <summary>Pointer to the native pixel buffer.</summary>
            public IntPtr data;
        }

        // NEW: candidate descriptor returned by the scan-only export adScanCandidatesW.
        // ВНИМАНИЕ: использовать ТОЛЬКО как справочник нативного макета.
        // В массивах (adCandidateInfoW[]) CLR кладёт поля string по ссылке (шаг 24 байта
        // вместо 65552), и записи ядра выйдут за пределы массива (AV).
        // CoreLib.ScanCandidates работает с сырым char[]-буфером (как GetPath/SetPath).
        /// <summary>
        /// Describes a candidate image returned by the native scan-only API.
        /// This structure documents the native layout; it must not be marshalled as an array of managed instances.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct adCandidateInfoW
        {
            /// <summary>Full path of the candidate image.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            public string path;
            /// <summary>Candidate image file size in bytes.</summary>
            public ulong size;
            /// <summary>Candidate image file time value.</summary>
            public ulong time;
        }

        /// <summary>
        /// Native-compatible path entry with a subfolder-search flag.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct adPathWithSubFolderW
        {
            /// <summary>Directory path.</summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            public string path;
            /// <summary>Non-zero when subfolders should also be searched.</summary>
            public int enableSubFolder;
        }

        //-------------------API functions:------------------------------------

        /// <summary>
        /// Native delegate for retrieving a component version string.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adVersionGet_fn(VersionType versionType, IntPtr pVersion, IntPtr pVersionSize);
        /// <summary>
        /// Entry point for retrieving a native component version.
        /// </summary>
        [DynamicModuleApi]
        public adVersionGet_fn adVersionGet = null;

        /// <summary>
        /// Native delegate for creating an AntiDupl instance.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate IntPtr adCreate_fn(string userPath);
        /// <summary>
        /// Entry point for creating an AntiDupl instance.
        /// </summary>
        [DynamicModuleApi]
        public adCreate_fn adCreateW = null;

        /// <summary>
        /// Native delegate for releasing an AntiDupl instance.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adRelease_fn(IntPtr handle);
        /// <summary>
        /// Entry point for releasing an AntiDupl instance.
        /// </summary>
        [DynamicModuleApi]
        public adRelease_fn adRelease = null;

        /// <summary>
        /// Native delegate for stopping active processing.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adStop_fn(IntPtr handle);
        /// <summary>
        /// Entry point for stopping active processing.
        /// </summary>
        [DynamicModuleApi]
        public adStop_fn adStop = null;

        /// <summary>
        /// Native delegate for starting the search and comparison process.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adSearch_fn(IntPtr handle);
        /// <summary>
        /// Entry point for starting the search and comparison process.
        /// </summary>
        [DynamicModuleApi]
        public adSearch_fn adSearch = null;

        /// <summary>
        /// Native delegate for scanning candidate images without running the full comparison process.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adScanCandidatesW_fn(IntPtr handle, IntPtr pCandidates, IntPtr pCandidateSize);
        /// <summary>
        /// Entry point for scanning candidate images.
        /// </summary>
        [DynamicModuleApi]
        public adScanCandidatesW_fn adScanCandidatesW = null;

        /// <summary>
        /// Native delegate for loading a file of the specified type.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adLoadW_fn(IntPtr handle, FileType fileType, string fileName, int check);
        /// <summary>
        /// Entry point for loading a file of the specified type.
        /// </summary>
        [DynamicModuleApi]
        public adLoadW_fn adLoadW = null;

        /// <summary>
        /// Native delegate for saving a file of the specified type.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adSaveW_fn(IntPtr handle, FileType fileType, string fileName);
        /// <summary>
        /// Entry point for saving a file of the specified type.
        /// </summary>
        [DynamicModuleApi]
        public adSaveW_fn adSaveW = null;

        /// <summary>
        /// Native delegate for clearing data of the specified file type.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adClear_fn(IntPtr handle, FileType fileType);
        /// <summary>
        /// Entry point for clearing data of the specified file type.
        /// </summary>
        [DynamicModuleApi]
        public adClear_fn adClear = null;

        /// <summary>
        /// Native delegate for retrieving an option structure.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adOptionsGet_fn(IntPtr handle, OptionsType optionsType, IntPtr pOptions);
        /// <summary>
        /// Entry point for retrieving an option structure.
        /// </summary>
        [DynamicModuleApi]
        public adOptionsGet_fn adOptionsGet = null;

        /// <summary>
        /// Native delegate for applying an option structure.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adOptionsSet_fn(IntPtr handle, OptionsType optionsType, IntPtr pOptions);
        /// <summary>
        /// Entry point for applying an option structure.
        /// </summary>
        [DynamicModuleApi]
        public adOptionsSet_fn adOptionsSet = null;

        /// <summary>
        /// Native delegate for setting paths together with their subfolder-search flags.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adPathWithSubFolderSetW_fn(IntPtr handle, PathType pathType, IntPtr pPaths, IntPtr pathSize);
        /// <summary>
        /// Entry point for setting paths together with their subfolder-search flags.
        /// </summary>
        [DynamicModuleApi]
        public adPathWithSubFolderSetW_fn adPathWithSubFolderSetW = null;

        /// <summary>
        /// Native delegate for retrieving paths of the specified category.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adPathGetW_fn(IntPtr handle, PathType pathType, IntPtr pPath, IntPtr pPathSize);
        /// <summary>
        /// Entry point for retrieving paths of the specified category.
        /// </summary>
        [DynamicModuleApi]
        public adPathGetW_fn adPathGetW = null;

        /// <summary>
        /// Native delegate for setting paths of the specified category.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adPathSetW_fn(IntPtr handle, PathType pathType, IntPtr pPath, IntPtr pathSize);
        /// <summary>
        /// Entry point for setting paths of the specified category.
        /// </summary>
        [DynamicModuleApi]
        public adPathSetW_fn adPathSetW = null;

        /// <summary>
        /// Native delegate for setting the filename exclusion filter.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adIgnoreFilenameFilterSetW_fn(IntPtr handle, string filter);
        /// <summary>
        /// Entry point for setting the filename exclusion filter.
        /// </summary>
        [DynamicModuleApi]
        public adIgnoreFilenameFilterSetW_fn adIgnoreFilenameFilterSetW = null;

        /// <summary>
        /// Native delegate for retrieving the filename exclusion filter.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adIgnoreFilenameFilterGetW_fn(IntPtr handle, IntPtr pFilter, IntPtr bufferSize, IntPtr pFilterSize);
        /// <summary>
        /// Entry point for retrieving the filename exclusion filter.
        /// </summary>
        [DynamicModuleApi]
        public adIgnoreFilenameFilterGetW_fn adIgnoreFilenameFilterGetW = null;

        /// <summary>
        /// Native delegate for retrieving search statistics.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adStatisticGet_fn(IntPtr handle, IntPtr pStatistic);
        /// <summary>
        /// Entry point for retrieving search statistics.
        /// </summary>
        [DynamicModuleApi]
        public adStatisticGet_fn adStatisticGet = null;

        /// <summary>
        /// Native delegate for retrieving the status of a worker thread.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adStatusGetW_fn(IntPtr handle, ThreadType threadType, IntPtr threadId, IntPtr pStatusW);
        /// <summary>
        /// Entry point for retrieving the status of a worker thread.
        /// </summary>
        [DynamicModuleApi]
        public adStatusGetW_fn adStatusGetW = null;

        /// <summary>
        /// Native delegate for sorting search results.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adResultSort_fn(IntPtr handle, SortType sortType, int increasing);
        /// <summary>
        /// Entry point for sorting search results.
        /// </summary>
        [DynamicModuleApi]
        public adResultSort_fn adResultSort = null;

        /// <summary>
        /// Native delegate for applying a global action to search results.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adResultApply_fn(IntPtr handle, GlobalActionType globalActionType);
        /// <summary>
        /// Entry point for applying a global action to search results.
        /// </summary>
        [DynamicModuleApi]
        public adResultApply_fn adResultApply = null;

        /// <summary>
        /// Native delegate for applying a local action to the current or selected results.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adResultApplyTo_fn(IntPtr handle, LocalActionType localActionType, TargetType targetType);
        /// <summary>
        /// Entry point for applying a local action to search results.
        /// </summary>
        [DynamicModuleApi]
        public adResultApplyTo_fn adResultApplyTo = null;

        /// <summary>
        /// Native delegate for checking whether an action can currently be applied.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adCanApply_fn(IntPtr handle, ActionEnableType actionEnableType, IntPtr pEnable);
        /// <summary>
        /// Entry point for checking whether an action can currently be applied.
        /// </summary>
        [DynamicModuleApi]
        public adCanApply_fn adCanApply = null;

        /// <summary>
        /// Native delegate for renaming the current image.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adRenameCurrentW_fn(IntPtr handle, RenameCurrentType renameCurrentType, string newFileName);
        /// <summary>
        /// Entry point for renaming the current image.
        /// </summary>
        [DynamicModuleApi]
        public adRenameCurrentW_fn adRenameCurrentW = null;

        /// <summary>
        /// Native delegate for moving the current result group to a directory.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adMoveCurrentGroupW_fn(IntPtr handle, string directory);
        /// <summary>
        /// Entry point for moving the current result group to a directory.
        /// </summary>
        [DynamicModuleApi]
        public adMoveCurrentGroupW_fn adMoveCurrentGroupW = null;

        /// <summary>
        /// Native delegate for renaming the current result group using a filename.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adRenameCurrentGroupAsW_fn(IntPtr handle, string fileName);
        /// <summary>
        /// Entry point for renaming the current result group.
        /// </summary>
        [DynamicModuleApi]
        public adRenameCurrentGroupAsW_fn adRenameCurrentGroupAsW = null;

        /// <summary>
        /// Native delegate for retrieving a range of search results.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adResultGetW_fn(IntPtr handle, IntPtr pStartFrom, IntPtr pResult, IntPtr pResultSize);
        /// <summary>
        /// Entry point for retrieving a range of search results.
        /// </summary>
        [DynamicModuleApi]
        public adResultGetW_fn adResultGetW = null;

        /// <summary>
        /// Native delegate for changing the selection state of a range of results.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adSelectionSet_fn(IntPtr handle, IntPtr pStartFrom, UIntPtr size, int value);
        /// <summary>
        /// Entry point for changing the selection state of a range of results.
        /// </summary>
        [DynamicModuleApi]
        public adSelectionSet_fn adSelectionSet = null;

        /// <summary>
        /// Native delegate for retrieving the selection state of a range of results.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adSelectionGet_fn(IntPtr handle, IntPtr pStartFrom, IntPtr pSelection, IntPtr pSelectionSize);
        /// <summary>
        /// Entry point for retrieving the selection state of a range of results.
        /// </summary>
        [DynamicModuleApi]
        public adSelectionGet_fn adSelectionGet = null;

        /// <summary>
        /// Native delegate for setting the current result index.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adCurrentSet_fn(IntPtr handle, IntPtr index);
        /// <summary>
        /// Entry point for setting the current result index.
        /// </summary>
        [DynamicModuleApi]
        public adCurrentSet_fn adCurrentSet = null;

        /// <summary>
        /// Native delegate for retrieving the current result index.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adCurrentGet_fn(IntPtr handle, IntPtr pIndex);
        /// <summary>
        /// Entry point for retrieving the current result index.
        /// </summary>
        [DynamicModuleApi]
        public adCurrentGet_fn adCurrentGet = null;

        /// <summary>
        /// Native delegate for retrieving result group information.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adGroupGet_fn(IntPtr handle, IntPtr pStartFrom, IntPtr pGroup, IntPtr pGroupSize);
        /// <summary>
        /// Entry point for retrieving result group information.
        /// </summary>
        [DynamicModuleApi]
        public adGroupGet_fn adGroupGet = null;

        /// <summary>
        /// Native delegate for retrieving image information in a result group.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adImageInfoGetW_fn(IntPtr handle, IntPtr groupId, IntPtr pStartFrom, IntPtr pImageInfo, IntPtr pImageInfoSize);
        /// <summary>
        /// Entry point for retrieving image information in a result group.
        /// </summary>
        [DynamicModuleApi]
        public adImageInfoGetW_fn adImageInfoGetW = null;

        /// <summary>
        /// Native delegate for changing the selection state of an image in a result group.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adImageInfoSelectionSet_fn(IntPtr handle, IntPtr groupId, IntPtr index, SelectionType selectionType);
        /// <summary>
        /// Entry point for changing the selection state of an image in a result group.
        /// </summary>
        [DynamicModuleApi]
        public adImageInfoSelectionSet_fn adImageInfoSelectionSet = null;

        /// <summary>
        /// Native delegate for retrieving image selection states in a result group.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adImageInfoSelectionGet_fn(IntPtr handle, IntPtr groupId, IntPtr pStartFrom, IntPtr pSelection, IntPtr pSelectionSize);
        /// <summary>
        /// Entry point for retrieving image selection states in a result group.
        /// </summary>
        [DynamicModuleApi]
        public adImageInfoSelectionGet_fn adImageInfoSelectionGet = null;

        /// <summary>
        /// Native delegate for renaming an image in a result group.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adImageInfoRenameW_fn(IntPtr handle, IntPtr groupId, IntPtr index, string newFileName);
        /// <summary>
        /// Entry point for renaming an image in a result group.
        /// </summary>
        [DynamicModuleApi]
        public adImageInfoRenameW_fn adImageInfoRenameW = null;

        /// <summary>
        /// Native delegate for loading an image into a native bitmap.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adLoadBitmapW_fn(IntPtr handle, string fileName, IntPtr pBitmap);
        /// <summary>
        /// Entry point for loading an image into a native bitmap.
        /// </summary>
        [DynamicModuleApi]
        public adLoadBitmapW_fn adLoadBitmapW = null;

        /// <summary>
        /// Native delegate for loading an image into a bitmap constrained to a letterbox area.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adLoadBitmapLetterboxW_fn(IntPtr handle, string fileName, uint maxW, uint maxH, IntPtr pBitmap);
        /// <summary>
        /// Entry point for loading an image into a letterboxed bitmap.
        /// </summary>
        [DynamicModuleApi]
        public adLoadBitmapLetterboxW_fn adLoadBitmapLetterboxW = null;

        // NEW: adLoadBitmapW + нативные (до ресайза) размеры изображения.
        // pNativeWidth/pNativeHeight — указатели на adUInt32 (NULL = не сообщать).
        /// <summary>
        /// Native delegate for loading a bitmap and optionally returning its original dimensions.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adLoadBitmapExW_fn(IntPtr handle, string fileName, IntPtr pBitmap, IntPtr pNativeWidth, IntPtr pNativeHeight);
        /// <summary>
        /// Entry point for loading a bitmap and optionally retrieving its original dimensions.
        /// </summary>
        [DynamicModuleApi]
        public adLoadBitmapExW_fn adLoadBitmapExW = null;

        // NEW: adLoadBitmapLetterboxW + нативные размеры и метрики качества файла
        // (blurring, blockiness — те же алгоритмы, что в классическом пайплайне).
        // Выводные указатели опциональны (NULL = не вычислять).
        /// <summary>
        /// Native delegate for loading a letterboxed bitmap and optionally retrieving original dimensions,
        /// blurring, and blockiness metrics.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public delegate Error adLoadBitmapLetterboxMetricsW_fn(IntPtr handle, string fileName, uint maxW, uint maxH, IntPtr pBitmap,
            IntPtr pNativeWidth, IntPtr pNativeHeight, IntPtr pBlurring, IntPtr pBlockiness);
        /// <summary>
        /// Entry point for loading a letterboxed bitmap with optional image dimensions and quality metrics.
        /// </summary>
        [DynamicModuleApi]
        public adLoadBitmapLetterboxMetricsW_fn adLoadBitmapLetterboxMetricsW = null;
    }
}
