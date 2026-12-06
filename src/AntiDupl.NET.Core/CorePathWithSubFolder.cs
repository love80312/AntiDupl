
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
    /// Represents a search path and whether its subdirectories are included.
    /// </summary>
    public class CorePathWithSubFolder
    {
        /// <summary>
        /// Gets or sets whether subdirectories under the path are included.
        /// </summary>
        public bool enableSubFolder;

        /// <summary>
        /// Gets or sets the directory path.
        /// </summary>
        public string path;

        /// <summary>
        /// Initializes an empty path entry.
        /// </summary>
        public CorePathWithSubFolder()
        {
        }

        /// <summary>
        /// Initializes a path entry with the specified directory and subdirectory setting.
        /// </summary>
        /// <param name="path">The directory path.</param>
        /// <param name="enableSubFolder">Whether subdirectories are included.</param>
        public CorePathWithSubFolder(string path, bool enableSubFolder)
        {
            this.path = path;
            this.enableSubFolder = enableSubFolder;
        }

        /// <summary>
        /// Initializes a path entry by copying another path entry.
        /// </summary>
        /// <param name="pathWithSubFolder">The path entry to copy.</param>
        public CorePathWithSubFolder(CorePathWithSubFolder pathWithSubFolder)
        {
            enableSubFolder = pathWithSubFolder.enableSubFolder;
            path = pathWithSubFolder.path;
        }

        /// <summary>
        /// Initializes the managed path entry from a native path structure.
        /// </summary>
        /// <param name="pathWithSubFolder">The native path structure to convert.</param>
        public CorePathWithSubFolder(ref CoreDll.adPathWithSubFolderW pathWithSubFolder)
        {
            enableSubFolder = pathWithSubFolder.enableSubFolder != CoreDll.FALSE;
            path = pathWithSubFolder.path;
        }

        /// <summary>
        /// Copies this managed path entry into a native path structure.
        /// </summary>
        /// <param name="pathWithSubFolder">The native structure that receives the values.</param>
        public void ConvertTo(ref CoreDll.adPathWithSubFolderW pathWithSubFolder)
        {
            pathWithSubFolder.enableSubFolder = enableSubFolder ? CoreDll.TRUE : CoreDll.FALSE;
            pathWithSubFolder.path = path;
        }

        /// <summary>
        /// Creates an independent copy of this path entry.
        /// </summary>
        /// <returns>A new path entry containing the same path and subdirectory setting.</returns>
        public CorePathWithSubFolder Clone()
        {
            return new CorePathWithSubFolder(this);
        }

        /// <summary>
        /// Determines whether another path entry has the same path and subdirectory setting.
        /// </summary>
        /// <param name="pathWithSubFolder">The path entry to compare with this object.</param>
        /// <returns>
        /// <see langword="true"/> when both values match; otherwise,
        /// <see langword="false"/>.
        /// </returns>
        public bool Equals(CorePathWithSubFolder pathWithSubFolder)
        {
            return
                enableSubFolder == pathWithSubFolder.enableSubFolder &&
                path == pathWithSubFolder.path;
        }
    }
}
