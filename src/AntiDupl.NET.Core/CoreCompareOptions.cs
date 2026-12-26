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
    // CA1708 is intentionally suppressed for this options model: its public
    // lower-camel-case fields mirror the native option structure, while its
    // PascalCase properties provide the managed notification interface.
    /// <summary>
    /// Represents the core compare options type.
    /// </summary>
    [SuppressMessage(
        "Naming",
        "CA1708:IdentifiersShouldDifferByMoreThanCase",
        Justification = "The lower-camel-case option field follows the native options model; the PascalCase property is its notifying accessor.")]
    [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1708:IdentifiersShouldDifferByMoreThanCase", Justification = "Lower-camel-case fields mirror native option structures; PascalCase properties are existing notifying accessors.")]
    public class CoreCompareOptions : INotifyPropertyChanged
    {
        /// <summary>
        /// Stores the check on equality value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool checkOnEquality;
        /// <summary>
        /// Stores the transformed image value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool transformedImage;
        /// <summary>
        /// Stores the shifted image value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool shiftedImage;
        /// <summary>
        /// Stores the size control value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool sizeControl;
        /// <summary>
        /// Stores the type control value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool typeControl;
        /// <summary>
        /// Stores the ratio control value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool ratioControl;
        /// <summary>Percent; fractions allowed. Whole numbers in settings files saved before load as they are.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public double thresholdDifference;
        /// <summary>
        /// Stores the minimal image size value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int minimalImageSize;
        /// <summary>
        /// Stores the maximal image size value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int maximalImageSize;
        /// <summary>
        /// Stores the compare inside one folder value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool compareInsideOneFolder;
        /// <summary>
        /// Stores the compare inside one search path value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool compareInsideOneSearchPath;
        /// <summary>
        /// Stores the algorithm comparing value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public AlgorithmComparing algorithmComparing;
        /// <summary>On in a profile saved before the option existed.</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool skipHardlinks = true;

        /// <summary>
        /// When enabled, only compare images whose complete filenames match,
        /// including extensions. Directory paths are ignored.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool compareSameFileName;

        /// <summary>
        /// Initializes a new instance of the CoreCompareOptions type.
        /// </summary>
        public CoreCompareOptions()
        {
        }

        /// <summary>
        /// Initializes a new instance of the CoreCompareOptions type.
        /// </summary>
        public CoreCompareOptions(CoreCompareOptions compareOptions)
        {
            ArgumentNullException.ThrowIfNull(compareOptions);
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

        /// <summary>
        /// Initializes a new instance of the CoreCompareOptions type.
        /// </summary>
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

        /// <summary>
        /// Copies the managed values into the corresponding native structure.
        /// </summary>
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

        /// <summary>
        /// Creates and returns a copy of this instance.
        /// </summary>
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

        /// <summary>
        /// Determines whether the supplied object has equivalent values.
        /// </summary>
        public bool Equals(CoreCompareOptions compareOptions)
        {
            ArgumentNullException.ThrowIfNull(compareOptions);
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

        /// <summary>
        /// Gets or sets the check on equality value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CheckOnEquality
        {
            get { return checkOnEquality; }
            set
            {
                checkOnEquality = value;
                NotifyPropertyChanged(nameof(CheckOnEquality));
            }
        }

        /// <summary>
        /// Gets or sets the transformed image value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool TransformedImage
        {
            get { return transformedImage; }
            set
            {
                transformedImage = value;
                NotifyPropertyChanged(nameof(TransformedImage));
            }
        }

        /// <summary>
        /// Gets or sets the shifted image value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool ShiftedImage
        {
            get { return shiftedImage; }
            set
            {
                shiftedImage = value;
                NotifyPropertyChanged(nameof(ShiftedImage));
            }
        }

        /// <summary>
        /// Gets or sets the size control value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool SizeControl
        {
            get { return sizeControl; }
            set
            {
                sizeControl = value;
                NotifyPropertyChanged(nameof(SizeControl));
            }
        }

        /// <summary>
        /// Gets or sets the type control value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool TypeControl
        {
            get { return typeControl; }
            set
            {
                typeControl = value;
                NotifyPropertyChanged(nameof(TypeControl));
            }
        }

        /// <summary>
        /// Gets or sets the ratio control value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool RatioControl
        {
            get { return ratioControl; }
            set
            {
                ratioControl = value;
                NotifyPropertyChanged(nameof(RatioControl));
            }
        }

        /// <summary>
        /// Gets or sets the threshold difference value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public double ThresholdDifference
        {
            get { return thresholdDifference; }
            set
            {
                thresholdDifference = value;
                NotifyPropertyChanged(nameof(ThresholdDifference));
            }
        }

        /// <summary>
        /// Gets or sets the minimal image size value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public int MinimalImageSize
        {
            get { return minimalImageSize; }
            set
            {
                minimalImageSize = value;
                NotifyPropertyChanged(nameof(MinimalImageSize));
            }
        }

        /// <summary>
        /// Gets or sets the maximal image size value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public int MaximalImageSize
        {
            get { return maximalImageSize; }
            set
            {
                maximalImageSize = value;
                NotifyPropertyChanged(nameof(MaximalImageSize));
            }
        }

        /// <summary>
        /// Gets or sets the compare inside one folder value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CompareInsideOneFolder
        {
            get { return compareInsideOneFolder; }
            set
            {
                compareInsideOneFolder = value;
                NotifyPropertyChanged(nameof(CompareInsideOneFolder));
            }
        }

        /// <summary>
        /// Gets or sets the compare inside one search path value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CompareInsideOneSearchPath
        {
            get { return compareInsideOneSearchPath; }
            set
            {
                compareInsideOneSearchPath = value;
                NotifyPropertyChanged(nameof(CompareInsideOneSearchPath));
            }
        }

        /// <summary>
        /// Gets or sets the skip hardlinks value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool SkipHardlinks
        {
            get { return skipHardlinks; }
            set
            {
                skipHardlinks = value;
                NotifyPropertyChanged(nameof(SkipHardlinks));
            }
        }

        /// <summary>
        /// Gets or sets whether image comparisons require identical filenames,
        /// including the file extension. Directory paths are ignored.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CompareSameFileName
        {
            get { return compareSameFileName; }
            set
            {
                compareSameFileName = value;
                NotifyPropertyChanged(nameof(CompareSameFileName));
            }
        }

        /// <summary>
        /// Gets or sets the algorithm comparing value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public AlgorithmComparing AlgorithmComparing
        {
            get { return algorithmComparing; }
            set
            {
                algorithmComparing = value;
                NotifyPropertyChanged(nameof(AlgorithmComparing));
            }
        }

        #region Члены INotifyPropertyChanged

        /// <summary>
        /// Stores the property changed event handler value.
        /// </summary>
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
