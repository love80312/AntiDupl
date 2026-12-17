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
    /// Represents the core status type.
    /// </summary>
    public class CoreStatus
    {
        /// <summary>
        /// Stores the current state of the worker thread.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public CoreDll.StateType state;
        /// <summary>
        /// Stores the path currently being processed by the worker thread.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public string path;
        /// <summary>
        /// Stores the current progress value reported by the worker thread.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int current;
        /// <summary>
        /// Stores the total progress value reported by the worker thread.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int total;

        /// <summary>
        /// Represents the current state and progress information of a core worker thread.
        /// </summary>
        public CoreStatus(ref CoreDll.adStatusW status)
        {
            state = status.state;
            path = status.path;
            ulong nativeCurrent = status.current.ToUInt64();
            ulong nativeTotal = status.total.ToUInt64();

            if (nativeTotal == 0)
            {
                current = 0;
                total = 0;
            }
            else if (nativeTotal > int.MaxValue)
            {
                // Keep the displayed ratio when the native size_t counters exceed
                // the Int32 range used by WinForms progress controls.
                nativeCurrent = Math.Min(nativeCurrent, nativeTotal);
                current = nativeCurrent >= nativeTotal
                    ? int.MaxValue
                    : (int)((double)nativeCurrent / nativeTotal * int.MaxValue);
                total = int.MaxValue;
            }
            else
            {
                nativeCurrent = Math.Min(nativeCurrent, nativeTotal);
                current = checked((int)nativeCurrent);
                total = checked((int)nativeTotal);
            }
        }
    }
}
