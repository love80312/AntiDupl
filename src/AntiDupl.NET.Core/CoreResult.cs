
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
using System.Text;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents one result returned by the AntiDupl core, including
    /// defect information or a pair of compared images.
    /// </summary>
    public class CoreResult
    {
        /// <summary>
        /// Gets or sets the type of result.
        /// </summary>
        public CoreDll.ResultType type;

        /// <summary>
        /// Gets or sets the first image associated with the result.
        /// </summary>
        public CoreImageInfo first;

        /// <summary>
        /// Gets or sets the second image associated with the result.
        /// </summary>
        public CoreImageInfo second;

        /// <summary>
        /// Gets or sets the detected defect type.
        /// </summary>
        public CoreDll.DefectType defect;

        /// <summary>
        /// Gets or sets the measured difference between the compared images.
        /// </summary>
        public double difference;

        /// <summary>
        /// Gets or sets the transformation identified by the comparison.
        /// </summary>
        public CoreDll.TransformType transform;

        /// <summary>
        /// Gets or sets the identifier of the group containing this result.
        /// </summary>
        public int group;

        /// <summary>
        /// Gets or sets the number of images in the associated group.
        /// </summary>
        public int groupSize;

        /// <summary>
        /// Gets or sets the hint associated with this result.
        /// </summary>
        public CoreDll.HintType hint;

        /// <summary>
        /// Initializes a managed result from a native result structure.
        /// </summary>
        /// <param name="result">The native result structure to convert.</param>
        public CoreResult(ref CoreDll.adResultW result)
        {
            type = result.type;
            first = new CoreImageInfo(ref result.first);
            second = new CoreImageInfo(ref result.second);
            defect = result.defect;
            difference = result.difference;
            transform = result.transform;
            group = result.group.ToInt32();
            groupSize = result.groupSize.ToInt32();
            hint = result.hint;
        }
    }
}
