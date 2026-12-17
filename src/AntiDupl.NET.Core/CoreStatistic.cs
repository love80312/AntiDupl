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
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the core statistic type.
    /// </summary>
    public class CoreStatistic
    {
        /// <summary>
        /// Stores the number of folders scanned by the engine.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint scanedFolderNumber;
        /// <summary>
        /// Stores the number of image files found during the search.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint searchedImageNumber;
        /// <summary>
        /// Stores the total size of image files found during the search, in bytes.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public UInt64 searchedImageSize;
        /// <summary>
        /// Stores the number of images loaded for comparison.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint collectedImageNumber;
        /// <summary>
        /// Stores the number of images processed by comparison.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint comparedImageNumber;
        /// <summary>
        /// Stores the number of collection threads reported by the engine.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint collectThreadCount;
        /// <summary>
        /// Stores the number of comparison threads reported by the engine.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint compareThreadCount;
        /// <summary>
        /// Stores the number of defective images found.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint defectImageNumber;
        /// <summary>
        /// Stores the number of duplicate image pairs found.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint duplImagePairNumber;
        /// <summary>
        /// Stores the number of images renamed by an operation.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint renamedImageNumber;
        /// <summary>
        /// Stores the number of images deleted by an operation.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint deletedImageNumber;
        /// <summary>
        /// Stores the total size of deleted images, in bytes.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public UInt64 deletedImageSize;
        
        /// <summary>
        /// Contains aggregate search, comparison, defect, and file-operation statistics.
        /// </summary>
        private static uint ToDisplayCount(UIntPtr value)
        {
            ulong count = value.ToUInt64();
            return count > uint.MaxValue ? uint.MaxValue : (uint)count;
        }

        /// <summary>
        /// Contains aggregate search, comparison, defect, and file-operation statistics.
        /// Counts are saturated because this legacy public API exposes UInt32 fields while
        /// the native engine uses size_t, which is 64-bit in the supported x64 build.
        /// </summary>
        public CoreStatistic(ref CoreDll.adStatistic statistic)
        {
            scanedFolderNumber = ToDisplayCount(statistic.scanedFolderNumber);
            searchedImageNumber = ToDisplayCount(statistic.searchedImageNumber);
            searchedImageSize = statistic.searchedImageSize;
            collectedImageNumber = ToDisplayCount(statistic.collectedImageNumber);
            comparedImageNumber = ToDisplayCount(statistic.comparedImageNumber);
            collectThreadCount = ToDisplayCount(statistic.collectThreadCount);
            compareThreadCount = ToDisplayCount(statistic.compareThreadCount);
            defectImageNumber = ToDisplayCount(statistic.defectImageNumber);
            duplImagePairNumber = ToDisplayCount(statistic.duplImagePairNumber);
            renamedImageNumber = ToDisplayCount(statistic.renamedImageNumber);
            deletedImageNumber = ToDisplayCount(statistic.deletedImageNumber);
            deletedImageSize = statistic.deletedImageSize;
        }
    }
}
