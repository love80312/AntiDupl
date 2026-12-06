using System;
using System.Runtime.InteropServices;
using AntiDupl.NET.Core.Enums;

namespace AntiDupl.NET.Core.Original
{
    /// <summary>
    /// Represents the native ad bitmap data structure for interoperation with AntiDupl.dll.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1815:OverrideEqualsAndOperatorEqualsOnValueTypes", Justification = "AdBitmap is a raw native pixel-buffer descriptor; equality is not part of its interop contract.")]
    public struct AdBitmap
    {
        /// <summary>
        /// Stores the width value.
        /// </summary>
        public uint width;
        /// <summary>
        /// Stores the height value.
        /// </summary>
        public uint height;
        /// <summary>
        /// Stores the stride value.
        /// </summary>
        public int stride;
        /// <summary>
        /// Stores the format value.
        /// </summary>
        public PixelFormatType format;
        /// <summary>
        /// Stores the data value.
        /// </summary>
        public IntPtr data;
    }
}