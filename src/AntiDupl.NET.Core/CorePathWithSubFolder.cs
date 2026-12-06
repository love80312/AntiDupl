/*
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
    /// Represents the core path with sub folder type.
    /// </summary>
    public class CorePathWithSubFolder
    {
        /// <summary>
        /// Indicates whether the path includes its subdirectories.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public bool enableSubFolder;
        /// <summary>
        /// Stores the directory path.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1051:DoNotDeclareVisibleInstanceFields", Justification = "Retained as public mutable fields for source and binary compatibility with the established managed API.")]
        public string path;
         
        /// <summary>
        /// Represents a directory path and whether its subdirectories are included.
        /// </summary>
        public CorePathWithSubFolder()
        {
        }

        /// <summary>
        /// Represents a directory path and whether its subdirectories are included.
        /// </summary>
        public CorePathWithSubFolder(string path, bool enableSubFolder)
        {
            this.path = path;
            this.enableSubFolder = enableSubFolder;
        }

        /// <summary>
        /// Represents a directory path and whether its subdirectories are included.
        /// </summary>
        public CorePathWithSubFolder(CorePathWithSubFolder pathWithSubFolder)
        {
            ArgumentNullException.ThrowIfNull(pathWithSubFolder);
enableSubFolder = pathWithSubFolder.enableSubFolder;
            path = pathWithSubFolder.path;
        }

        /// <summary>
        /// Represents a directory path and whether its subdirectories are included.
        /// </summary>
        public CorePathWithSubFolder(ref CoreDll.adPathWithSubFolderW pathWithSubFolder)
        {
            enableSubFolder = pathWithSubFolder.enableSubFolder != CoreDll.FALSE;
            path = pathWithSubFolder.path;
        }

        /// <summary>
        /// Copies the managed values into the corresponding native structure.
        /// </summary>
        public void ConvertTo(ref CoreDll.adPathWithSubFolderW pathWithSubFolder)
        {
            pathWithSubFolder.enableSubFolder = enableSubFolder ? CoreDll.TRUE : CoreDll.FALSE;
            pathWithSubFolder.path = path;
        }

        /// <summary>
        /// Creates and returns a copy of this instance.
        /// </summary>
        public CorePathWithSubFolder Clone()
        {
            return new CorePathWithSubFolder(this);
        }

        /// <summary>
        /// Determines whether the supplied object has equivalent values.
        /// </summary>
        public bool Equals(CorePathWithSubFolder pathWithSubFolder)
        {
            ArgumentNullException.ThrowIfNull(pathWithSubFolder);
            return
                enableSubFolder == pathWithSubFolder.enableSubFolder &&
                path == pathWithSubFolder.path;
        }
    }
}
