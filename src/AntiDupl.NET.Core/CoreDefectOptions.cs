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
using System.ComponentModel;
using System.Text;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the core defect options type.
    /// </summary>
    [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1708:IdentifiersShouldDifferByMoreThanCase", Justification = "Lower-camel-case fields mirror native option structures; PascalCase properties are existing notifying accessors.")]
    public class CoreDefectOptions : INotifyPropertyChanged
    {
        /// <summary>
        /// Stores the check on defect value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool checkOnDefect;
        /// <summary>
        /// Stores the check on blockiness value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool checkOnBlockiness;
        /// <summary>
        /// Stores the blockiness threshold value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int blockinessThreshold;
        /// <summary>
        /// Stores the check on blockiness only not jpeg value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool checkOnBlockinessOnlyNotJpeg;
        /// <summary>
        /// Stores the check on blurring value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool checkOnBlurring;
        /// <summary>
        /// Stores the blurring threshold value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int blurringThreshold;

        /// <summary>
        /// Initializes a new instance of the CoreDefectOptions type.
        /// </summary>
        public CoreDefectOptions()
        {
        }

        /// <summary>
        /// Initializes a new instance of the CoreDefectOptions type.
        /// </summary>
        public CoreDefectOptions(CoreDefectOptions defectOptions)
        {
            ArgumentNullException.ThrowIfNull(defectOptions);
checkOnDefect = defectOptions.checkOnDefect;
            checkOnBlockiness = defectOptions.checkOnBlockiness;
            blockinessThreshold = defectOptions.blockinessThreshold;
			checkOnBlockinessOnlyNotJpeg = defectOptions.checkOnBlockinessOnlyNotJpeg;
            checkOnBlurring = defectOptions.checkOnBlurring;
            blurringThreshold = defectOptions.blurringThreshold;
        }

        /// <summary>
        /// Initializes a new instance of the CoreDefectOptions type.
        /// </summary>
        public CoreDefectOptions(ref CoreDll.adDefectOptions defectOptions)
        {
            checkOnDefect = defectOptions.checkOnDefect != CoreDll.FALSE;
            checkOnBlockiness = defectOptions.checkOnBlockiness != CoreDll.FALSE;
            blockinessThreshold = defectOptions.blockinessThreshold;
			checkOnBlockinessOnlyNotJpeg = defectOptions.checkOnBlockinessOnlyNotJpeg != CoreDll.FALSE;
            checkOnBlurring = defectOptions.checkOnBlurring != CoreDll.FALSE;
            blurringThreshold = defectOptions.blurringThreshold;
        }

        /// <summary>
        /// Copies the managed values into the corresponding native structure.
        /// </summary>
        public void ConvertTo(ref CoreDll.adDefectOptions defectOptions)
        {
            defectOptions.checkOnDefect = checkOnDefect ? CoreDll.TRUE : CoreDll.FALSE;
            defectOptions.checkOnBlockiness = checkOnBlockiness ? CoreDll.TRUE : CoreDll.FALSE;
            defectOptions.blockinessThreshold = blockinessThreshold;
			defectOptions.checkOnBlockinessOnlyNotJpeg = checkOnBlockinessOnlyNotJpeg ? CoreDll.TRUE : CoreDll.FALSE;
            defectOptions.checkOnBlurring = checkOnBlurring ? CoreDll.TRUE : CoreDll.FALSE;
            defectOptions.blurringThreshold = blurringThreshold;
        }

        /// <summary>
        /// Creates and returns a copy of this instance.
        /// </summary>
        public CoreDefectOptions Clone()
        {
            return new CoreDefectOptions(this);
        }

        /// <summary>
        /// Determines whether the supplied object has equivalent values.
        /// </summary>
        public bool Equals(CoreDefectOptions defectOptions)
        {
            ArgumentNullException.ThrowIfNull(defectOptions);
            return
                checkOnDefect == defectOptions.checkOnDefect &&
                checkOnBlockiness == defectOptions.checkOnBlockiness &&
                blockinessThreshold == defectOptions.blockinessThreshold &&
 				checkOnBlockinessOnlyNotJpeg == defectOptions.checkOnBlockinessOnlyNotJpeg &&
                checkOnBlurring == defectOptions.checkOnBlurring &&
                blurringThreshold == defectOptions.blurringThreshold;
        }

        /// <summary>
        /// Gets or sets the check on defect value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CheckOnDefect
        {
            get { return checkOnDefect; }
            set
            {
                checkOnDefect = value;
                NotifyPropertyChanged(nameof(CheckOnDefect));
            }
        }

        /// <summary>
        /// Gets or sets the check on blockiness value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CheckOnBlockiness
        {
            get { return checkOnBlockiness; }
            set
            {
                checkOnBlockiness = value;
                NotifyPropertyChanged(nameof(CheckOnBlockiness));
            }
        }

        /// <summary>
        /// Gets or sets the blockiness threshold value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public int BlockinessThreshold
        {
            get { return blockinessThreshold; }
            set
            {
                blockinessThreshold = value;
                NotifyPropertyChanged(nameof(BlockinessThreshold));
            }
        }

        /// <summary>
        /// Gets or sets the check on blockiness only not jpeg value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CheckOnBlockinessOnlyNotJpeg
        {
            get { return checkOnBlockinessOnlyNotJpeg; }
            set
            {
                checkOnBlockinessOnlyNotJpeg = value;
                NotifyPropertyChanged(nameof(CheckOnBlockinessOnlyNotJpeg));
            }
        }

        /// <summary>
        /// Gets or sets the check on blurring value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool CheckOnBlurring
        {
            get { return checkOnBlurring; }
            set
            {
                checkOnBlurring = value;
                NotifyPropertyChanged(nameof(CheckOnBlurring));
            }
        }

        /// <summary>
        /// Gets or sets the blurring threshold value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public int BlurringThreshold
        {
            get { return blurringThreshold; }
            set
            {
                blurringThreshold = value;
                NotifyPropertyChanged(nameof(BlurringThreshold));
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
