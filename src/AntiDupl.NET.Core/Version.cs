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
using System.IO;
using System.Xml;
using System.Xml.Serialization;

using System.Globalization;
namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the application version and provides version comparison and compatibility helpers.
    /// </summary>
    public class Version
    {
        /// <summary>
        /// Stores the major value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int major;
        /// <summary>
        /// Stores the minor value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int minor;
        /// <summary>
        /// Stores the release value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public int release;

        /// <summary>
        /// Initializes a new instance of the Version type.
        /// </summary>
        public Version()
        {
            string[] versions = External.Version.Split('.');
            major = Convert.ToInt32(versions[0], CultureInfo.InvariantCulture);
            minor = Convert.ToInt32(versions[1], CultureInfo.InvariantCulture);
            release = Convert.ToInt32(versions[2], CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Loads xml using the core library.
        /// </summary>
        static public Version LoadXml(Stream stream)
        {
            try
            {
                ArgumentNullException.ThrowIfNull(stream);
                XmlSerializer xmlSerializer = new XmlSerializer(typeof(Version));
                XmlReaderSettings settings = new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null,
                    CloseInput = false
                };
                using XmlReader reader = XmlReader.Create(stream, settings);
                return xmlSerializer.Deserialize(reader) as Version;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is XmlException ||
                ex is IOException || ex is ArgumentException || ex is NotSupportedException)
            {
                return null;
            }
        }

        /// <summary>
        /// Saves xml using the core library.
        /// </summary>
        public void SaveXml(string fileName)
        {
            try
            {
                using TextWriter writer = new StreamWriter(fileName);
                XmlSerializer xmlSerializer = new XmlSerializer(typeof(Version));
                xmlSerializer.Serialize(writer, this);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is ArgumentException || ex is InvalidOperationException || ex is NotSupportedException)
            {
                // Saving a profile version is best-effort; the caller retains the in-memory value.
            }
        }

        /// <summary>
        /// Returns a string representation of this instance.
        /// </summary>
        public override string ToString()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(major);
            builder.Append('.');
            builder.Append(minor);
            builder.Append('.');
            builder.Append(release);
            return builder.ToString();
        }

        /// <summary>
        /// Compares the supplied version values in major, minor, and release order.
        /// </summary>
        static public int Compare(Version v1, Version v2)
        {
            ArgumentNullException.ThrowIfNull(v1);
            ArgumentNullException.ThrowIfNull(v2);
            if (v1.major == v2.major)
            {
                if (v1.minor == v2.minor)
                {
                    return v1.release - v2.release;
                }
                else
                    return v1.minor - v2.minor;
            }
            else
                return v1.major - v2.major;
        }

        /// <summary>
        /// Determines whether the supplied native core version is compatible with this application version.
        /// </summary>
        static public bool Compatible(CoreVersion coreVersion)
        {
            ArgumentNullException.ThrowIfNull(coreVersion);
            Version version = new Version();
            return
                version.major == coreVersion.major &&
                version.minor == coreVersion.minor &&
                version.release == coreVersion.release;
        }
    }
}
