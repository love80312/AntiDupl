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
using System.ComponentModel;
using System.Runtime.CompilerServices;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Contains advanced options for AntiDupl core processing.
    /// </summary>
    public class CoreAdvancedOptions : INotifyPropertyChanged
    {
        /// <summary>
        /// Specifies whether deleted files are moved to the Recycle Bin.
        /// </summary>
        public bool deleteToRecycleBin;

        /// <summary>
        /// Specifies whether the mistake database is enabled.
        /// </summary>
        public bool mistakeDataBase;

        /// <summary>
        /// Specifies the precision used for image width-to-height ratio comparisons.
        /// </summary>
        public int ratioResolution;

        /// <summary>
        /// Specifies the number of threads used to compare images.
        /// </summary>
        public int compareThreadCount;

        /// <summary>
        /// Specifies the number of threads used to collect image data.
        /// </summary>
        public int collectThreadCount;

        /// <summary>
        /// Specifies the reduced image dimension used during image processing.
        /// </summary>
        public int reducedImageSize;

        /// <summary>
        /// Specifies the maximum number of operations retained in the undo queue.
        /// </summary>
        public int undoQueueSize;

        /// <summary>
        /// Specifies the maximum number of comparison results retained by the core.
        /// </summary>
        public int resultCountMax;

        /// <summary>
        /// Specifies the percentage of the image frame ignored during processing.
        /// </summary>
        public int ignoreFrameWidth;

        /// <summary>
        /// Specifies whether libjpeg-turbo is used for JPEG processing.
        /// </summary>
        public bool useLibJpegTurbo;

        /// <summary>
        /// Initializes an advanced-options instance with default field values.
        /// </summary>
        public CoreAdvancedOptions()
        {
        }

        /// <summary>
        /// Initializes this instance by copying the supplied advanced options.
        /// </summary>
        /// <param name="advancedOptions">The advanced options to copy.</param>
        public CoreAdvancedOptions(CoreAdvancedOptions advancedOptions)
        {
            deleteToRecycleBin = advancedOptions.deleteToRecycleBin;
            mistakeDataBase = advancedOptions.mistakeDataBase;
            ratioResolution = advancedOptions.ratioResolution;
            compareThreadCount = advancedOptions.compareThreadCount;
            collectThreadCount = advancedOptions.collectThreadCount;
            reducedImageSize = advancedOptions.reducedImageSize;
            undoQueueSize = advancedOptions.undoQueueSize;
            resultCountMax = advancedOptions.resultCountMax;
            ignoreFrameWidth = advancedOptions.ignoreFrameWidth;
            useLibJpegTurbo = advancedOptions.useLibJpegTurbo;
        }

        /// <summary>
        /// Initializes this instance from a native advanced-options structure.
        /// </summary>
        /// <param name="advancedOptions">The native structure to read.</param>
        public CoreAdvancedOptions(ref CoreDll.adAdvancedOptions advancedOptions)
        {
            deleteToRecycleBin = advancedOptions.deleteToRecycleBin != CoreDll.FALSE;
            mistakeDataBase = advancedOptions.mistakeDataBase != CoreDll.FALSE;
            ratioResolution = advancedOptions.ratioResolution;
            compareThreadCount = advancedOptions.compareThreadCount;
            collectThreadCount = advancedOptions.collectThreadCount;
            reducedImageSize = advancedOptions.reducedImageSize;
            undoQueueSize = advancedOptions.undoQueueSize;
            resultCountMax = advancedOptions.resultCountMax;
            ignoreFrameWidth = advancedOptions.ignoreFrameWidth;
            useLibJpegTurbo = advancedOptions.useLibJpegTurbo != CoreDll.FALSE;
        }

        /// <summary>
        /// Copies the managed option values into a native advanced-options structure.
        /// </summary>
        /// <param name="advancedOptions">The native structure to populate.</param>
        public void ConvertTo(ref CoreDll.adAdvancedOptions advancedOptions)
        {
            advancedOptions.deleteToRecycleBin = deleteToRecycleBin ? CoreDll.TRUE : CoreDll.FALSE;
            advancedOptions.mistakeDataBase = mistakeDataBase ? CoreDll.TRUE : CoreDll.FALSE;
            advancedOptions.ratioResolution = ratioResolution;
            advancedOptions.compareThreadCount = compareThreadCount;
            advancedOptions.collectThreadCount = collectThreadCount;
            advancedOptions.reducedImageSize = reducedImageSize;
            advancedOptions.undoQueueSize = undoQueueSize;
            advancedOptions.resultCountMax = resultCountMax;
            advancedOptions.ignoreFrameWidth = ignoreFrameWidth;
            advancedOptions.useLibJpegTurbo = useLibJpegTurbo ? CoreDll.TRUE : CoreDll.FALSE;
        }

        /// <summary>
        /// Creates an independent copy of this advanced-options instance.
        /// </summary>
        /// <returns>A copy containing the same option values.</returns>
        public CoreAdvancedOptions Clone()
        {
            return new CoreAdvancedOptions(this);
        }

        /// <summary>
        /// Determines whether the supplied instance contains the same option values.
        /// </summary>
        /// <param name="advancedOptions">The instance to compare with this one.</param>
        /// <returns>
        /// <see langword="true"/> when all option values match;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool Equals(CoreAdvancedOptions advancedOptions)
        {
            if (advancedOptions == null)
                return false;

            return
                deleteToRecycleBin == advancedOptions.deleteToRecycleBin &&
                mistakeDataBase == advancedOptions.mistakeDataBase &&
                ratioResolution == advancedOptions.ratioResolution &&
                compareThreadCount == advancedOptions.compareThreadCount &&
                collectThreadCount == advancedOptions.collectThreadCount &&
                reducedImageSize == advancedOptions.reducedImageSize &&
                undoQueueSize == advancedOptions.undoQueueSize &&
                resultCountMax == advancedOptions.resultCountMax &&
                ignoreFrameWidth == advancedOptions.ignoreFrameWidth &&
                useLibJpegTurbo == advancedOptions.useLibJpegTurbo;
        }

        /// <summary>
        /// Gets or sets the precision used for image width-to-height ratio comparisons.
        /// </summary>
        public int RatioResolution
        {
            get { return ratioResolution; }
            set
            {
                ratioResolution = value;
                NotifyPropertyChanged();
            }
        }

        /// <summary>
        /// Gets or sets the number of threads used for image comparison.
        /// </summary>
        public int CompareThreadCount
        {
            get { return compareThreadCount; }
            set
            {
                compareThreadCount = value;
                NotifyPropertyChanged();
            }
        }

        /// <summary>
        /// Gets or sets the number of threads used to collect image data.
        /// </summary>
        public int CollectThreadCount
        {
            get { return collectThreadCount; }
            set
            {
                collectThreadCount = value;
                NotifyPropertyChanged();
            }
        }

        /// <summary>
        /// Gets or sets the reduced image dimension used by image comparison
        /// and the image-data cache.
        /// </summary>
        public int ReducedImageSize
        {
            get { return reducedImageSize; }
            set
            {
                reducedImageSize = value;
                NotifyPropertyChanged();
            }
        }

        /// <summary>
        /// Gets or sets the maximum number of comparison results retained by the core.
        /// </summary>
        public int ResultCountMax
        {
            get { return resultCountMax; }
            set
            {
                resultCountMax = value;
                NotifyPropertyChanged();
            }
        }

        /// <summary>
        /// Gets or sets the percentage of the image frame ignored during processing.
        /// </summary>
        public int IgnoreFrameWidth
        {
            get { return ignoreFrameWidth; }
            set
            {
                ignoreFrameWidth = value;
                NotifyPropertyChanged();
            }
        }

        /// <summary>
        /// Occurs when a notifying advanced-options property changes.
        /// </summary>
        public event PropertyChangedEventHandler PropertyChanged;

        private void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}