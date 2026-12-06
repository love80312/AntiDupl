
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
using System.IO;
using System.Xml;
using System.Xml.Serialization;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Represents the application version used to check compatibility
    /// between the managed application and the native core.
    /// </summary>
    public class Version
    {
        /// <summary>
        /// Gets the major application version component.
        /// </summary>
        public int major;

        /// <summary>
        /// Gets the minor application version component.
        /// </summary>
        public int minor;

        /// <summary>
        /// Gets the release application version component.
        /// </summary>
        public int release;

        /// <summary>
        /// Initializes the version components from the application version
        /// string provided by <see cref="External.Version"/>.
        /// </summary>
        public Version()
        {
            string[] versions = External.Version.Split('.');
            major = Convert.ToInt32(versions[0]);
            minor = Convert.ToInt32(versions[1]);
            release = Convert.ToInt32(versions[2]);
        }

        /// <summary>
        /// Loads an application version object from an XML stream.
        /// </summary>
        /// <param name="stream">The stream containing the serialized version.</param>
        /// <returns>
        /// The deserialized version, or <see langword="null"/> if deserialization fails.
        /// </returns>
        static public Version LoadXml(Stream stream)
        {
            try
            {
                XmlSerializer xmlSerializer = new XmlSerializer(typeof(Version));
                Version version = (Version)xmlSerializer.Deserialize(stream);
                return version;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Serializes this version object to an XML file.
        /// </summary>
        /// <param name="fileName">The destination XML file path.</param>
        public void SaveXml(string fileName)
        {
            try
            {
                TextWriter writer = new StreamWriter(fileName);
                XmlSerializer xmlSerializer = new XmlSerializer(typeof(Version));
                xmlSerializer.Serialize(writer, this);
            }
            catch
            {
            }
        }

        /// <summary>
        /// Returns the version components separated by periods.
        /// </summary>
        /// <returns>The formatted major.minor.release version string.</returns>
        public override string ToString()
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(major.ToString());
            builder.Append(".");
            builder.Append(minor.ToString());
            builder.Append(".");
            builder.Append(release.ToString());
            return builder.ToString();
        }

        /// <summary>
        /// Compares two application versions in major, minor, and release order.
        /// </summary>
        /// <param name="v1">The first version to compare.</param>
        /// <param name="v2">The second version to compare.</param>
        /// <returns>
        /// A negative value if <paramref name="v1"/> is older,
        /// zero if the versions are equal, or a positive value if
        /// <paramref name="v1"/> is newer.
        /// </returns>
        static public int Compare(Version v1, Version v2)
        {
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
        /// Determines whether the specified native core version is compatible
        /// with the current application version.
        /// </summary>
        /// <param name="coreVersion">The version reported by the native core.</param>
        /// <returns>
        /// <see langword="true"/> if the major, minor, and release components match;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        static public bool Compatible(CoreVersion coreVersion)
        {
            Version version = new Version();
            return
                version.major == coreVersion.major &&
                version.minor == coreVersion.minor &&
                version.release == coreVersion.release;
        }
    }
}
