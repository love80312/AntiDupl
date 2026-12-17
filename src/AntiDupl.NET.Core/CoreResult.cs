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
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the core result type.
    /// </summary>
    public class CoreResult
    {
        /// <summary>
        /// Stores the kind of result, such as an image defect or a duplicate pair.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreDll.ResultType type;
        /// <summary>
        /// Stores the first image record associated with the result.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreImageInfo first;
        /// <summary>
        /// Stores the second image record associated with the result.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreImageInfo second;
        /// <summary>
        /// Stores the defect classification reported by the core.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreDll.DefectType defect;
        /// <summary>
        /// Stores the image difference value reported by the comparison engine.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public double difference;
        /// <summary>
        /// Stores the transform relating the images. The value -1 means that the pair is
        /// retained but no single direction is reliable enough to report.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreDll.TransformType transform;
        /// <summary>
        /// Stores the identifier of the result group.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int group;
        /// <summary>
        /// Stores the number of images in the result group.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int groupSize;
        /// <summary>
        /// Stores the suggested action associated with the result.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreDll.HintType hint;

        /// <summary>
        /// Represents a defect or duplicate-image result returned by the core.
        /// </summary>
        public CoreResult(ref CoreDll.adResultW result)
        {
            ArgumentNullException.ThrowIfNull(result);

            type = result.type;
            first = new CoreImageInfo(ref result.first);
            second = new CoreImageInfo(ref result.second);
            defect = result.defect;
            difference = result.difference;
            transform = result.transform;
            long nativeGroup = result.group.ToInt64();
            long nativeGroupSize = result.groupSize.ToInt64();
            if (nativeGroup < -1 || nativeGroup > int.MaxValue)
                throw new InvalidOperationException("The native result group identifier is outside the supported range.");
            if (nativeGroupSize < -1 || nativeGroupSize > int.MaxValue)
                throw new InvalidOperationException("The native result group size is outside the supported range.");

            group = (int)nativeGroup;
            groupSize = (int)nativeGroupSize;
            hint = result.hint;
        }
    }
}
