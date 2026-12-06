
﻿/*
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
    /// Contains counters and file-size totals reported by the native AntiDupl core.
    /// </summary>
    public class CoreStatistic
    {
        /// <summary>
        /// Gets the number of folders scanned by the core.
        /// </summary>
        public uint scanedFolderNumber;

        /// <summary>
        /// Gets the number of image files found during searching.
        /// </summary>
        public uint searchedImageNumber;

        /// <summary>
        /// Gets the total size in bytes of the searched image files.
        /// </summary>
        public UInt64 searchedImageSize;

        /// <summary>
        /// Gets the number of images whose metadata has been collected.
        /// </summary>
        public uint collectedImageNumber;

        /// <summary>
        /// Gets the number of image comparisons performed.
        /// </summary>
        public uint comparedImageNumber;

        /// <summary>
        /// Gets the number of threads used for image collection.
        /// </summary>
        public uint collectThreadCount;

        /// <summary>
        /// Gets the number of threads used for image comparison.
        /// </summary>
        public uint compareThreadCount;

        /// <summary>
        /// Gets the number of defective images detected.
        /// </summary>
        public uint defectImageNumber;

        /// <summary>
        /// Gets the number of duplicate image pairs detected.
        /// </summary>
        public uint duplImagePairNumber;

        /// <summary>
        /// Gets the number of image files renamed by the core.
        /// </summary>
        public uint renamedImageNumber;

        /// <summary>
        /// Gets the number of image files deleted by the core.
        /// </summary>
        public uint deletedImageNumber;

        /// <summary>
        /// Gets the total size in bytes of the deleted image files.
        /// </summary>
        public UInt64 deletedImageSize;

        /// <summary>
        /// Initializes the managed statistics from a native statistics structure.
        /// </summary>
        /// <param name="statistic">The native statistics structure to convert.</param>
        public CoreStatistic(ref CoreDll.adStatistic statistic)
        {
            scanedFolderNumber = statistic.scanedFolderNumber.ToUInt32();
            searchedImageNumber = statistic.searchedImageNumber.ToUInt32();
            searchedImageSize = statistic.searchedImageSize;
            collectedImageNumber = statistic.collectedImageNumber.ToUInt32();
            comparedImageNumber = statistic.comparedImageNumber.ToUInt32();
            collectThreadCount = statistic.collectThreadCount.ToUInt32();
            compareThreadCount = statistic.compareThreadCount.ToUInt32();
            defectImageNumber = statistic.defectImageNumber.ToUInt32();
            duplImagePairNumber = statistic.duplImagePairNumber.ToUInt32();
            renamedImageNumber = statistic.renamedImageNumber.ToUInt32();
            deletedImageNumber = statistic.deletedImageNumber.ToUInt32();
            deletedImageSize = statistic.deletedImageSize;
        }
    }
}
