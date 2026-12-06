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
using System.Runtime.InteropServices;
using System.Reflection;
using System.Diagnostics;

using System.ComponentModel;
namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Loads a native dynamic library and binds its exported functions to managed delegates.
    /// </summary>
    public class DynamicModule : IDisposable
    {
        /// <summary>
        /// Marks a delegate field that should be bound to an exported native function.
        /// </summary>
        [AttributeUsage(AttributeTargets.Field, Inherited = false)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1034:NestedTypesShouldNotBeVisible", Justification = "This public marker is an intentional extension point for subclasses that bind additional native exports.")]
        public sealed class DynamicModuleApiAttribute : Attribute
        {
        }

        /// <summary>
        /// Performs the dynamic module operation exposed by this type.
        /// </summary>
        public DynamicModule(string fileName)
        {
            if (string.IsNullOrWhiteSpace(fileName))
                throw new ArgumentException("A native library file name is required.", nameof(fileName));

            m_fileName = fileName;
            m_module = LoadLibrary(m_fileName);
            if (m_module == IntPtr.Zero)
                throw new DllNotFoundException(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "Can't load {0} dynamic library (Win32 error {1}).", m_fileName, Marshal.GetLastWin32Error()));

            FieldInfo[] fields = GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            foreach (FieldInfo field in fields)
            {
                if (field.GetCustomAttributes(typeof(DynamicModuleApiAttribute), false).Length == 0)
                    continue;
                try
                {
                    IntPtr address = GetProcAddress(m_module, field.Name);
                    if (address == IntPtr.Zero)
                        continue;
                    Delegate nativeDelegate = Marshal.GetDelegateForFunctionPointer(address, field.FieldType);
                    field.SetValue(this, nativeDelegate);
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException ||
                    ex is MemberAccessException || ex is MarshalDirectiveException || ex is TypeLoadException)
                {
                    Trace.TraceError(ex.ToString());
                }
            }
        }

        /// <summary>Releases the native module if the instance is finalized.</summary>
        ~DynamicModule()
        {
            Dispose(false);
        }

        /// <summary>Releases the native resources owned by this instance.</summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>Releases the operating-system resources owned by this instance.</summary>
        /// <param name="disposing">True when called by Dispose; false when called by the finalizer.</param>
        protected virtual void Dispose(bool disposing)
        {
            IntPtr module = m_module;
            if (module == IntPtr.Zero)
                return;

            m_module = IntPtr.Zero;
            if (!FreeLibrary(module))
            {
                int error = Marshal.GetLastWin32Error();
                Trace.TraceError(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "FreeLibrary failed for {0} (Win32 error {1}).", m_fileName, error));
            }
        }

        /// <summary>
        /// Gets or sets the file name value.
        /// </summary>
        public string FileName { get { return m_fileName; } }

        /************************************ Private Members: ************************************/

        private IntPtr m_module = IntPtr.Zero;
        private string m_fileName;

        [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
        [DllImport("kernel32.dll", EntryPoint = "LoadLibraryW", ExactSpelling = true,
            CharSet = CharSet.Unicode, CallingConvention = CallingConvention.Winapi, SetLastError = true)]
        private static extern IntPtr LoadLibrary([MarshalAs(UnmanagedType.LPWStr)] string moduleName);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("kernel32.dll", EntryPoint = "FreeLibrary", ExactSpelling = true,
            CallingConvention = CallingConvention.Winapi, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FreeLibrary(IntPtr module);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA2101:SpecifyMarshalingForPInvokeStringArguments", Justification = "GetProcAddress is the Win32 ANSI export-name API; LPStr is intentional and required to preserve native export lookup semantics.")]
        [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", ExactSpelling = true,
            CharSet = CharSet.Ansi, CallingConvention = CallingConvention.Winapi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, [MarshalAs(UnmanagedType.LPStr)] string functionName);
    }
}
