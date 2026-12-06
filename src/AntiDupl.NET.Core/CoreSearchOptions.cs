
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
using System.Collections;
using System.Text;
using AntiDupl.NET.Core.Original;
using System.ComponentModel;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Contains the file-system and image-format filters used by the search operation.
    /// </summary>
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
        /// Gets or sets whether subdirectories are included in the search.
        /// </summary>
        public bool subFolders;

        /// <summary>
        /// Gets or sets whether system files are included in the search.
        /// </summary>
        public bool system;

        /// <summary>
        /// Gets or sets whether hidden files are included in the search.
        /// </summary>
        public bool hidden;

        /// <summary>
        /// Gets or sets whether JPEG-family images are included in the search.
        /// </summary>
        public bool JPEG;

        /// <summary>
        /// Gets or sets whether BMP-family images are included in the search.
        /// </summary>
        public bool BMP;

        /// <summary>
        /// Gets or sets whether GIF images are included in the search.
        /// </summary>
        public bool GIF;

        /// <summary>
        /// Gets or sets whether PNG images are included in the search.
        /// </summary>
        public bool PNG;

        /// <summary>
        /// Gets or sets whether TIFF images are included in the search.
        /// </summary>
        public bool TIFF;

        /// <summary>
        /// Gets or sets whether EMF images are included in the search.
        /// </summary>
        public bool EMF;

        /// <summary>
        /// Gets or sets whether WMF images are included in the search.
        /// </summary>
        public bool WMF;

        /// <summary>
        /// Gets or sets whether EXIF images are included in the search.
        /// </summary>
        public bool EXIF;

        /// <summary>
        /// Gets or sets whether icon images are included in the search.
        /// </summary>
        public bool ICON;

        /// <summary>
        /// Gets or sets whether JPEG 2000-family images are included in the search.
        /// </summary>
        public bool JP2;

        /// <summary>
        /// Gets or sets whether PSD images are included in the search.
        /// </summary>
        public bool PSD;

        /// <summary>
        /// Gets or sets whether DDS images are included in the search.
        /// </summary>
        public bool DDS;

        /// <summary>
        /// Gets or sets whether TGA images are included in the search.
        /// </summary>
        public bool TGA;

        /// <summary>
        /// Gets or sets whether WebP images are included in the search.
        /// </summary>
        public bool WEBP;

        /// <summary>
        /// Gets or sets whether HEIF-family images are included in the search.
        /// </summary>
        public bool HEIF;

        /// <summary>
        /// Gets or sets whether AVIF images are included in the search.
        /// </summary>
        public bool AVIF;

        /// <summary>
        /// Gets or sets whether JPEG XL images are included in the search.
        /// </summary>
        public bool JXL;

        /// <summary>
        /// Initializes a new instance with default search settings.
        /// </summary>
        public CoreSearchOptions()
        {
        }

        /// <summary>
        /// Initializes a new instance by copying another search-options object.
        /// </summary>
        /// <param name="searchOptions">The search settings to copy.</param>
        public CoreSearchOptions(CoreSearchOptions searchOptions)
        {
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
        /// Initializes the managed search settings from a native options structure.
        /// </summary>
        /// <param name="searchOptions">The native structure containing the search settings.</param>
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
        /// Copies these managed search settings into a native search-options structure.
        /// </summary>
        /// <param name="searchOptions">The native structure that receives the settings.</param>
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
        /// Creates an independent copy of this search-options object.
        /// </summary>
        /// <returns>A new object containing the same search settings.</returns>
        public CoreSearchOptions Clone()
        {
            return new CoreSearchOptions(this);
        }

        /// <summary>
        /// Determines whether another search-options object has the same settings.
        /// </summary>
        /// <param name="searchOptions">The search settings to compare with this object.</param>
        /// <returns>
        /// <see langword="true"/> when all compared settings match;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool Equals(CoreSearchOptions searchOptions)
        {
            return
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
        /// Gets the list of file extensions corresponding to the enabled image formats.
        /// </summary>
        /// <returns>An array containing the enabled image-format extensions.</returns>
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
            if(ICON)
                extensions.AddRange(s_iconExtensions);
            if(JP2)
                extensions.AddRange(s_jp2Extensions);
            if(PSD)
                extensions.AddRange(s_psdExtensions);
            if(DDS)
                extensions.AddRange(s_ddsExtensions);
            if(TGA)
                extensions.AddRange(s_tgaExtensions);
            if(WEBP)
                extensions.AddRange(s_webpExtensions);
            if(HEIF)
                extensions.AddRange(s_heifExtensions);
            if(AVIF)
                extensions.AddRange(s_avifExtensions);
            if(JXL)
                extensions.AddRange(s_jxlExtensions);
            return (string[])extensions.ToArray(typeof(string));
        }

        /// <summary>
        /// Gets or sets whether system files are included in the search.
        /// </summary>
        public bool System
        {
            get { return system; }
            set
            {
                system = value;
                NotifyPropertyChanged("System");
            }
        }

        /// <summary>
        /// Gets or sets whether hidden files are included in the search.
        /// </summary>
        public bool Hidden
        {
            get { return hidden; }
            set
            {
                hidden = value;
                NotifyPropertyChanged("Hidden");
            }
        }

        #region Члены INotifyPropertyChanged

        /// <summary>
        /// Occurs when a search option changes.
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
