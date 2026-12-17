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
using System.Text;
using System.Drawing;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the core group type.
    /// </summary>
    public class CoreGroup
    {
        /// <summary>
        /// Stores the native identifier of this image group.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int id;
        /// <summary>
        /// Contains the image records belonging to this group.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreImageInfo[] images;

        /// <summary>
        /// Performs the size operation exposed by this type.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public Size sizeMax = new Size(0, 0);

        /// <summary>
        /// Represents a group of related image records returned by the comparison engine.
        /// </summary>
        public CoreGroup(ref CoreDll.adGroup group, CoreLib core)
        {
            ArgumentNullException.ThrowIfNull(core);
            long nativeId = group.id.ToInt64();
            long nativeSize = group.size.ToInt64();
            if (nativeId < 0 || nativeId > int.MaxValue)
                throw new InvalidOperationException("The native image-group identifier is outside the supported range.");
            if (nativeSize < 0 || nativeSize > uint.MaxValue)
                throw new InvalidOperationException("The native image-group size is outside the supported range.");

            id = (int)nativeId;
            images = core.GetImageInfo(id, 0, (uint)nativeSize);
            if (images == null)
                throw new InvalidOperationException("The native image-group query returned a null image list.");

            for (int i = 0; i < images.Length; ++i)
            {
                CoreImageInfo image = images[i] ?? throw new InvalidOperationException("The native image-group query returned an empty image record.");
                if (image.width > int.MaxValue || image.height > int.MaxValue)
                    throw new InvalidOperationException("The native image dimensions exceed the supported display-size range.");

                sizeMax.Width = Math.Max(sizeMax.Width, (int)image.width);
                sizeMax.Height = Math.Max(sizeMax.Height, (int)image.height);
            }
        }
    }
}
