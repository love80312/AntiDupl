
﻿/*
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

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Stores metadata and calculated properties for an image processed by
    /// the AntiDupl core.
    /// </summary>
    public class CoreImageInfo
    {
        /// <summary>
        /// Gets or sets the image identifier assigned by the core.
        /// </summary>
        public ulong id;

        /// <summary>
        /// Gets or sets the full path of the image file.
        /// </summary>
        public string path;

        /// <summary>
        /// Gets or sets the image file size in bytes.
        /// </summary>
        public ulong size;

        /// <summary>
        /// Gets or sets the raw Windows FILETIME value for the image file.
        /// </summary>
        public ulong time;

        /// <summary>
        /// Gets or sets the image hash returned by the core.
        /// </summary>
        public uint hash;

        /// <summary>
        /// Gets or sets the detected image format.
        /// </summary>
        public CoreDll.ImageType type;

        /// <summary>
        /// Gets or sets the image width in pixels.
        /// </summary>
        public uint width;

        /// <summary>
        /// Gets or sets the image height in pixels.
        /// </summary>
        public uint height;

        /// <summary>
        /// Gets or sets the blockiness measurement calculated by the core.
        /// </summary>
        public double blockiness;

        /// <summary>
        /// Gets or sets the blurring measurement calculated by the core.
        /// </summary>
        public double blurring;

        /// <summary>
        /// Gets or sets the EXIF metadata associated with the image.
        /// </summary>
        public CoreDll.adImageExifW exifInfo;

        //TODO: jpegPeaks -> New feature for Net.Core from WPF branch, not jet fully implemented
        /// <summary>
        /// Gets or sets the JPEG peak data field.
        /// This field is not fully implemented in the current .NET Core layer.
        /// </summary>
        public uint jpegPeaks;

        /// <summary>
        /// Initializes image information from a native image-information structure.
        /// </summary>
        /// <param name="imageInfo">The native structure containing the image metadata.</param>
        public CoreImageInfo(ref CoreDll.adImageInfoW imageInfo)
        {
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
        /// Gets the image dimensions as a formatted width-by-height string.
        /// </summary>
        /// <returns>The image dimensions in the form "width x height".</returns>
        public string GetImageSizeString()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(width);
            builder.Append(" x ");
            builder.Append(height);
            return builder.ToString();
        }

        /// <summary>
        /// Gets the display text for the detected image format.
        /// </summary>
        /// <returns>The image format label, or an empty string for an unknown format.</returns>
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
        /// Gets the blockiness value formatted with two fractional digits.
        /// </summary>
        /// <returns>The formatted blockiness measurement.</returns>
        public string GetBlockinessString()
        {
            return blockiness.ToString("F2");
        }
        
        /// <summary>
        /// Gets the blurring value formatted with two fractional digits.
        /// </summary>
        /// <returns>The formatted blurring measurement.</returns>
        public string GetBlurringString()
        {
            return blurring.ToString("F2");
        }

        /// <summary>
        /// Gets the file modification time formatted as a date and time.
        /// </summary>
        /// <returns>The local date and time represented by the stored FILETIME value.</returns>
        public string GetFileTimeString()
        {
            return DateTime.FromFileTime((long)time).ToString();
        }

        /// <summary>
        /// Gets the image file size formatted in kilobytes with grouped digits.
        /// </summary>
        /// <returns>The formatted file size followed by the "KB" unit.</returns>
        public string GetFileSizeString()
        {
            StringBuilder builder = new StringBuilder();
            string str = (Math.Ceiling(size / 1024.0)).ToString();
            int start = str.Length % 3;
            switch (start)
            {
                case 0:
                    break;
                case 1:
                    builder.Append(str[0]);
                    builder.Append(" ");
                    break;
                case 2:
                    builder.Append(str[0]);
                    builder.Append(str[1]);
                    builder.Append(" ");
                    break;
            }
            for (int i = start; i < str.Length; i += 3)
            {
                builder.Append(str[i + 0]);
                builder.Append(str[i + 1]);
                builder.Append(str[i + 2]);
                builder.Append(" ");
            }
            builder.Append("KB");
            return builder.ToString();
        }

        /// <summary>
        /// Gets the directory portion of the image file path.
        /// </summary>
        /// <returns>The directory path without the final separator, or an empty string when no directory is present.</returns>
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
        /// Gets the image file name without its extension.
        /// </summary>
        /// <returns>The file name portion of the image path without the extension.</returns>
        public string GetFileNameWithoutExtensionString()
        {
            return System.IO.Path.GetFileNameWithoutExtension(path);
        }
    }
}
