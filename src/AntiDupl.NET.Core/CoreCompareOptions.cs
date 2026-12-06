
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
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using AntiDupl.NET.Core.Original;
using AntiDupl.NET.Core.Enums;
using System.Runtime.InteropServices;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Stores the managed settings used to configure image comparison in the
    /// native AntiDupl core.
    /// </summary>
    // CA1708 is intentionally suppressed for this options model: its public
    // lower-camel-case fields mirror the native option structure, while its
    // PascalCase properties provide the managed notification interface.
    [SuppressMessage(
        "Naming",
        "CA1708:IdentifiersShouldDifferByMoreThanCase",
        Justification = "The lower-camel-case option field follows the native options model; the PascalCase property is its notifying accessor.")]
    public class CoreCompareOptions : INotifyPropertyChanged
    {
        /// <summary>Enables the equality check before the configured image comparison.</summary>
        public bool checkOnEquality;

        /// <summary>Enables comparison of images after supported geometric transformations.</summary>
        public bool transformedImage;

        /// <summary>Enables comparison that compensates for shifts within an image.</summary>
        public bool shiftedImage;

        /// <summary>Enables filtering images by their dimensions.</summary>
        public bool sizeControl;

        /// <summary>Enables filtering images by their file type.</summary>
        public bool typeControl;

        /// <summary>Enables filtering images by their aspect ratio.</summary>
        public bool ratioControl;

        /// <summary>Maximum allowed image difference in percent; fractional values are supported.</summary>
        public double thresholdDifference;

        /// <summary>Minimum image size accepted by the comparison filters.</summary>
        public int minimalImageSize;

        /// <summary>Maximum image size accepted by the comparison filters.</summary>
        public int maximalImageSize;

        /// <summary>Restricts comparison to images located in the same folder.</summary>
        public bool compareInsideOneFolder;

        /// <summary>Restricts comparison to images belonging to the same search path.</summary>
        public bool compareInsideOneSearchPath;

        /// <summary>Selects the algorithm used to compare image content.</summary>
        public AlgorithmComparing algorithmComparing;

        /// <summary>Whether hard-linked files are skipped; defaults to enabled for older profiles.</summary>
        public bool skipHardlinks = true;

        /// <summary>
        /// When enabled, only compare images whose complete filenames match,
        /// including extensions. Directory paths are ignored.
        /// </summary>
        public bool compareSameFileName;

        /// <summary>Initializes a new instance with the default comparison settings.</summary>
        public CoreCompareOptions()
        {
        }

        /// <summary>Initializes a new instance by copying another comparison-options object.</summary>
        /// <param name="compareOptions">The comparison settings to copy.</param>
        public CoreCompareOptions(CoreCompareOptions compareOptions)
        {
            checkOnEquality = compareOptions.checkOnEquality;
            transformedImage = compareOptions.transformedImage;
            shiftedImage = compareOptions.shiftedImage;
            sizeControl = compareOptions.sizeControl;
            typeControl = compareOptions.typeControl;
            ratioControl = compareOptions.ratioControl;
            algorithmComparing = compareOptions.algorithmComparing;
            thresholdDifference = compareOptions.thresholdDifference;
            minimalImageSize = compareOptions.minimalImageSize;
            maximalImageSize = compareOptions.maximalImageSize;
            compareInsideOneFolder = compareOptions.compareInsideOneFolder;
            compareInsideOneSearchPath = compareOptions.compareInsideOneSearchPath;
            skipHardlinks = compareOptions.skipHardlinks;
            compareSameFileName = compareOptions.compareSameFileName;
        }

        /// <summary>Initializes the managed settings from a native comparison-options structure.</summary>
        /// <param name="compareOptions">The native structure containing the comparison settings.</param>
        public CoreCompareOptions(ref CoreDll.adCompareOptions compareOptions)
        {
            checkOnEquality = compareOptions.checkOnEquality != CoreDll.FALSE;
            transformedImage = compareOptions.transformedImage != CoreDll.FALSE;
            shiftedImage = compareOptions.shiftedImage != CoreDll.FALSE;
            sizeControl = compareOptions.sizeControl != CoreDll.FALSE;
            typeControl = compareOptions.typeControl != CoreDll.FALSE;
            ratioControl = compareOptions.ratioControl != CoreDll.FALSE;
            algorithmComparing = compareOptions.algorithmComparing;
            thresholdDifference = compareOptions.thresholdDifference;
            minimalImageSize = compareOptions.minimalImageSize;
            maximalImageSize = compareOptions.maximalImageSize;
            compareInsideOneFolder = compareOptions.compareInsideOneFolder != CoreDll.FALSE;
            compareInsideOneSearchPath = compareOptions.compareInsideOneSearchPath != CoreDll.FALSE;
            skipHardlinks = compareOptions.skipHardlinks != CoreDll.FALSE;
            compareSameFileName = compareOptions.compareSameFileName != CoreDll.FALSE;
        }

        /// <summary>Copies these managed settings into a native comparison-options structure.</summary>
        /// <param name="compareOptions">The native structure that receives the comparison settings.</param>
        public void ConvertTo(ref CoreDll.adCompareOptions compareOptions)
        {
            compareOptions.checkOnEquality = checkOnEquality ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.transformedImage = transformedImage ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.shiftedImage = shiftedImage ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.sizeControl = sizeControl ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.typeControl = typeControl ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.ratioControl = ratioControl ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.algorithmComparing = algorithmComparing;
            compareOptions.thresholdDifference = thresholdDifference;
            compareOptions.minimalImageSize = minimalImageSize;
            compareOptions.maximalImageSize = maximalImageSize;
            compareOptions.compareInsideOneFolder = compareInsideOneFolder ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.compareInsideOneSearchPath = compareInsideOneSearchPath ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.skipHardlinks = skipHardlinks ? CoreDll.TRUE : CoreDll.FALSE;
            compareOptions.compareSameFileName = compareSameFileName ? CoreDll.TRUE : CoreDll.FALSE;
        }

        /// <summary>Creates an independent copy of this comparison-options object.</summary>
        /// <returns>A new object containing the same comparison settings.</returns>
        public CoreCompareOptions Clone()
        {
            return new CoreCompareOptions(this);
        }

        /// <summary>
        /// The thresholds the option lists offer, up to max: quarters of a
        /// percent under 1 %, then whole percents.
        /// </summary>
        public static double[] ThresholdSteps(int max)
        {
            var steps = new List<double> { 0, 0.25, 0.5, 0.75 };
            for (int i = 1; i <= max; i++)
                steps.Add(i);
            return steps.ToArray();
        }

        /// <summary>The listed threshold up to max nearest to the value.</summary>
        public static double NearestThresholdStep(double value, int max)
        {
            double best = 0;
            foreach (double step in ThresholdSteps(max))
                if (Math.Abs(step - value) < Math.Abs(best - value))
                    best = step;
            return best;
        }

        /// <summary>Determines whether another options object contains the same comparison settings.</summary>
        /// <param name="compareOptions">The comparison settings to compare with this object.</param>
        /// <returns><see langword="true"/> when all comparison settings match; otherwise, <see langword="false"/>.</returns>
        public bool Equals(CoreCompareOptions compareOptions)
        {
            return
                checkOnEquality == compareOptions.checkOnEquality &&
                transformedImage == compareOptions.transformedImage &&
                shiftedImage == compareOptions.shiftedImage &&
                sizeControl == compareOptions.sizeControl &&
                typeControl == compareOptions.typeControl &&
                ratioControl == compareOptions.ratioControl &&
                algorithmComparing == compareOptions.algorithmComparing &&
                thresholdDifference == compareOptions.thresholdDifference &&
                minimalImageSize == compareOptions.minimalImageSize &&
                maximalImageSize == compareOptions.maximalImageSize &&
                compareInsideOneFolder == compareOptions.compareInsideOneFolder &&
                compareInsideOneSearchPath == compareOptions.compareInsideOneSearchPath &&
                skipHardlinks == compareOptions.skipHardlinks &&
                compareSameFileName == compareOptions.compareSameFileName;
        }

        /// <summary>Gets or sets whether the equality check is enabled before image comparison.</summary>
        public bool CheckOnEquality
        {
            get { return checkOnEquality; }
            set
            {
                checkOnEquality = value;
                NotifyPropertyChanged("CheckOnEquality");
            }
        }

        /// <summary>Gets or sets whether transformed-image comparison is enabled.</summary>
        public bool TransformedImage
        {
            get { return transformedImage; }
            set
            {
                transformedImage = value;
                NotifyPropertyChanged("TransformedImage");
            }
        }

        /// <summary>Gets or sets whether shifted-image comparison is enabled.</summary>
        public bool ShiftedImage
        {
            get { return shiftedImage; }
            set
            {
                shiftedImage = value;
                NotifyPropertyChanged("ShiftedImage");
            }
        }

        /// <summary>Gets or sets whether image-dimension filtering is enabled.</summary>
        public bool SizeControl
        {
            get { return sizeControl; }
            set
            {
                sizeControl = value;
                NotifyPropertyChanged("SizeControl");
            }
        }

        /// <summary>Gets or sets whether image-file-type filtering is enabled.</summary>
        public bool TypeControl
        {
            get { return typeControl; }
            set
            {
                typeControl = value;
                NotifyPropertyChanged("TypeControl");
            }
        }

        /// <summary>Gets or sets whether aspect-ratio filtering is enabled.</summary>
        public bool RatioControl
        {
            get { return ratioControl; }
            set
            {
                ratioControl = value;
                NotifyPropertyChanged("RatioControl");
            }
        }

        /// <summary>Gets or sets the maximum allowed image difference, expressed as a percentage.</summary>
        public double ThresholdDifference
        {
            get { return thresholdDifference; }
            set
            {
                thresholdDifference = value;
                NotifyPropertyChanged("ThresholdDifference");
            }
        }

        /// <summary>Gets or sets the minimum image size accepted by the comparison filters.</summary>
        public int MinimalImageSize
        {
            get { return minimalImageSize; }
            set
            {
                minimalImageSize = value;
                NotifyPropertyChanged("MinimalImageSize");
            }
        }

        /// <summary>Gets or sets the maximum image size accepted by the comparison filters.</summary>
        public int MaximalImageSize
        {
            get { return maximalImageSize; }
            set
            {
                maximalImageSize = value;
                NotifyPropertyChanged("MaximalImageSize");
            }
        }

        /// <summary>Gets or sets whether comparisons are limited to images in the same folder.</summary>
        public bool CompareInsideOneFolder
        {
            get { return compareInsideOneFolder; }
            set
            {
                compareInsideOneFolder = value;
                NotifyPropertyChanged("CompareInsideOneFolder");
            }
        }

        /// <summary>Gets or sets whether comparisons are limited to images in the same search path.</summary>
        public bool CompareInsideOneSearchPath
        {
            get { return compareInsideOneSearchPath; }
            set
            {
                compareInsideOneSearchPath = value;
                NotifyPropertyChanged("CompareInsideOneSearchPath");
            }
        }

        /// <summary>Gets or sets whether hard-linked files are skipped during scanning and comparison.</summary>
        public bool SkipHardlinks
        {
            get { return skipHardlinks; }
            set
            {
                skipHardlinks = value;
                NotifyPropertyChanged("SkipHardlinks");
            }
        }

        /// <summary>
        /// Gets or sets whether image comparisons require identical filenames,
        /// including the file extension. Directory paths are ignored.
        /// </summary>
        public bool CompareSameFileName
        {
            get { return compareSameFileName; }
            set
            {
                compareSameFileName = value;
                NotifyPropertyChanged("CompareSameFileName");
            }
        }

        /// <summary>Gets or sets the image-comparison algorithm.</summary>
        public AlgorithmComparing AlgorithmComparing
        {
            get { return algorithmComparing; }
            set
            {
                algorithmComparing = value;
                NotifyPropertyChanged("AlgorithmComparing");
            }
        }

        #region Члены INotifyPropertyChanged

        /// <summary>Occurs when one of the comparison settings changes.</summary>
        public event PropertyChangedEventHandler PropertyChanged;

        // This method is called by the Set accessor of each property.
        // The CallerMemberName attribute that is applied to the optional propertyName
        // parameter causes the property name of the caller to be substituted as an argument.
        private void NotifyPropertyChanged(string propertyName)
        {
            if (PropertyChanged != null)
                PropertyChanged(this, new PropertyChangedEventArgs(propertyName));
        }

        #endregion
    }
}
