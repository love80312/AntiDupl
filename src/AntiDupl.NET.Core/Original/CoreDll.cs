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
    /// Provides managed declarations and bindings for the AntiDupl native library API.
    /// </summary>
    public class CoreDll : DynamicModule
    {
        /// <summary>
        /// Initializes the native API wrapper and loads AntiDupl.dll.
        /// </summary>
        public CoreDll()
            : base("AntiDupl.dll")
        {
        }

        //-----------API constants:--------------------------------------------

        /// <summary>
        /// Defines the native API constant for false.
        /// </summary>
        public const int FALSE = 0;
        /// <summary>
        /// Defines the native API constant for true.
        /// </summary>
        public const int TRUE = 1;

        /// <summary>
        /// Defines the native API constant for max path.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public const int MAX_PATH = 260;
        /// <summary>
        /// Defines the native API constant for max path ex.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public const int MAX_PATH_EX = 32768;

        //-----------API enumerations------------------------------------------

        /// <summary>
        /// Specifies the path type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum PathType : int
        {
            /// <summary>
            /// Specifies the search value.
            /// </summary>
            Search = 0,
            /// <summary>
            /// Specifies the ignore value.
            /// </summary>
            Ignore = 1,
            /// <summary>
            /// Specifies the valid value.
            /// </summary>
            Valid = 2,
            /// <summary>
            /// Specifies the delete value.
            /// </summary>
            Delete = 3,
        }

        /// <summary>
        /// Specifies the options type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum OptionsType : int
        {
            /// <summary>
            /// Specifies the set default value.
            /// </summary>
            SetDefault = -1,
            /// <summary>
            /// Specifies the search value.
            /// </summary>
            Search = 0,
            /// <summary>
            /// Specifies the compare value.
            /// </summary>
            Compare = 1,
            /// <summary>
            /// Specifies the defect value.
            /// </summary>
            Defect = 2,
            /// <summary>
            /// Specifies the advanced value.
            /// </summary>
            Advanced = 3,
        }

        /// <summary>
        /// Specifies the file type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum FileType : int
        {
            /// <summary>
            /// Specifies the options value.
            /// </summary>
            Options = 0,
            /// <summary>
            /// Specifies the result value.
            /// </summary>
            Result = 1,
            /// <summary>
            /// Specifies the mistake data base value.
            /// </summary>
            MistakeDataBase = 2,
            /// <summary>
            /// Specifies the image data base value.
            /// </summary>
            ImageDataBase = 3,
            /// <summary>
            /// Specifies the temporary value.
            /// </summary>
            Temporary = 4,
        }

        /// <summary>
        /// Specifies the sort type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum SortType : int
        {
            /// <summary>
            /// Specifies the by type value.
            /// </summary>
            ByType = 0,
            /// <summary>
            /// Specifies the by sorted path value.
            /// </summary>
            BySortedPath = 1,
            /// <summary>
            /// Specifies the by sorted name value.
            /// </summary>
            BySortedName = 2,
            /// <summary>
            /// Specifies the by sorted directory value.
            /// </summary>
            BySortedDirectory = 3,
            /// <summary>
            /// Specifies the by sorted size value.
            /// </summary>
            BySortedSize = 4,
            /// <summary>
            /// Specifies the by sorted time value.
            /// </summary>
            BySortedTime = 5,
            /// <summary>
            /// Specifies the by sorted type value.
            /// </summary>
            BySortedType = 6,
            /// <summary>
            /// Specifies the by sorted width value.
            /// </summary>
            BySortedWidth = 7,
            /// <summary>
            /// Specifies the by sorted height value.
            /// </summary>
            BySortedHeight = 8,
            /// <summary>
            /// Specifies the by sorted area value.
            /// </summary>
            BySortedArea = 9,
            /// <summary>
            /// Specifies the by sorted ratio value.
            /// </summary>
            BySortedRatio = 10,
            /// <summary>
            /// Specifies the by sorted blockiness value.
            /// </summary>
            BySortedBlockiness = 11,
            /// <summary>
            /// Specifies the by sorted blurring value.
            /// </summary>
            BySortedBlurring = 12,
            /// <summary>
            /// Specifies the by first path value.
            /// </summary>
            ByFirstPath = 13,
            /// <summary>
            /// Specifies the by first name value.
            /// </summary>
            ByFirstName = 14,
            /// <summary>
            /// Specifies the by first directory value.
            /// </summary>
            ByFirstDirectory = 15,
            /// <summary>
            /// Specifies the by first size value.
            /// </summary>
            ByFirstSize = 16,
            /// <summary>
            /// Specifies the by first time value.
            /// </summary>
            ByFirstTime = 17,
            /// <summary>
            /// Specifies the by first type value.
            /// </summary>
            ByFirstType = 18,
            /// <summary>
            /// Specifies the by first width value.
            /// </summary>
            ByFirstWidth = 19,
            /// <summary>
            /// Specifies the by first height value.
            /// </summary>
            ByFirstHeight = 20,
            /// <summary>
            /// Specifies the by first area value.
            /// </summary>
            ByFirstArea = 21,
            /// <summary>
            /// Specifies the by first ratio value.
            /// </summary>
            ByFirstRatio = 22,
            /// <summary>
            /// Specifies the by first blockiness value.
            /// </summary>
            ByFirstBlockiness = 23,
            /// <summary>
            /// Specifies the by first blurring value.
            /// </summary>
            ByFirstBlurring = 24,
            /// <summary>
            /// Specifies the by second path value.
            /// </summary>
            BySecondPath = 25,
            /// <summary>
            /// Specifies the by second name value.
            /// </summary>
            BySecondName = 26,
            /// <summary>
            /// Specifies the by second directory value.
            /// </summary>
            BySecondDirectory = 27,
            /// <summary>
            /// Specifies the by second size value.
            /// </summary>
            BySecondSize = 28,
            /// <summary>
            /// Specifies the by second time value.
            /// </summary>
            BySecondTime = 29,
            /// <summary>
            /// Specifies the by second type value.
            /// </summary>
            BySecondType = 30,
            /// <summary>
            /// Specifies the by second width value.
            /// </summary>
            BySecondWidth = 31,
            /// <summary>
            /// Specifies the by second height value.
            /// </summary>
            BySecondHeight = 32,
            /// <summary>
            /// Specifies the by second area value.
            /// </summary>
            BySecondArea = 33,
            /// <summary>
            /// Specifies the by second ratio value.
            /// </summary>
            BySecondRatio = 34,
            /// <summary>
            /// Specifies the by second blockiness value.
            /// </summary>
            BySecondBlockiness = 35,
            /// <summary>
            /// Specifies the by second blurring value.
            /// </summary>
            BySecondBlurring = 36,
            /// <summary>
            /// Specifies the by defect value.
            /// </summary>
            ByDefect = 37,
            /// <summary>
            /// Specifies the by difference value.
            /// </summary>
            ByDifference = 38,
            /// <summary>
            /// Specifies the by transform value.
            /// </summary>
            ByTransform = 39,
            /// <summary>
            /// Specifies the by group value.
            /// </summary>
            ByGroup = 40,
            /// <summary>
            /// Specifies the by group size value.
            /// </summary>
            ByGroupSize = 41,
            /// <summary>
            /// Specifies the by hint value.
            /// </summary>
            ByHint = 42,
        }

        /// <summary>
        /// Specifies the global action type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum GlobalActionType : int
        {
            /// <summary>
            /// Specifies the set hint value.
            /// </summary>
            SetHint = 0,
            /// <summary>
            /// Specifies the set group value.
            /// </summary>
            SetGroup = 1,
            /// <summary>
            /// Specifies the refresh value.
            /// </summary>
            Refresh = 2,
            /// <summary>
            /// Specifies the undo value.
            /// </summary>
            Undo = 3,
            /// <summary>
            /// Specifies the redo value.
            /// </summary>
            Redo = 4,
        }

        /// <summary>
        /// Specifies the local action type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum LocalActionType : int //то же что и  enum adLocalActionType : adInt32, также еще в class HotKeyOptions enum Action
        {
            /// <summary>
            /// Specifies the delete defect value.
            /// </summary>
            DeleteDefect = 0,
            /// <summary>
            /// Specifies the delete first value.
            /// </summary>
            DeleteFirst = 1,
            /// <summary>
            /// Specifies the delete second value.
            /// </summary>
            DeleteSecond = 2,
            /// <summary>
            /// Specifies the delete both value.
            /// </summary>
            DeleteBoth = 3,
            /// <summary>
            /// Specifies the rename first to second value.
            /// </summary>
            RenameFirstToSecond = 4,
            /// <summary>
            /// Specifies the rename second to first value.
            /// </summary>
            RenameSecondToFirst = 5,
            /// <summary>
            /// Specifies the rename first like second value.
            /// </summary>
            RenameFirstLikeSecond = 6,
            /// <summary>
            /// Specifies the rename second like first value.
            /// </summary>
            RenameSecondLikeFirst = 7,
            /// <summary>
            /// Specifies the move first to second value.
            /// </summary>
            MoveFirstToSecond = 8,
            /// <summary>
            /// Specifies the move second to first value.
            /// </summary>
            MoveSecondToFirst = 9,
            /// <summary>
            /// Specifies the move and rename first to second value.
            /// </summary>
            MoveAndRenameFirstToSecond = 10,
            /// <summary>
            /// Specifies the move and rename second to first value.
            /// </summary>
            MoveAndRenameSecondToFirst = 11,
            /// <summary>
            /// Specifies the perform hint value.
            /// </summary>
            PerformHint = 12,
            /// <summary>
            /// Specifies the mistake value.
            /// </summary>
            Mistake = 13,
        }

        /// <summary>
        /// Specifies the action enable type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum ActionEnableType : int
        {
            /// <summary>
            /// Specifies the any value.
            /// </summary>
            Any = 0,
            /// <summary>
            /// Specifies the defect value.
            /// </summary>
            Defect = 1,
            /// <summary>
            /// Specifies the dupl pair value.
            /// </summary>
            DuplPair = 2,
            /// <summary>
            /// Specifies the perform hint value.
            /// </summary>
            PerformHint = 3,
            /// <summary>
            /// Specifies the undo value.
            /// </summary>
            Undo = 4,
            /// <summary>
            /// Specifies the redo value.
            /// </summary>
            Redo = 5,
        }

        /// <summary>
        /// Specifies the target type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum TargetType : int
        {
            /// <summary>
            /// Specifies the current value.
            /// </summary>
            Current = 0,
            /// <summary>
            /// Specifies the selected value.
            /// </summary>
            Selected = 1,
        }

        /// <summary>
        /// Specifies the rename current type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum RenameCurrentType : int
        {
            /// <summary>
            /// Specifies the first value.
            /// </summary>
            First = 0,
            /// <summary>
            /// Specifies the second value.
            /// </summary>
            Second = 1,
        }

        /// <summary>
        /// Specifies the state type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum StateType : int
        {
            /// <summary>
            /// Specifies the none value.
            /// </summary>
            None = 0,
            /// <summary>
            /// Specifies the work value.
            /// </summary>
            Work = 1,
            /// <summary>
            /// Specifies the wait value.
            /// </summary>
            Wait = 2,
            /// <summary>
            /// Specifies the stop value.
            /// </summary>
            Stop = 3,
        }

        /// <summary>
        /// Specifies the result type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum ResultType : int
        {
            /// <summary>
            /// Specifies the none value.
            /// </summary>
            None = 0,
            /// <summary>
            /// Specifies the defect image value.
            /// </summary>
            DefectImage = 1,
            /// <summary>
            /// Specifies the dupl image pair value.
            /// </summary>
            DuplImagePair = 2,
        }

        /// <summary>
        /// Specifies the image type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum ImageType : int
        {
            /// <summary>
            /// Specifies the none value.
            /// </summary>
            None = 0,
            /// <summary>
            /// Specifies the bmp value.
            /// </summary>
            Bmp = 1,
            /// <summary>
            /// Specifies the gif value.
            /// </summary>
            Gif = 2,
            /// <summary>
            /// Specifies the jpeg value.
            /// </summary>
            Jpeg = 3,
            /// <summary>
            /// Specifies the png value.
            /// </summary>
            Png = 4,
            /// <summary>
            /// Specifies the tiff value.
            /// </summary>
            Tiff = 5,
            /// <summary>
            /// Specifies the emf value.
            /// </summary>
            Emf = 6,
            /// <summary>
            /// Specifies the wmf value.
            /// </summary>
            Wmf = 7,
            /// <summary>
            /// Specifies the exif value.
            /// </summary>
            Exif = 8,
            /// <summary>
            /// Specifies the icon value.
            /// </summary>
            Icon = 9,
            /// <summary>
            /// Specifies the jp2 value.
            /// </summary>
            Jp2 = 10,
            /// <summary>
            /// Specifies the psd value.
            /// </summary>
            Psd = 11,
            /// <summary>
            /// Specifies the dds value.
            /// </summary>
            Dds = 12,
            /// <summary>
            /// Specifies the tga value.
            /// </summary>
            Tga = 13,
            /// <summary>
            /// Specifies the webp value.
            /// </summary>
            Webp = 14,
            /// <summary>
            /// Specifies the heif value.
            /// </summary>
            Heif = 15,
            /// <summary>
            /// Specifies the avif value.
            /// </summary>
            Avif = 16,
            /// <summary>
            /// Specifies the jxl value.
            /// </summary>
            Jxl = 17,
        }

        /// <summary>
        /// Specifies the defect type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum DefectType : int
        {
            /// <summary>
            /// Specifies the none value.
            /// </summary>
            None = 0,
            /// <summary>
            /// Specifies the unknown value.
            /// </summary>
            Unknown = 1,
            /// <summary>
            /// Specifies the jpeg end marker is absent value.
            /// </summary>
            JpegEndMarkerIsAbsent = 2,
            /// <summary>
            /// Specifies the blockiness value.
            /// </summary>
            Blockiness = 3,
            /// <summary>
            /// Specifies the blurring value.
            /// </summary>
            Blurring = 4,
        }

        /// <summary>
        /// Specifies the transform type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum TransformType : int
        {
            /// <summary>
            /// Specifies the turn 0 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            Turn_0 = 0,
            /// <summary>
            /// Specifies the turn 90 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            Turn_90 = 1,
            /// <summary>
            /// Specifies the turn 180 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            Turn_180 = 2,
            /// <summary>
            /// Specifies the turn 270 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            Turn_270 = 3,
            /// <summary>
            /// Specifies the mirror turn 0 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            MirrorTurn_0 = 4,
            /// <summary>
            /// Specifies the mirror turn 90 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            MirrorTurn_90 = 5,
            /// <summary>
            /// Specifies the mirror turn 180 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            MirrorTurn_180 = 6,
            /// <summary>
            /// Specifies the mirror turn 270 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
            MirrorTurn_270 = 7,
        }

        /// <summary>
        /// Specifies the hint type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum HintType : int
        {
            /// <summary>
            /// Specifies the none value.
            /// </summary>
            None = 0,
            /// <summary>
            /// Specifies the delete first value.
            /// </summary>
            DeleteFirst = 1,
            /// <summary>
            /// Specifies the delete second value.
            /// </summary>
            DeleteSecond = 2,
            /// <summary>
            /// Specifies the rename first to second value.
            /// </summary>
            RenameFirstToSecond = 3,
            /// <summary>
            /// Specifies the rename second to first value.
            /// </summary>
            RenameSecondToFirst = 4,
        }

        /// <summary>
        /// Specifies the pixel format type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum PixelFormatType : int
        {
            /// <summary>
            /// Specifies the none value.
            /// </summary>
            None = 0,
            /// <summary>
            /// Specifies the argb32 value.
            /// </summary>
            Argb32 = 1,
        }

        /// <summary>
        /// Specifies the thread type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum ThreadType : int
        {
            /// <summary>
            /// Specifies the main value.
            /// </summary>
            Main = 0,
            /// <summary>
            /// Specifies the collect value.
            /// </summary>
            Collect = 1,
            /// <summary>
            /// Specifies the compare value.
            /// </summary>
            Compare = 2,
        }

        /// <summary>
        /// Specifies the version type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum VersionType : int
        {
            /// <summary>
            /// Specifies the anti dupl value.
            /// </summary>
            AntiDupl = 0,
            /// <summary>
            /// Specifies the simd value.
            /// </summary>
            Simd = 1,
            /// <summary>
            /// Specifies the open jpeg value.
            /// </summary>
            OpenJpeg = 2,
            /// <summary>
            /// Specifies the webp value.
            /// </summary>
            Webp = 3,
            /// <summary>
            /// Specifies the turbo jpeg value.
            /// </summary>
            TurboJpeg = 4,
            /// <summary>
            /// Specifies the heif value.
            /// </summary>
            Heif = 5,
            /// <summary>
            /// Specifies the avif value.
            /// </summary>
            Avif = 6,
            /// <summary>
            /// Specifies the jxl value.
            /// </summary>
            Jxl = 7,
        }

        /// <summary>
        /// Specifies the selection type values used by the native API.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public enum SelectionType : int
        {
            /// <summary>
            /// Specifies the select current value.
            /// </summary>
            SelectCurrent = 0,
            /// <summary>
            /// Specifies the unselect current value.
            /// </summary>
            UnselectCurrent = 1,
            /// <summary>
            /// Specifies the select all value.
            /// </summary>
            SelectAll = 2,
            /// <summary>
            /// Specifies the unselect all value.
            /// </summary>
            UnselectAll = 3,
            /// <summary>
            /// Specifies the select all but this value.
            /// </summary>
            SelectAllButThis = 4,
        }

        //-----------API structures--------------------------------------------

        /// <summary>
        /// Represents the native ad search options data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adSearchOptions
        {
            /// <summary>
            /// Stores the system value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int system;
            /// <summary>
            /// Stores the hidden value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int hidden;
            /// <summary>
            /// Stores the jpeg value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int JPEG;
            /// <summary>
            /// Stores the bmp value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int BMP;
            /// <summary>
            /// Stores the gif value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int GIF;
            /// <summary>
            /// Stores the png value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int PNG;
            /// <summary>
            /// Stores the tiff value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int TIFF;
            /// <summary>
            /// Stores the emf value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int EMF;
            /// <summary>
            /// Stores the wmf value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int WMF;
            /// <summary>
            /// Stores the exif value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int EXIF;
            /// <summary>
            /// Stores the icon value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int ICON;
            /// <summary>
            /// Stores the jp2 value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int JP2;
            /// <summary>
            /// Stores the psd value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int PSD;
            /// <summary>
            /// Stores the dds value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int DDS;
            /// <summary>
            /// Stores the tga value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int TGA;
            /// <summary>
            /// Stores the webp value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int WEBP;
            /// <summary>
            /// Stores the heif value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int HEIF;
            /// <summary>
            /// Stores the avif value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int AVIF;
            /// <summary>
            /// Stores the jxl value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int JXL;
        }

        /// <summary>
        /// Represents the native ad compare options data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adCompareOptions
        {
            /// <summary>
            /// Stores the check on equality value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int checkOnEquality;
            /// <summary>
            /// Stores the transformed image value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int transformedImage;
            /// <summary>
            /// Stores the shifted image value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int shiftedImage;
            /// <summary>
            /// Stores the size control value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int sizeControl;
            /// <summary>
            /// Stores the type control value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int typeControl;
            /// <summary>
            /// Stores the ratio control value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int ratioControl;
            /// <summary>
            /// Stores the threshold difference value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public double thresholdDifference;
            /// <summary>
            /// Stores the minimal image size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int minimalImageSize;
            /// <summary>
            /// Stores the maximal image size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int maximalImageSize;
            /// <summary>
            /// Stores the compare inside one folder value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int compareInsideOneFolder;
            /// <summary>
            /// Stores the compare inside one search path value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int compareInsideOneSearchPath;
            /// <summary>
            /// Stores the algorithm comparing value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public AlgorithmComparing algorithmComparing;
            /// <summary>
            /// Stores the skip hardlinks value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int skipHardlinks;

            // Must match the final field of native adCompareOptions in AntiDupl.h.
            /// <summary>
            /// Stores the compare same file name value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int compareSameFileName;
        }

        /// <summary>
        /// Represents the native ad defect options data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adDefectOptions
        {
            /// <summary>
            /// Stores the check on defect value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int checkOnDefect;
            /// <summary>
            /// Stores the check on blockiness value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int checkOnBlockiness;
            /// <summary>
            /// Stores the blockiness threshold value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int blockinessThreshold;
            /// <summary>
            /// Stores the check on blockiness only not jpeg value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int checkOnBlockinessOnlyNotJpeg;
            /// <summary>
            /// Stores the check on blurring value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int checkOnBlurring;
            /// <summary>
            /// Stores the blurring threshold value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int blurringThreshold;
        }

        /// <summary>
        /// Represents the native ad advanced options data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adAdvancedOptions
        {
            /// <summary>
            /// Stores the delete to recycle bin value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int deleteToRecycleBin;
            /// <summary>
            /// Stores the mistake data base value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int mistakeDataBase;
            /// <summary>
            /// Stores the ratio resolution value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int ratioResolution;
            /// <summary>
            /// Stores the compare thread count value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int compareThreadCount;
            /// <summary>
            /// Stores the collect thread count value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int collectThreadCount;
            /// <summary>
            /// Stores the reduced image size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int reducedImageSize;
            /// <summary>
            /// Stores the undo queue size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int undoQueueSize;
            /// <summary>
            /// Stores the result count max value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int resultCountMax;
            /// <summary>
            /// Stores the ignore frame width value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int ignoreFrameWidth;
            /// <summary>
            /// Stores the use lib jpeg turbo value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int useLibJpegTurbo;
        }

        /// <summary>
        /// Represents the native ad statistic data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adStatistic
        {
            /// <summary>
            /// Stores the scaned folder number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr scanedFolderNumber;
            /// <summary>
            /// Stores the searched image number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr searchedImageNumber;
            /// <summary>
            /// Stores the searched image size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ulong searchedImageSize;
            /// <summary>
            /// Stores the collected image number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr collectedImageNumber;
            /// <summary>
            /// Stores the compared image number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr comparedImageNumber;
            /// <summary>
            /// Stores the collect thread count value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr collectThreadCount;
            /// <summary>
            /// Stores the compare thread count value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr compareThreadCount;
            /// <summary>
            /// Stores the defect image number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr defectImageNumber;
            /// <summary>
            /// Stores the dupl image pair number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr duplImagePairNumber;
            /// <summary>
            /// Stores the renamed image number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr renamedImageNumber;
            /// <summary>
            /// Stores the deleted image number value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr deletedImageNumber;
            /// <summary>
            /// Stores the deleted image size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ulong deletedImageSize;
        };

        /// <summary>
        /// Represents the native ad status w data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adStatusW
        {
            /// <summary>
            /// Stores the state value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public StateType state;
            /// <summary>
            /// Stores the path value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string path;
            /// <summary>
            /// Stores the current value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr current;
            /// <summary>
            /// Stores the total value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public UIntPtr total;
        }

        /// <summary>
        /// Defines the native API constant for max exif size.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public const int MAX_EXIF_SIZE = 260;
        // Она же class TImageExif decimal в dll
        /// <summary>
        /// Represents the native ad image exif w data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adImageExifW
        {
            /// <summary>
            /// Stores the is empty value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int isEmpty;
            /// <summary>
            /// Stores the image description value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string imageDescription;
            /// <summary>
            /// Stores the equip make value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string equipMake;
            /// <summary>
            /// Stores the equip model value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string equipModel;
            /// <summary>
            /// Stores the software used value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string softwareUsed;
            /// <summary>
            /// Stores the date time value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string dateTime;
            /// <summary>
            /// Stores the artist value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string artist;
            /// <summary>
            /// Stores the user comment value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_EXIF_SIZE)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string userComment;
        }

        // Она же структура TImageInfo в dll.
        /// <summary>
        /// Represents the native ad image info w data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adImageInfoW
        {
            /// <summary>
            /// Stores the id value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public IntPtr id;
            /// <summary>
            /// Stores the path value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string path;
            /// <summary>
            /// Stores the size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ulong size;
            /// <summary>
            /// Stores the time value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ulong time;
            /// <summary>
            /// Stores the hash value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public uint hash;
            /// <summary>
            /// Stores the type value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ImageType type;
            /// <summary>
            /// Stores the width value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public uint width;
            /// <summary>
            /// Stores the height value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public uint height;
            /// <summary>
            /// Stores the blockiness value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public double blockiness;
            /// <summary>
            /// Stores the blurring value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public double blurring;
            /// <summary>
            /// Stores the exif info value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public adImageExifW exifInfo;
            /// <summary>
            /// Stores the jpeg peaks value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public uint jpegPeaks;
        }

        /// <summary>
        /// Represents the ad result w type.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        public class adResultW
        {
            /// <summary>
            /// Stores the type value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ResultType type;
            /// <summary>
            /// Stores the first value.
            /// </summary>
            [MarshalAs(UnmanagedType.Struct)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public adImageInfoW first;
            /// <summary>
            /// Stores the second value.
            /// </summary>
            [MarshalAs(UnmanagedType.Struct)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public adImageInfoW second;
            /// <summary>
            /// Stores the defect value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public DefectType defect;
            /// <summary>
            /// Stores the difference value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public double difference;
            /// <summary>
            /// Stores the transform value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public TransformType transform;
            /// <summary>
            /// Stores the group value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public IntPtr group;
            /// <summary>
            /// Stores the group size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public IntPtr groupSize;
            /// <summary>
            /// Stores the hint value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public HintType hint;
        }

        /// <summary>
        /// Represents the native ad group data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adGroup
        {
            /// <summary>
            /// Stores the id value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public IntPtr id;
            /// <summary>
            /// Stores the size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public IntPtr size;
        }

        /// <summary>
        /// Represents the native ad bitmap data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adBitmap
        {
            /// <summary>
            /// Stores the width value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public uint width;
            /// <summary>
            /// Stores the height value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public uint height;
            /// <summary>
            /// Stores the stride value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int stride;
            /// <summary>
            /// Stores the format value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public PixelFormatType format;
            /// <summary>
            /// Stores the data value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public IntPtr data;
        }

        // NEW: candidate descriptor returned by the scan-only export adScanCandidatesW.
        // ВНИМАНИЕ: использовать ТОЛЬКО как справочник нативного макета.
        // В массивах (adCandidateInfoW[]) CLR кладёт поля string по ссылке (шаг 24 байта
        // вместо 65552), и записи ядра выйдут за пределы массива (AV).
        // CoreLib.ScanCandidates работает с сырым char[]-буфером (как GetPath/SetPath).
        /// <summary>
        /// Represents the native ad candidate info w data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adCandidateInfoW
        {
            /// <summary>
            /// Stores the path value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string path;
            /// <summary>
            /// Stores the size value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ulong size;
            /// <summary>
            /// Stores the time value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public ulong time;
        }

        /// <summary>
        /// Represents the native ad path with sub folder w data structure for interoperation with AntiDupl.dll.
        /// </summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "This value type is a native interop record; value equality is not used and adding it would not represent native semantics.")]
        public struct adPathWithSubFolderW
        {
            /// <summary>
            /// Stores the path value.
            /// </summary>
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = MAX_PATH_EX)]
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public string path;
            /// <summary>
            /// Stores the enable sub folder value.
            /// </summary>
            [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
            public int enableSubFolder;
        }

        //-------------------API functions:------------------------------------

        /// <summary>
        /// Represents the managed function signature for the native adVersionGet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adVersionGet_fn(VersionType versionType, IntPtr pVersion, IntPtr pVersionSize);
        /// <summary>
        /// Gets the delegate bound to the native adVersionGet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adVersionGet_fn adVersionGet = null;

        /// <summary>
        /// Represents the managed function signature for the native adCreate API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate IntPtr adCreate_fn(string userPath);
        /// <summary>
        /// Gets the delegate bound to the native adCreateW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adCreate_fn adCreateW = null;

        /// <summary>
        /// Represents the managed function signature for the native adRelease API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adRelease_fn(IntPtr handle);
        /// <summary>
        /// Gets the delegate bound to the native adRelease API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adRelease_fn adRelease = null;

        /// <summary>
        /// Represents the managed function signature for the native adStop API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adStop_fn(IntPtr handle);
        /// <summary>
        /// Gets the delegate bound to the native adStop API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adStop_fn adStop = null;

        /// <summary>
        /// Represents the managed function signature for the native adSearch API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adSearch_fn(IntPtr handle);
        /// <summary>
        /// Gets the delegate bound to the native adSearch API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adSearch_fn adSearch = null;

        /// <summary>
        /// Represents the managed function signature for the native adScanCandidatesW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adScanCandidatesW_fn(IntPtr handle, IntPtr pCandidates, IntPtr pCandidateSize);
        /// <summary>
        /// Gets the delegate bound to the native adScanCandidatesW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adScanCandidatesW_fn adScanCandidatesW = null;

        /// <summary>
        /// Represents the managed function signature for the native adLoadW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adLoadW_fn(IntPtr handle, FileType fileType, string fileName, int check);
        /// <summary>
        /// Gets the delegate bound to the native adLoadW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adLoadW_fn adLoadW = null;

        /// <summary>
        /// Represents the managed function signature for the native adSaveW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adSaveW_fn(IntPtr handle, FileType fileType, string fileName);
        /// <summary>
        /// Gets the delegate bound to the native adSaveW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adSaveW_fn adSaveW = null;

        /// <summary>
        /// Represents the managed function signature for the native adClear API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adClear_fn(IntPtr handle, FileType fileType);
        /// <summary>
        /// Gets the delegate bound to the native adClear API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adClear_fn adClear = null;

        /// <summary>
        /// Represents the managed function signature for the native adOptionsGet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adOptionsGet_fn(IntPtr handle, OptionsType optionsType, IntPtr pOptions);
        /// <summary>
        /// Gets the delegate bound to the native adOptionsGet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adOptionsGet_fn adOptionsGet = null;

        /// <summary>
        /// Represents the managed function signature for the native adOptionsSet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adOptionsSet_fn(IntPtr handle, OptionsType optionsType, IntPtr pOptions);
        /// <summary>
        /// Gets the delegate bound to the native adOptionsSet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adOptionsSet_fn adOptionsSet = null;

        /// <summary>
        /// Represents the managed function signature for the native adPathWithSubFolderSetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adPathWithSubFolderSetW_fn(IntPtr handle, PathType pathType, IntPtr pPaths, IntPtr pathSize);
        /// <summary>
        /// Gets the delegate bound to the native adPathWithSubFolderSetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adPathWithSubFolderSetW_fn adPathWithSubFolderSetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adPathGetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adPathGetW_fn(IntPtr handle, PathType pathType, IntPtr pPath, IntPtr pPathSize);
        /// <summary>
        /// Gets the delegate bound to the native adPathGetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adPathGetW_fn adPathGetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adPathSetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adPathSetW_fn(IntPtr handle, PathType pathType, IntPtr pPath, IntPtr pathSize);
        /// <summary>
        /// Gets the delegate bound to the native adPathSetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adPathSetW_fn adPathSetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adIgnoreFilenameFilterSetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adIgnoreFilenameFilterSetW_fn(IntPtr handle, string filter);
        /// <summary>
        /// Gets the delegate bound to the native adIgnoreFilenameFilterSetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adIgnoreFilenameFilterSetW_fn adIgnoreFilenameFilterSetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adIgnoreFilenameFilterGetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adIgnoreFilenameFilterGetW_fn(IntPtr handle, IntPtr pFilter, IntPtr bufferSize, IntPtr pFilterSize);
        /// <summary>
        /// Gets the delegate bound to the native adIgnoreFilenameFilterGetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adIgnoreFilenameFilterGetW_fn adIgnoreFilenameFilterGetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adStatisticGet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adStatisticGet_fn(IntPtr handle, IntPtr pStatistic);
        /// <summary>
        /// Gets the delegate bound to the native adStatisticGet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adStatisticGet_fn adStatisticGet = null;

        /// <summary>
        /// Represents the managed function signature for the native adStatusGetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adStatusGetW_fn(IntPtr handle, ThreadType threadType, IntPtr threadId, IntPtr pStatusW);
        /// <summary>
        /// Gets the delegate bound to the native adStatusGetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adStatusGetW_fn adStatusGetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adResultSort API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adResultSort_fn(IntPtr handle, SortType sortType, int increasing);
        /// <summary>
        /// Gets the delegate bound to the native adResultSort API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adResultSort_fn adResultSort = null;

        /// <summary>
        /// Represents the managed function signature for the native adResultApply API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adResultApply_fn(IntPtr handle, GlobalActionType globalActionType);
        /// <summary>
        /// Gets the delegate bound to the native adResultApply API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adResultApply_fn adResultApply = null;

        /// <summary>
        /// Represents the managed function signature for the native adResultApplyTo API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adResultApplyTo_fn(IntPtr handle, LocalActionType localActionType, TargetType targetType);
        /// <summary>
        /// Gets the delegate bound to the native adResultApplyTo API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adResultApplyTo_fn adResultApplyTo = null;

        /// <summary>
        /// Represents the managed function signature for the native adCanApply API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adCanApply_fn(IntPtr handle, ActionEnableType actionEnableType, IntPtr pEnable);
        /// <summary>
        /// Gets the delegate bound to the native adCanApply API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adCanApply_fn adCanApply = null;

        /// <summary>
        /// Represents the managed function signature for the native adRenameCurrentW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adRenameCurrentW_fn(IntPtr handle, RenameCurrentType renameCurrentType, string newFileName);
        /// <summary>
        /// Gets the delegate bound to the native adRenameCurrentW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adRenameCurrentW_fn adRenameCurrentW = null;

        /// <summary>
        /// Represents the managed function signature for the native adMoveCurrentGroupW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adMoveCurrentGroupW_fn(IntPtr handle, string directory);
        /// <summary>
        /// Gets the delegate bound to the native adMoveCurrentGroupW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adMoveCurrentGroupW_fn adMoveCurrentGroupW = null;

        /// <summary>
        /// Represents the managed function signature for the native adRenameCurrentGroupAsW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adRenameCurrentGroupAsW_fn(IntPtr handle, string fileName);
        /// <summary>
        /// Gets the delegate bound to the native adRenameCurrentGroupAsW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adRenameCurrentGroupAsW_fn adRenameCurrentGroupAsW = null;

        /// <summary>
        /// Represents the managed function signature for the native adResultGetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adResultGetW_fn(IntPtr handle, IntPtr pStartFrom, IntPtr pResult, IntPtr pResultSize);
        /// <summary>
        /// Gets the delegate bound to the native adResultGetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adResultGetW_fn adResultGetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adSelectionSet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adSelectionSet_fn(IntPtr handle, IntPtr pStartFrom, UIntPtr size, int value);
        /// <summary>
        /// Gets the delegate bound to the native adSelectionSet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adSelectionSet_fn adSelectionSet = null;

        /// <summary>
        /// Represents the managed function signature for the native adSelectionGet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adSelectionGet_fn(IntPtr handle, IntPtr pStartFrom, IntPtr pSelection, IntPtr pSelectionSize);
        /// <summary>
        /// Gets the delegate bound to the native adSelectionGet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adSelectionGet_fn adSelectionGet = null;

        /// <summary>
        /// Represents the managed function signature for the native adCurrentSet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adCurrentSet_fn(IntPtr handle, IntPtr index);
        /// <summary>
        /// Gets the delegate bound to the native adCurrentSet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adCurrentSet_fn adCurrentSet = null;

        /// <summary>
        /// Represents the managed function signature for the native adCurrentGet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adCurrentGet_fn(IntPtr handle, IntPtr pIndex);
        /// <summary>
        /// Gets the delegate bound to the native adCurrentGet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adCurrentGet_fn adCurrentGet = null;

        /// <summary>
        /// Represents the managed function signature for the native adGroupGet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adGroupGet_fn(IntPtr handle, IntPtr pStartFrom, IntPtr pGroup, IntPtr pGroupSize);
        /// <summary>
        /// Gets the delegate bound to the native adGroupGet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adGroupGet_fn adGroupGet = null;

        /// <summary>
        /// Represents the managed function signature for the native adImageInfoGetW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adImageInfoGetW_fn(IntPtr handle, IntPtr groupId, IntPtr pStartFrom, IntPtr pImageInfo, IntPtr pImageInfoSize);
        /// <summary>
        /// Gets the delegate bound to the native adImageInfoGetW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adImageInfoGetW_fn adImageInfoGetW = null;

        /// <summary>
        /// Represents the managed function signature for the native adImageInfoSelectionSet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adImageInfoSelectionSet_fn(IntPtr handle, IntPtr groupId, IntPtr index, SelectionType selectionType);
        /// <summary>
        /// Gets the delegate bound to the native adImageInfoSelectionSet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adImageInfoSelectionSet_fn adImageInfoSelectionSet = null;

        /// <summary>
        /// Represents the managed function signature for the native adImageInfoSelectionGet API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adImageInfoSelectionGet_fn(IntPtr handle, IntPtr groupId, IntPtr pStartFrom, IntPtr pSelection, IntPtr pSelectionSize);
        /// <summary>
        /// Gets the delegate bound to the native adImageInfoSelectionGet API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adImageInfoSelectionGet_fn adImageInfoSelectionGet = null;

        /// <summary>
        /// Represents the managed function signature for the native adImageInfoRenameW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adImageInfoRenameW_fn(IntPtr handle, IntPtr groupId, IntPtr index, string newFileName);
        /// <summary>
        /// Gets the delegate bound to the native adImageInfoRenameW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adImageInfoRenameW_fn adImageInfoRenameW = null;

        /// <summary>
        /// Represents the managed function signature for the native adLoadBitmapW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adLoadBitmapW_fn(IntPtr handle, string fileName, IntPtr pBitmap);
        /// <summary>
        /// Gets the delegate bound to the native adLoadBitmapW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adLoadBitmapW_fn adLoadBitmapW = null;

        /// <summary>
        /// Represents the managed function signature for the native adLoadBitmapLetterboxW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adLoadBitmapLetterboxW_fn(IntPtr handle, string fileName, uint maxW, uint maxH, IntPtr pBitmap);
        /// <summary>
        /// Gets the delegate bound to the native adLoadBitmapLetterboxW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adLoadBitmapLetterboxW_fn adLoadBitmapLetterboxW = null;

        // NEW: adLoadBitmapW + нативные (до ресайза) размеры изображения.
        // pNativeWidth/pNativeHeight — указатели на adUInt32 (NULL = не сообщать).
        /// <summary>
        /// Represents the managed function signature for the native adLoadBitmapExW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adLoadBitmapExW_fn(IntPtr handle, string fileName, IntPtr pBitmap, IntPtr pNativeWidth, IntPtr pNativeHeight);
        /// <summary>
        /// Gets the delegate bound to the native adLoadBitmapExW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adLoadBitmapExW_fn adLoadBitmapExW = null;

        // NEW: adLoadBitmapLetterboxW + нативные размеры и метрики качества файла
        // (blurring, blockiness — те же алгоритмы, что в классическом пайплайне).
        // Выводные указатели опциональны (NULL = не вычислять).
        /// <summary>
        /// Represents the managed function signature for the native adLoadBitmapLetterboxMetricsW API entry point.
        /// </summary>
        [UnmanagedFunctionPointer(CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "These nested declarations are the public, namespaced managed representation of the native AntiDupl API.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public delegate Error adLoadBitmapLetterboxMetricsW_fn(IntPtr handle, string fileName, uint maxW, uint maxH, IntPtr pBitmap,
            IntPtr pNativeWidth, IntPtr pNativeHeight, IntPtr pBlurring, IntPtr pBlockiness);
        /// <summary>
        /// Gets the delegate bound to the native adLoadBitmapLetterboxMetricsW API entry point.
        /// </summary>
        [DynamicModuleApi]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Public fields mirror the native DLL ABI and preserve the established managed binding contract.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1707:IdentifiersShouldNotContainUnderscores", Justification = "Names with underscores mirror the native AntiDupl C API and must remain stable for interop and existing callers.")]
        public adLoadBitmapLetterboxMetricsW_fn adLoadBitmapLetterboxMetricsW = null;
    }
}
