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
    [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1708:IdentifiersShouldDifferByMoreThanCase", Justification = "Lower-camel-case fields mirror native option structures; PascalCase properties are existing notifying accessors.")]
    public class CoreAdvancedOptions : INotifyPropertyChanged
    {
        /// <summary>Specifies whether deleted files are moved to the Recycle Bin.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool deleteToRecycleBin;
        /// <summary>Specifies whether the mistake database is enabled.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool mistakeDataBase;
        /// <summary>Specifies the precision used for image width-to-height ratio comparisons.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int ratioResolution;
        /// <summary>Specifies the number of threads used to compare images.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int compareThreadCount;
        /// <summary>Specifies the number of threads used to collect image data.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int collectThreadCount;
        /// <summary>Specifies the reduced image dimension used during image processing.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int reducedImageSize;
        /// <summary>Specifies the maximum number of operations retained in the undo queue.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int undoQueueSize;
        /// <summary>Specifies the maximum number of comparison results retained by the core.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int resultCountMax;
        /// <summary>Specifies the percentage of the image frame ignored during processing.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int ignoreFrameWidth;
        /// <summary>Specifies whether libjpeg-turbo is used for JPEG processing.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool useLibJpegTurbo;

        /// <summary>Initializes an advanced-options instance with default field values.</summary>
        public CoreAdvancedOptions() { }

        /// <summary>Initializes this instance by copying the supplied advanced options.</summary>
        /// <param name="advancedOptions">The advanced options to copy.</param>
        public CoreAdvancedOptions(CoreAdvancedOptions advancedOptions)
        {
            ArgumentNullException.ThrowIfNull(advancedOptions);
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

        /// <summary>Initializes this instance from a native advanced-options structure.</summary>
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

        /// <summary>Copies managed option values into a native advanced-options structure.</summary>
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

        /// <summary>Creates an independent copy of this advanced-options instance.</summary>
        public CoreAdvancedOptions Clone() => new CoreAdvancedOptions(this);

        /// <summary>Determines whether the supplied instance contains the same option values.</summary>
        public bool Equals(CoreAdvancedOptions advancedOptions)
        {
            if (advancedOptions == null) return false;
            return deleteToRecycleBin == advancedOptions.deleteToRecycleBin &&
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

        /// <summary>Gets or sets the ratio-comparison precision.</summary>
        [System.Xml.Serialization.XmlIgnore]
        public int RatioResolution { get => ratioResolution; set { ratioResolution = value; NotifyPropertyChanged(); } }
        /// <summary>Gets or sets the image-comparison thread count.</summary>
        [System.Xml.Serialization.XmlIgnore]
        public int CompareThreadCount { get => compareThreadCount; set { compareThreadCount = value; NotifyPropertyChanged(); } }
        /// <summary>Gets or sets the image-data collection thread count.</summary>
        [System.Xml.Serialization.XmlIgnore]
        public int CollectThreadCount { get => collectThreadCount; set { collectThreadCount = value; NotifyPropertyChanged(); } }
        /// <summary>Gets or sets the reduced image dimension used by comparison and cache processing.</summary>
        [System.Xml.Serialization.XmlIgnore]
        public int ReducedImageSize { get => reducedImageSize; set { reducedImageSize = value; NotifyPropertyChanged(); } }
        /// <summary>Gets or sets the maximum number of retained comparison results.</summary>
        [System.Xml.Serialization.XmlIgnore]
        public int ResultCountMax { get => resultCountMax; set { resultCountMax = value; NotifyPropertyChanged(); } }
        /// <summary>Gets or sets the percentage of the image frame ignored during processing.</summary>
        [System.Xml.Serialization.XmlIgnore]
        public int IgnoreFrameWidth { get => ignoreFrameWidth; set { ignoreFrameWidth = value; NotifyPropertyChanged(); } }

        /// <summary>Occurs when a notifying advanced-options property changes.</summary>
        public event PropertyChangedEventHandler PropertyChanged;
        private void NotifyPropertyChanged([CallerMemberName] string propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
