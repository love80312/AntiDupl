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
using System.Text;
using AntiDupl.NET.Core.Original;

using System.Globalization;
namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the core image info type.
    /// </summary>
    public class CoreImageInfo
    {
        /// <summary>
        /// Stores the unique identifier assigned to the image by the core.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public ulong id;
        /// <summary>
        /// Stores the full path of the image file.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public string path;
        /// <summary>
        /// Stores the image file size in bytes.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public ulong size;
        /// <summary>
        /// Stores the file timestamp as a Windows FILETIME value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public ulong time;
        /// <summary>
        /// Stores the image hash calculated by the core.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint hash;
        /// <summary>
        /// Stores the detected image format.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreDll.ImageType type;
        /// <summary>
        /// Stores the image width in pixels.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint width;
        /// <summary>
        /// Stores the image height in pixels.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint height;
        /// <summary>
        /// Stores the blockiness measurement calculated by the core.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public double blockiness;
        /// <summary>
        /// Stores the blurring measurement calculated by the core.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public double blurring;
        /// <summary>
        /// Stores the image EXIF metadata supplied by the core.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreDll.adImageExifW exifInfo;
        //TODO: jpegPeaks -> New feature for Net.Core from WPF branch, not jet fully implemented
        /// <summary>
        /// Stores the JPEG peak information returned by the core.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public uint jpegPeaks;
        /// <summary>
        /// Represents metadata and display information for an image processed by the core.
        /// </summary>
        public CoreImageInfo(ref CoreDll.adImageInfoW imageInfo)
        {
            if (imageInfo.width > int.MaxValue || imageInfo.height > int.MaxValue)
                throw new InvalidOperationException("The native image dimensions exceed the supported .NET display-size range.");

            id = (ulong)imageInfo.id;
            path = imageInfo.path;
            size = imageInfo.size;
            time = imageInfo.time;
            hash = imageInfo.hash;
            type = imageInfo.type;
            width = imageInfo.width;
            height = imageInfo.height;
            blockiness = imageInfo.blockiness;
            blurring = imageInfo.blurring;
            exifInfo = imageInfo.exifInfo;
        }

        /// <summary>
        /// Returns the image size string.
        /// </summary>
        public string GetImageSizeString()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(width);
            builder.Append(" x ");
            builder.Append(height);
            return builder.ToString();
        }

        /// <summary>
        /// Returns the image type string.
        /// </summary>
        public string GetImageTypeString()
        {
            StringBuilder builder = new StringBuilder();
            switch (type)
            {
                case CoreDll.ImageType.None:
                    builder.Append("");
                    break;
                case CoreDll.ImageType.Bmp:
                    builder.Append("BMP");
                    break;
                case CoreDll.ImageType.Gif:
                    builder.Append("GIF");
                    break;
                case CoreDll.ImageType.Jpeg:
                    builder.Append("JPG");
                    break;
                case CoreDll.ImageType.Png:
                    builder.Append("PNG");
                    break;
                case CoreDll.ImageType.Tiff:
                    builder.Append("TIFF");
                    break;
                case CoreDll.ImageType.Emf:
                    builder.Append("EMF");
                    break;
                case CoreDll.ImageType.Wmf:
                    builder.Append("WMF");
                    break;
                case CoreDll.ImageType.Exif:
                    builder.Append("EXIF");
                    break;
                case CoreDll.ImageType.Icon:
                    builder.Append("ICON");
                    break;
                case CoreDll.ImageType.Jp2:
                    builder.Append("JP2");
                    break;
                case CoreDll.ImageType.Psd:
                    builder.Append("PSD");
                    break;
                case CoreDll.ImageType.Dds:
                    builder.Append("DDS");
                    break;
                case CoreDll.ImageType.Webp:
                    builder.Append("WEBP");
                    break;
                case CoreDll.ImageType.Heif:
                    builder.Append("HEIF");
                    break;
                case CoreDll.ImageType.Avif:
                    builder.Append("AVIF");
                    break;
                case CoreDll.ImageType.Jxl:
                    builder.Append("JXL");
                    break;
            }
            return builder.ToString();
        }

        /// <summary>
        /// Returns the blockiness string.
        /// </summary>
        public string GetBlockinessString()
        {
            return blockiness.ToString("F2", CultureInfo.CurrentCulture);
        }
        
        /// <summary>
        /// Returns the blurring string.
        /// </summary>
        public string GetBlurringString()
        {
            return blurring.ToString("F2", CultureInfo.CurrentCulture);
        }

        /// <summary>
        /// Returns the file time string.
        /// </summary>
        public string GetFileTimeString()
        {
            return DateTime.FromFileTime((long)time).ToString(CultureInfo.CurrentCulture);
        }

        /// <summary>
        /// Returns the file size string.
        /// </summary>
        public string GetFileSizeString()
        {
            StringBuilder builder = new StringBuilder();
            string str = (Math.Ceiling(size / 1024.0)).ToString(CultureInfo.InvariantCulture);
            int start = str.Length % 3;
            switch (start)
            {
                case 0:
                    break;
                case 1:
                    builder.Append(str[0]);
                    builder.Append(' ');
                    break;
                case 2:
                    builder.Append(str[0]);
                    builder.Append(str[1]);
                    builder.Append(' ');
                    break;
            }
            for (int i = start; i < str.Length; i += 3)
            {
                builder.Append(str[i + 0]);
                builder.Append(str[i + 1]);
                builder.Append(str[i + 2]);
                builder.Append(' ');
            }
            builder.Append("KB");
            return builder.ToString();
        }

        /// <summary>
        /// Returns the directory string.
        /// </summary>
        public string GetDirectoryString()
        {
            int i = path.Length - 1;
            while (i >= 0 && path[i] != '\\') i--;
            if (i < 0)
                return "";
            else
                return path.Substring(0, i);
        }

        /// <summary>
        /// Returns the file name without extension string.
        /// </summary>
        public string GetFileNameWithoutExtensionString()
        {
            return System.IO.Path.GetFileNameWithoutExtension(path);
        }
    }
}
