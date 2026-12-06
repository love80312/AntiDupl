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

using System.Globalization;
namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the core version type.
    /// </summary>
    public class CoreVersion
    {
        /// <summary>
        /// Stores the major version number.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public Int32 major;
        /// <summary>
        /// Stores the minor version number.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public Int32 minor;
        /// <summary>
        /// Stores the release version number.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public Int32 release;
        /// <summary>
        /// Stores the revision version number.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public Int32 revision;

        /// <summary>
        /// Represents the version components reported by a native library.
        /// </summary>
        public CoreVersion(sbyte[] buffer)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            string[] versions = Parse(buffer).Split('.');
            major = versions.Length > 0 ? Convert.ToInt32(versions[0], CultureInfo.InvariantCulture) : -1;
            minor = versions.Length > 1 ? Convert.ToInt32(versions[1], CultureInfo.InvariantCulture) : -1;
            release = versions.Length > 2 ? Convert.ToInt32(versions[2], CultureInfo.InvariantCulture) : -1;
            revision = versions.Length > 3 ? Convert.ToInt32(versions[3], CultureInfo.InvariantCulture) : -1;
        }
        
        /// <summary>
        /// Returns a string representation of this instance.
        /// </summary>
        public override string ToString()
        {
            StringBuilder builder = new StringBuilder();
            bool already = false;
            if (major >= 0)
            {
                builder.Append(major);
                already = true;
            }
            if (minor >= 0)
            {
                if(already)
                    builder.Append('.');
                builder.Append(minor);
                already = true;
            }
            if (release >= 0)
            {
                if (already)
                    builder.Append('.');
                builder.Append(release);
                already = true;
            }
            if(revision >= 0)
            {
                if (already)
                    builder.Append('.');
                builder.Append(revision);
            }
            return builder.ToString();
        }

        private static string Parse(sbyte[] buffer)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < buffer.Length; ++i)
            {
                if(buffer[i] == 0)
                    break;
                builder.Append(Convert.ToChar(buffer[i]));
            }
            return builder.ToString();
        }
    }
}
