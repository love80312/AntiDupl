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
using System.Collections;
using System.Text;
using AntiDupl.NET.Core.Original;
using System.ComponentModel;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the core search options type.
    /// </summary>
    [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1708:IdentifiersShouldDifferByMoreThanCase", Justification = "Lower-camel-case fields mirror native option structures; PascalCase properties are existing notifying accessors.")]
    public class CoreSearchOptions : INotifyPropertyChanged
    {
        private static string[] s_jpegExtensions = {"JPEG", "JFIF", "JPG", "JPE", "JIFF", "JIF", "J", "JNG", "JFF"};
        private static string[] s_tiffExtensions = {"TIF", "TIFF"};
        private static string[] s_bmpExtensions = {"BMP", "DIB", "RLE"};
        private static string[] s_gifExtensions = {"GIF"};
        private static string[] s_pngExtensions = {"PNG"};
        private static string[] s_emfExtensions = {"EMF", "EMZ"};
        private static string[] s_wmfExtensions = {"WMF"};
        private static string[] s_exifExtensions = {"EXIF"};
        private static string[] s_iconExtensions = {"ICON", "ICO", "ICN"};
        private static string[] s_jp2Extensions = {"JP2", "J2K", "J2C", "JPC", "JPF", "JPX"};
        private static string[] s_psdExtensions = {"PSD"};
        private static string[] s_ddsExtensions = {"DDS"};
        private static string[] s_tgaExtensions = {"TGA", "TPIC"};
        private static string[] s_webpExtensions = { "WEBP" };
        private static string[] s_heifExtensions = { "HEIF", "HEIC" };
        private static string[] s_avifExtensions = { "AVIF" };
        private static string[] s_jxlExtensions = { "JXL" };

        /// <summary>
        /// Stores the sub folders value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        [System.Xml.Serialization.XmlIgnore]
        public bool subFolders;
        /// <summary>
        /// Stores the system value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool system;
        /// <summary>
        /// Stores the hidden value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool hidden;
        /// <summary>
        /// Stores the jpeg value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool JPEG;
        /// <summary>
        /// Stores the bmp value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool BMP;
        /// <summary>
        /// Stores the gif value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool GIF;
        /// <summary>
        /// Stores the png value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool PNG;
        /// <summary>
        /// Stores the tiff value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool TIFF;
        /// <summary>
        /// Stores the emf value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool EMF;
        /// <summary>
        /// Stores the wmf value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool WMF;
        /// <summary>
        /// Stores the exif value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool EXIF;
        /// <summary>
        /// Stores the icon value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool ICON;
        /// <summary>
        /// Stores the jp2 value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool JP2;
        /// <summary>
        /// Stores the psd value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool PSD;
        /// <summary>
        /// Stores the dds value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool DDS;
        /// <summary>
        /// Stores the tga value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool TGA;
        /// <summary>
        /// Stores the webp value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool WEBP;
        /// <summary>
        /// Stores the heif value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool HEIF;
        /// <summary>
        /// Stores the avif value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool AVIF;
        /// <summary>
        /// Stores the jxl value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool JXL;

        /// <summary>
        /// Initializes a new instance of the CoreSearchOptions type.
        /// </summary>
        public CoreSearchOptions()
        {
        }

        /// <summary>
        /// Initializes a new instance of the CoreSearchOptions type.
        /// </summary>
        public CoreSearchOptions(CoreSearchOptions searchOptions)
        {
            ArgumentNullException.ThrowIfNull(searchOptions);
            subFolders = searchOptions.subFolders;
            system = searchOptions.system;
            hidden = searchOptions.hidden;
            JPEG = searchOptions.JPEG;
            BMP = searchOptions.BMP;
            GIF = searchOptions.GIF;
            PNG = searchOptions.PNG;
            TIFF = searchOptions.TIFF;
            EMF = searchOptions.EMF;
            WMF = searchOptions.WMF;
            EXIF = searchOptions.EXIF;
            ICON = searchOptions.ICON;
            JP2 = searchOptions.JP2;
            PSD = searchOptions.PSD;
            DDS = searchOptions.DDS;
            TGA = searchOptions.TGA;
            WEBP = searchOptions.WEBP;
            HEIF = searchOptions.HEIF;
            AVIF = searchOptions.AVIF;
            JXL = searchOptions.JXL;
        }

        /// <summary>
        /// Initializes a new instance of the CoreSearchOptions type.
        /// </summary>
        public CoreSearchOptions(CoreDll.adSearchOptions searchOptions)
        {
            system = searchOptions.system != CoreDll.FALSE;
            hidden = searchOptions.hidden != CoreDll.FALSE;
            JPEG = searchOptions.JPEG != CoreDll.FALSE;
            BMP = searchOptions.BMP != CoreDll.FALSE;
            GIF = searchOptions.GIF != CoreDll.FALSE;
            PNG = searchOptions.PNG != CoreDll.FALSE;
            TIFF = searchOptions.TIFF != CoreDll.FALSE;
            EMF = searchOptions.EMF != CoreDll.FALSE;
            WMF = searchOptions.WMF != CoreDll.FALSE;
            EXIF = searchOptions.EXIF != CoreDll.FALSE;
            ICON = searchOptions.ICON != CoreDll.FALSE;
            JP2 = searchOptions.JP2 != CoreDll.FALSE;
            PSD = searchOptions.PSD != CoreDll.FALSE;
            DDS = searchOptions.DDS != CoreDll.FALSE;
            TGA = searchOptions.TGA != CoreDll.FALSE;
            WEBP = searchOptions.WEBP != CoreDll.FALSE;
            HEIF = searchOptions.HEIF != CoreDll.FALSE;
            AVIF = searchOptions.AVIF != CoreDll.FALSE;
            JXL = searchOptions.JXL != CoreDll.FALSE;
        }

        /// <summary>
        /// Copies the managed values into the corresponding native structure.
        /// </summary>
        public void ConvertTo(ref CoreDll.adSearchOptions searchOptions)
        {
            searchOptions.system = system ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.hidden = hidden ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.JPEG = JPEG ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.BMP = BMP ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.GIF = GIF ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.PNG = PNG ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.TIFF = TIFF ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.EMF = EMF ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.WMF = WMF ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.EXIF = EXIF ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.ICON = ICON ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.JP2 = JP2 ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.PSD = PSD ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.DDS = DDS ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.TGA = TGA ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.WEBP = WEBP ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.HEIF = HEIF ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.AVIF = AVIF ? CoreDll.TRUE : CoreDll.FALSE;
            searchOptions.JXL = JXL ? CoreDll.TRUE : CoreDll.FALSE;
        }

        /// <summary>
        /// Creates and returns a copy of this instance.
        /// </summary>
        public CoreSearchOptions Clone()
        {
            return new CoreSearchOptions(this);
        }

        /// <summary>
        /// Determines whether the supplied object has equivalent values.
        /// </summary>
        public bool Equals(CoreSearchOptions searchOptions)
        {
            ArgumentNullException.ThrowIfNull(searchOptions);
            return
                subFolders == searchOptions.subFolders &&
                system == searchOptions.system &&
                hidden == searchOptions.hidden &&
                JPEG == searchOptions.JPEG &&
                BMP == searchOptions.BMP &&
                GIF == searchOptions.GIF &&
                PNG == searchOptions.PNG &&
                TIFF == searchOptions.TIFF &&
                EMF == searchOptions.EMF &&
                WMF == searchOptions.WMF &&
                EXIF == searchOptions.EXIF &&
                ICON == searchOptions.ICON &&
                JP2 == searchOptions.JP2 &&
                PSD == searchOptions.PSD &&
                DDS == searchOptions.DDS &&
                TGA == searchOptions.TGA &&
                WEBP == searchOptions.WEBP &&
                HEIF == searchOptions.HEIF &&
                AVIF == searchOptions.AVIF &&
                JXL == searchOptions.JXL;
        }

        /// <summary>
        /// Returns the actual extensions.
        /// </summary>
        public string[] GetActualExtensions()
        {
            ArrayList extensions = new ArrayList();
            if(JPEG)
                extensions.AddRange(s_jpegExtensions);
            if(TIFF)
                extensions.AddRange(s_tiffExtensions);
            if(BMP)
                extensions.AddRange(s_bmpExtensions);
            if(GIF)
                extensions.AddRange(s_gifExtensions);
            if(PNG)
                extensions.AddRange(s_pngExtensions);
            if(EMF)
                extensions.AddRange(s_emfExtensions);
            if(WMF)
                extensions.AddRange(s_wmfExtensions);
            if (EXIF)
                extensions.AddRange(s_exifExtensions);
            if (ICON)
                extensions.AddRange(s_iconExtensions);
            if(JP2)
                extensions.AddRange(s_jp2Extensions);
            if(PSD)
                extensions.AddRange(s_psdExtensions);
            if (DDS)
                extensions.AddRange(s_ddsExtensions);
            if (TGA)
                extensions.AddRange(s_tgaExtensions);
            if (WEBP)
                extensions.AddRange(s_webpExtensions);
            if (HEIF)
                extensions.AddRange(s_heifExtensions);
            if (AVIF)
                extensions.AddRange(s_avifExtensions);
            if (JXL)
                extensions.AddRange(s_jxlExtensions);
            return (string[])extensions.ToArray(typeof(string));
        }

        /// <summary>
        /// Gets or sets the system value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool System
        {
            get { return system; }
            set
            {
                system = value;
                NotifyPropertyChanged(nameof(System));
            }
        }

        /// <summary>
        /// Gets or sets the hidden value.
        /// </summary>
        [System.Xml.Serialization.XmlIgnore]
        public bool Hidden
        {
            get { return hidden; }
            set
            {
                hidden = value;
                NotifyPropertyChanged(nameof(Hidden));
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
