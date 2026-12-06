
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
        /// Specifies the resolution ratio setting used by the core.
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
        /// Specifies the reduced image size used during processing.
        /// </summary>
        public int reducedImageSize;

        /// <summary>
        /// Specifies the maximum size of the undo queue.
        /// </summary>
        public int undoQueueSize;

        /// <summary>
        /// Specifies the maximum number of comparison results.
        /// </summary>
        public int resultCountMax;

        /// <summary>
        /// Specifies the frame width ignored during processing.
        /// </summary>
        public int ignoreFrameWidth;

        /// <summary>
        /// Specifies whether libjpeg-turbo is used for JPEG processing.
        /// </summary>
        public bool useLibJpegTurbo;

        /// <summary>
        /// Initializes a new instance with default advanced settings.
        /// </summary>
        public CoreAdvancedOptions()
        {
        }

        /// <summary>
        /// Initializes a new instance by copying another advanced-options object.
        /// </summary>
        /// <param name="advancedOptions">The advanced settings to copy.</param>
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
        /// Initializes the managed settings from a native advanced-options structure.
        /// </summary>
        /// <param name="advancedOptions">The native structure containing the settings.</param>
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
        /// Copies these managed settings into a native advanced-options structure.
        /// </summary>
        /// <param name="advancedOptions">The native structure that receives the settings.</param>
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
        /// Creates an independent copy of this advanced-options object.
        /// </summary>
        /// <returns>A new object containing the same advanced settings.</returns>
        public CoreAdvancedOptions Clone()
        {
            return new CoreAdvancedOptions(this);
        }

        /// <summary>
        /// Determines whether another advanced-options object has the same settings.
        /// </summary>
        /// <param name="advancedOptions">The advanced settings to compare with this object.</param>
        /// <returns>
        /// <see langword="true"/> when all settings match; otherwise,
        /// <see langword="false"/>.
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
        /// Gets or sets the resolution ratio setting.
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
        /// Gets or sets the number of threads used to compare images.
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
        /// Gets or sets the reduced image size used during processing.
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
        /// Gets or sets the maximum number of comparison results.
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
        /// Gets or sets the frame width ignored during processing.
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
        /// Occurs when an advanced setting changes.
        /// </summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// Raises the property-changed notification for an advanced setting.
        /// </summary>
        /// <param name="propertyName">
        /// The name of the property that changed. The caller member name is used
        /// when no name is supplied.
        /// </param>
        private void NotifyPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
