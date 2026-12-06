
﻿using System;
using System.Runtime.InteropServices;
using AntiDupl.NET.Core.Enums;

namespace AntiDupl.NET.Core.Original
{
    /// <summary>
    /// Describes a bitmap buffer exchanged between managed code and the
    /// native AntiDupl core.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct AdBitmap
    {
        /// <summary>
        /// Gets or sets the bitmap width in pixels.
        /// </summary>
        public uint width;

        /// <summary>
        /// Gets or sets the bitmap height in pixels.
        /// </summary>
        public uint height;

        /// <summary>
        /// Gets or sets the number of bytes between the starts of consecutive rows.
        /// </summary>
        public int stride;

        /// <summary>
        /// Gets or sets the pixel format used by the bitmap buffer.
        /// </summary>
        public PixelFormatType format;

        /// <summary>
        /// Gets or sets the pointer to the bitmap pixel data.
        /// </summary>
        public IntPtr data;
    }
}
