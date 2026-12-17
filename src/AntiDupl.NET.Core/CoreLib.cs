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
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

using AntiDupl.NET.Core.Enums;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Provides the managed interface to the AntiDupl native engine.
    /// </summary>
    public class CoreLib : IDisposable
    {
        private const uint VERSION_SIZE = 40;
        private const uint PAGE_SIZE = 16;

        private IntPtr m_handle = IntPtr.Zero;
        private CoreDll m_dll;

        //-----------Native interop helpers-----------------------------------------

        private static IntPtr PinArray<T>(T[] array, out GCHandle handle)
        {
            if (array == null || array.Length == 0)
                throw new ArgumentException("A non-empty array is required for native interoperation.", nameof(array));

            handle = GCHandle.Alloc(array, GCHandleType.Pinned);
            return handle.AddrOfPinnedObject();
        }

        private static uint ToUInt32Checked(UIntPtr value, string valueName)
        {
            ulong rawValue = value.ToUInt64();
            if (rawValue > uint.MaxValue)
                throw new InvalidOperationException($"The native {valueName} value ({rawValue}) exceeds the supported 32-bit range.");
            return (uint)rawValue;
        }

        private static UIntPtr GetMaximumNativeSize()
        {
            return UIntPtr.Size == 8 ? new UIntPtr(ulong.MaxValue) : new UIntPtr(uint.MaxValue);
        }

        private static void EnsureNativeSuccess(Error error, string operation)
        {
            if (error != Error.Ok)
                throw new InvalidOperationException($"The AntiDupl native operation '{operation}' failed: {error}.");
        }

        //-----------Public functions----------------------------------------------

        /// <summary>
        /// Initializes the managed engine wrapper using the specified user data directory.
        /// </summary>
        public CoreLib(string userPath)
        {
            if (string.IsNullOrWhiteSpace(userPath))
                throw new ArgumentException("A user data directory is required.", nameof(userPath));

            try
            {
                m_dll = new CoreDll();
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is BadImageFormatException ||
                ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
            {
                throw new InvalidOperationException("Can't load the AntiDupl core library.", ex);
            }

            try
            {
                CoreVersion coreVersion = GetVersion(CoreDll.VersionType.AntiDupl);
                if (coreVersion == null)
                    throw new InvalidOperationException("The AntiDupl core library version could not be read.");
                if (!Version.Compatible(coreVersion))
                    throw new InvalidOperationException("Incompatible core library version!");

                m_handle = m_dll.adCreateW(userPath);
                if (m_handle == IntPtr.Zero)
                    throw new InvalidOperationException("The AntiDupl core engine could not be created. Check the user data directory and native library initialization.");
            }
            catch
            {
                m_dll.Dispose();
                m_dll = null;
                throw;
            }
        }

        /// <summary>
        /// Releases resources when an instance of CoreLib is finalized.
        /// </summary>
        ~CoreLib()
        {
            Dispose(false);
        }

        /// <summary>
        /// Releases the native resources owned by this instance.
        /// </summary>
        public void Release()
        {
            ReleaseEngine();
        }

        /// <summary>Releases managed and native resources owned by this instance.</summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>Releases the native engine and, when requested, the managed DLL wrapper.</summary>
        /// <param name="disposing">True for explicit disposal; false for finalization.</param>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:DoNotCatchGeneralExceptionTypes", Justification = "The finalizer must not allow an unexpected managed exception from native engine release to escape and terminate the process. The exception is recorded and the native module is retained for process lifetime.")]
        protected virtual void Dispose(bool disposing)
        {
            if (disposing)
            {
                // Do not unload the native module when the engine could not be released:
                // the engine may still execute code from that module.
                ReleaseEngine();
                if (m_dll != null)
                {
                    m_dll.Dispose();
                    m_dll = null;
                }
            }
            else
            {
                try
                {
                    ReleaseEngine();
                }
                catch (Exception exception)
                {
                    // No managed exception may escape a finalizer. Retain the native
                    // module because the engine may still be executing inside it.
                    RetainNativeModuleAfterFinalizerFailure(exception);
                }
            }
        }

        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:DoNotCatchGeneralExceptionTypes", Justification = "Diagnostic listeners are external code; a listener exception must not escape the finalizer failure path.")]
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA1816:Call GC.SuppressFinalize correctly", Justification = "The owned CoreDll wrapper must not finalize and unload the native module after engine release failed. This intentional process-lifetime leak prevents unloading code that may still be executing.")]
        private void RetainNativeModuleAfterFinalizerFailure(Exception exception)
        {
            // Never unload a module if the native engine could still be alive.
            // This intentionally trades a process-lifetime native-module leak for safety.
            try
            {
                Trace.TraceError("AntiDupl finalizer could not release the native engine: {0}", exception);
            }
            catch (Exception)
            {
                // A user-provided trace listener must not be able to terminate finalization.
            }

            if (m_dll != null)
                GC.SuppressFinalize(m_dll);
        }

        private void ReleaseEngine()
        {
            if (m_dll == null || m_handle == IntPtr.Zero)
                return;

            IntPtr handle = m_handle;
            Error result = m_dll.adRelease(handle);
            if (result == Error.AccessDenied)
            {
                if (!Stop())
                    throw new InvalidOperationException("The AntiDupl engine is busy and could not be stopped before release.");

                // The native stop request is cooperative. Wait for its worker threads
                // to return to the idle state before trying to destroy the engine.
                const int MaximumReleaseAttempts = 200;
                for (int attempt = 0; attempt < MaximumReleaseAttempts && result == Error.AccessDenied; ++attempt)
                {
                    Thread.Sleep(10);
                    result = m_dll.adRelease(handle);
                }
            }

            if (result != Error.Ok)
                throw new InvalidOperationException($"The AntiDupl native engine could not be released: {result}.");

            m_handle = IntPtr.Zero;
        }

        /// <summary>
        /// Returns the version.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:DoNotCatchGeneralExceptionTypes", Justification = "Native version queries can fail through several marshaling and engine error paths; this API deliberately returns null to represent an unavailable version.")]
        public CoreVersion GetVersion(CoreDll.VersionType versionType)
        {
            try
            {
                sbyte[] versionB = new sbyte[VERSION_SIZE];
                IntPtr[] sizeB = new IntPtr[1];
                sizeB[0] = new IntPtr(VERSION_SIZE);
                GCHandle versionH = default;
                GCHandle sizeH = default;
                try
                {
                    versionH = GCHandle.Alloc(versionB, GCHandleType.Pinned);
                    sizeH = GCHandle.Alloc(sizeB, GCHandleType.Pinned);

                    IntPtr versionP = versionH.AddrOfPinnedObject();
                    IntPtr sizeP = sizeH.AddrOfPinnedObject();
                    if (m_dll.adVersionGet(versionType, versionP, sizeP) == Error.Ok)
                        return new CoreVersion(versionB);
                }
                finally
                {
                    if (sizeH.IsAllocated) sizeH.Free();
                    if (versionH.IsAllocated) versionH.Free();
                }
            }
            catch (Exception exception)
            {
                Trace.TraceError("AntiDupl version query failed: {0}", exception);
            }
            return null; 
        }

        /// <summary>
        /// Indicates whether the native engine handle has been initialized.
        /// </summary>
        public bool IsInited()
        {
            return m_handle != IntPtr.Zero;
        }

        /// <summary>
        /// Indicates whether the native engine is currently processing work.
        /// </summary>
        public bool IsWork()
        {
            CoreStatus status = StatusGet(CoreDll.ThreadType.Main, 0);
            if (status != null)
                return status.state != CoreDll.StateType.None;
            else
                return false;
        }

        /// <summary>
        /// Stops the active operation in the native core.
        /// </summary>
        public bool Stop()
        {
            return m_dll.adStop(m_handle) == Error.Ok;
        }

        /// <summary>
        /// Starts a search using the current core options.
        /// </summary>
        public bool Search()
        {
            return m_dll.adSearch(m_handle) == Error.Ok;
        }

        // Поддерживает ли ядро deep (DINOv2) поиск: есть ли экспорт adScanCandidatesW.
        // Старая AntiDupl.dll без нового экспорта даёт null — deep-режим должен быть отключён.
        /// <summary>
        /// Gets or sets the deep search supported value.
        /// </summary>
        public bool DeepSearchSupported
        {
            get
            {
                return m_dll != null && m_dll.adScanCandidatesW != null;
            }
        }

        // Scan-only поиск: ядро запускает TSearcher с текущими фильтрами и возвращает
        // список кандидатов (path/size/time) без collect/compare. Two-call паттерн:
        // первый вызов (size=0) выполняет скан и сообщает требуемое количество,
        // второй заполняет буфер. Блокирующий синхронный вызов — вызывать из фонового потока.
        /// <summary>
        /// Scans the configured paths and returns candidate file metadata without loading image data.
        /// </summary>
        public CoreCandidate[] ScanCandidates()
        {
            if (m_dll.adScanCandidatesW == null)
                return Array.Empty<CoreCandidate>();

            const int EntryChars = CoreDll.MAX_PATH_EX + 8; // path + size_t + time_t, expressed as wchar_t slots.
            IntPtr[] requiredCount = { IntPtr.Zero };
            GCHandle countHandle = default;
            try
            {
                IntPtr countPointer = PinArray(requiredCount, out countHandle);
                Error queryError = m_dll.adScanCandidatesW(m_handle, IntPtr.Zero, countPointer);
                if (queryError == Error.Ok)
                    return Array.Empty<CoreCandidate>();
                if (queryError != Error.OutputBufferIsTooSmall)
                    EnsureNativeSuccess(queryError, nameof(ScanCandidates));

                long nativeCount = requiredCount[0].ToInt64();
                if (nativeCount < 0 || nativeCount > int.MaxValue / EntryChars)
                    throw new InvalidOperationException("The native candidate scan returned an invalid candidate count.");
                if (nativeCount == 0)
                    return Array.Empty<CoreCandidate>();

                int count = checked((int)nativeCount);
                int totalCharacters = checked(count * EntryChars);
                char[] buffer = new char[totalCharacters];
                GCHandle bufferHandle = default;
                try
                {
                    IntPtr bufferPointer = PinArray(buffer, out bufferHandle);
                    requiredCount[0] = new IntPtr(count);
                    Error readError = m_dll.adScanCandidatesW(m_handle, bufferPointer, countPointer);
                    EnsureNativeSuccess(readError, nameof(ScanCandidates));

                    long returnedCountValue = requiredCount[0].ToInt64();
                    if (returnedCountValue < 0 || returnedCountValue > count)
                        throw new InvalidOperationException("The native candidate scan returned more records than the supplied buffer can hold.");

                    int returnedCount = checked((int)returnedCountValue);
                    CoreCandidate[] candidates = new CoreCandidate[returnedCount];
                    IntPtr basePointer = bufferPointer;
                    for (int i = 0; i < returnedCount; ++i)
                    {
                        int entryOffset = checked(i * EntryChars * sizeof(char));
                        IntPtr entryPointer = IntPtr.Add(basePointer, entryOffset);
                        string path = BufferToString(buffer, checked(i * EntryChars), CoreDll.MAX_PATH_EX);
                        if (string.IsNullOrEmpty(path))
                            throw new InvalidOperationException($"The native candidate record {i} contains an empty path.");

                        CoreCandidate candidate = new CoreCandidate
                        {
                            path = path,
                            size = unchecked((ulong)Marshal.ReadInt64(entryPointer, CoreDll.MAX_PATH_EX * sizeof(char))),
                            time = unchecked((ulong)Marshal.ReadInt64(entryPointer, (CoreDll.MAX_PATH_EX + 4) * sizeof(char)))
                        };
                        candidates[i] = candidate;
                    }
                    return candidates;
                }
                finally
                {
                    if (bufferHandle.IsAllocated) bufferHandle.Free();
                }
            }
            finally
            {
                if (countHandle.IsAllocated) countHandle.Free();
            }
        }

        /// <summary>
        /// Loads  using the core library.
        /// </summary>
        public bool Load(CoreDll.FileType fileType, string fileName, bool check)
        {
            return m_dll.adLoadW(m_handle, fileType, fileName, check ? CoreDll.TRUE : CoreDll.FALSE) == Error.Ok;
        }

        /// <summary>
        /// Saves  using the core library.
        /// </summary>
        public bool Save(CoreDll.FileType fileType, string fileName)
        {
            return m_dll.adSaveW(m_handle, fileType, fileName) == Error.Ok;
        }

        /// <summary>
        /// Clears  from the core library.
        /// </summary>
        public bool Clear(CoreDll.FileType fileType)
        {
            return m_dll.adClear(m_handle, fileType) == Error.Ok;
        }

        /// <summary>
        /// Sets the default options.
        /// </summary>
        public bool SetDefaultOptions()
        {
            return m_dll.adOptionsSet(m_handle, CoreDll.OptionsType.SetDefault, IntPtr.Zero) == Error.Ok;
        }

        /// <summary>
        /// Returns the statistic.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:DoNotCatchGeneralExceptionTypes", Justification = "Native statistics queries are best-effort and the established API reports failures by returning null.")]
        public CoreStatistic GetStatistic()
        {
            try
            {
                object statisticO = new CoreDll.adStatistic();
                byte[] statisticB = new byte[Marshal.SizeOf(statisticO)];
                GCHandle statisticH = GCHandle.Alloc(statisticB, GCHandleType.Pinned);
                try
                {
                    IntPtr statisticP = statisticH.AddrOfPinnedObject();
                    if (m_dll.adStatisticGet(m_handle, statisticP) == Error.Ok)
                    {
                        CoreDll.adStatistic statistic = (CoreDll.adStatistic)Marshal.PtrToStructure(statisticP, statisticO.GetType());
                        return new CoreStatistic(ref statistic);
                    }
                }
                finally
                {
                    statisticH.Free();
                }
            }
            catch (Exception exception)
            {
                Trace.TraceError("AntiDupl statistics query failed: {0}", exception);
            }
            return null;
        }

        /// <summary>
        /// Performs the status get operation exposed by this type.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:DoNotCatchGeneralExceptionTypes", Justification = "Native status queries are best-effort and the established API reports failures by returning null.")]
        public CoreStatus StatusGet(CoreDll.ThreadType threadType, int threadId)
        {
            try
            {
                object statusO = new CoreDll.adStatusW();
                byte[] statusB = new byte[Marshal.SizeOf(statusO)];
                GCHandle statusH = GCHandle.Alloc(statusB, GCHandleType.Pinned);
                try
                {
                    IntPtr statusP = statusH.AddrOfPinnedObject();
                    if (m_dll.adStatusGetW(m_handle, threadType, new IntPtr(threadId), statusP) == Error.Ok)
                    {
                        CoreDll.adStatusW statusW = (CoreDll.adStatusW)Marshal.PtrToStructure(statusP, statusO.GetType());
                        return new CoreStatus(ref statusW);
                    }
                }
                finally
                {
                    statusH.Free();
                }
            }
            catch (Exception exception)
            {
                Trace.TraceError("AntiDupl status query failed: {0}", exception);
            }
            return null;
        }

        /// <summary>
        /// Sorts the current result collection using the specified sort order.
        /// </summary>
        public bool SortResult(CoreDll.SortType sortType, bool increasing)
        {
            return m_dll.adResultSort(m_handle, sortType, increasing ? CoreDll.TRUE : CoreDll.FALSE) == Error.Ok;
        }

        /// <summary>
        /// Applies the requested action to the current result or target.
        /// </summary>
        public bool ApplyToResult(CoreDll.GlobalActionType globalActionType)
        {
            return m_dll.adResultApply(m_handle, globalActionType) == Error.Ok;
        }

        /// <summary>
        /// Applies the requested action to the current result or target.
        /// </summary>
        public bool ApplyToResult(CoreDll.LocalActionType localActionType, CoreDll.TargetType targetType)
        {
            return m_dll.adResultApplyTo(m_handle, localActionType, targetType) == Error.Ok;
        }

        /// <summary>
        /// Determines whether the requested action is currently available.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:DoNotCatchGeneralExceptionTypes", Justification = "The native availability query is best-effort and the established API reports interop failures as false.")]
        public bool CanApply(CoreDll.ActionEnableType actionEnableType)
        {
            try 
            {
                int[] enableB = new int[1];
                GCHandle enableH = GCHandle.Alloc(enableB, GCHandleType.Pinned);
                try
                {
                    IntPtr enableP = enableH.AddrOfPinnedObject();
                    if (m_dll.adCanApply(m_handle, actionEnableType, enableP) == Error.Ok)
                    {
                        return enableB[0] != CoreDll.FALSE;
                    }
                }
                finally 
                {
                    enableH.Free();
                }
            }
            catch (Exception exception)
            {
                Trace.TraceError("AntiDupl action-capability query failed: {0}", exception);
            }
            return false;
        }

        /// <summary>
        /// Renames the specified current image or image in a result group.
        /// </summary>
        public bool RenameCurrent(CoreDll.RenameCurrentType renameCurrentType, string newFileName)
        {
            return m_dll.adRenameCurrentW(m_handle, renameCurrentType, newFileName) == Error.Ok;
        }

        /// <summary>
        /// Moves the current image group to the specified directory.
        /// </summary>
        public bool MoveCurrentGroup(string directory)
        {
            return m_dll.adMoveCurrentGroupW(m_handle, directory) == Error.Ok;
        }

        /// <summary>
        /// Renames the specified current image or image in a result group.
        /// </summary>
        public bool RenameCurrentGroupAs(string fileName)
        {
            return m_dll.adRenameCurrentGroupAsW(m_handle, fileName) == Error.Ok;
        }

        /// <summary>
        /// Returns the result.
        /// </summary>
        public CoreResult[] GetResult(uint startFrom, uint size)
        {
            if (size == 0)
                return Array.Empty<CoreResult>();

            uint resultSize = GetResultSize();
            if (startFrom >= resultSize)
                return Array.Empty<CoreResult>();

            uint requestedTotal = Math.Min(resultSize - startFrom, size);
            if (requestedTotal > int.MaxValue)
                throw new InvalidOperationException("The result collection is too large for a managed array.");

            object resultObject = new CoreDll.adResultW();
            int sizeOfResult = Marshal.SizeOf(resultObject);
            int pageCapacity = checked((int)Math.Min(PAGE_SIZE, requestedTotal));
            byte[] buffer = new byte[checked(sizeOfResult * pageCapacity)];
            UIntPtr[] pStartFrom = new UIntPtr[1];
            UIntPtr[] pSize = new UIntPtr[1];
            List<CoreResult> results = new List<CoreResult>(checked((int)requestedTotal));

            GCHandle startHandle = default;
            GCHandle sizeHandle = default;
            GCHandle bufferHandle = default;
            try
            {
                IntPtr startPointer = PinArray(pStartFrom, out startHandle);
                IntPtr sizePointer = PinArray(pSize, out sizeHandle);
                IntPtr bufferPointer = PinArray(buffer, out bufferHandle);

                uint copied = 0;
                while (copied < requestedTotal)
                {
                    uint pageRequest = Math.Min(PAGE_SIZE, requestedTotal - copied);
                    pStartFrom[0] = new UIntPtr(checked(startFrom + copied));
                    pSize[0] = new UIntPtr(pageRequest);

                    Error error = m_dll.adResultGetW(m_handle, startPointer, bufferPointer, sizePointer);
                    EnsureNativeSuccess(error, nameof(GetResult));

                    uint pageCount = ToUInt32Checked(pSize[0], "result page count");
                    if (pageCount > pageRequest)
                        throw new InvalidOperationException("The native result API returned more records than the supplied buffer can hold.");
                    if (pageCount == 0)
                        break;

                    for (uint i = 0; i < pageCount; ++i)
                    {
                        int offset = checked((int)(i * (uint)sizeOfResult));
                        IntPtr recordPointer = IntPtr.Add(bufferPointer, offset);
                        CoreDll.adResultW result = (CoreDll.adResultW)Marshal.PtrToStructure(recordPointer, resultObject.GetType());
                        results.Add(new CoreResult(ref result));
                    }

                    copied = checked(copied + pageCount);
                    if (pageCount < pageRequest)
                        break;
                }
            }
            finally
            {
                if (bufferHandle.IsAllocated) bufferHandle.Free();
                if (sizeHandle.IsAllocated) sizeHandle.Free();
                if (startHandle.IsAllocated) startHandle.Free();
            }

            if (results.Count != requestedTotal)
                throw new InvalidOperationException("The native GetResult API returned an incomplete page sequence.");

            return results.ToArray();
        }

        /// <summary>
        /// Returns the result size.
        /// </summary>
        public uint GetResultSize()
        {
            UIntPtr[] startFrom = new UIntPtr[1];
            startFrom[0] = GetMaximumNativeSize();
            GCHandle startHandle = default;
            try
            {
                IntPtr startPointer = PinArray(startFrom, out startHandle);
                Error error = m_dll.adResultGetW(m_handle, startPointer, new IntPtr(1), new IntPtr(1));
                if (error == Error.InvalidStartPosition)
                    return ToUInt32Checked(startFrom[0], "result count");

                EnsureNativeSuccess(error, nameof(GetResultSize));
                return 0;
            }
            finally
            {
                if (startHandle.IsAllocated) startHandle.Free();
            }
        }

        /// <summary>
        /// Sets the selection.
        /// </summary>
        public bool SetSelection(uint startFrom, uint size, bool value)
        {
            UIntPtr[] pStartFrom = { new UIntPtr(startFrom) };
            GCHandle startHandle = default;
            try
            {
                IntPtr startPointer = PinArray(pStartFrom, out startHandle);
                return m_dll.adSelectionSet(m_handle, startPointer, new UIntPtr(size),
                    value ? CoreDll.TRUE : CoreDll.FALSE) == Error.Ok;
            }
            finally
            {
                if (startHandle.IsAllocated) startHandle.Free();
            }
        }

        /// <summary>
        /// Returns the selection.
        /// </summary>
        public bool[] GetSelection(uint startFrom, uint size)
        {
            if (size == 0)
                return Array.Empty<bool>();
            if (size > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(size), "The selection range is too large for a managed array.");

            int[] selectionBuffer = new int[(int)size];
            UIntPtr[] pStartFrom = { new UIntPtr(startFrom) };
            UIntPtr[] pSelectionSize = { new UIntPtr(size) };
            GCHandle startHandle = default;
            GCHandle selectionHandle = default;
            GCHandle sizeHandle = default;
            try
            {
                IntPtr startPointer = PinArray(pStartFrom, out startHandle);
                IntPtr selectionPointer = PinArray(selectionBuffer, out selectionHandle);
                IntPtr sizePointer = PinArray(pSelectionSize, out sizeHandle);

                if (m_dll.adSelectionGet(m_handle, startPointer, selectionPointer, sizePointer) != Error.Ok)
                    return null;

                uint returnedCount = ToUInt32Checked(pSelectionSize[0], "selection count");
                if (returnedCount > size)
                    throw new InvalidOperationException("The native selection API returned more values than the supplied buffer can hold.");

                bool[] selection = new bool[returnedCount];
                for (int i = 0; i < selection.Length; ++i)
                    selection[i] = selectionBuffer[i] != CoreDll.FALSE;
                return selection;
            }
            finally
            {
                if (sizeHandle.IsAllocated) sizeHandle.Free();
                if (selectionHandle.IsAllocated) selectionHandle.Free();
                if (startHandle.IsAllocated) startHandle.Free();
            }
        }

        /// <summary>
        /// Sets the current.
        /// </summary>
        public bool SetCurrent(int index)
        {
            // -1 is the native sentinel used by ResultsListView when no result is current.
            if (index < -1)
                return false;
            return m_dll.adCurrentSet(m_handle, new IntPtr(index)) == Error.Ok;
        }

        /// <summary>
        /// Returns the current.
        /// </summary>
        public int GetCurrent()
        {
            IntPtr[] index = { IntPtr.Zero };
            GCHandle indexHandle = default;
            try
            {
                IntPtr indexPointer = PinArray(index, out indexHandle);
                if (m_dll.adCurrentGet(m_handle, indexPointer) == Error.Ok)
                {
                    long nativeIndex = index[0].ToInt64();
                    if (nativeIndex == -1)
                        return -1;
                    if (nativeIndex < 0 || nativeIndex > int.MaxValue)
                        throw new InvalidOperationException("The native current-result index is outside the supported range.");
                    return (int)nativeIndex;
                }
                return -1;
            }
            finally
            {
                if (indexHandle.IsAllocated) indexHandle.Free();
            }
        }

        /// <summary>
        /// Returns the group.
        /// </summary>
        public CoreGroup[] GetGroup(uint startFrom, uint size)
        {
            if (size == 0)
                return Array.Empty<CoreGroup>();

            uint groupCount = GetGroupSize();
            if (startFrom >= groupCount)
                return Array.Empty<CoreGroup>();

            uint requestedTotal = Math.Min(groupCount - startFrom, size);
            if (requestedTotal > int.MaxValue)
                throw new InvalidOperationException("The group collection is too large for a managed array.");

            object groupObject = new CoreDll.adGroup();
            int sizeOfGroup = Marshal.SizeOf(groupObject);
            int pageCapacity = checked((int)Math.Min(PAGE_SIZE, requestedTotal));
            byte[] buffer = new byte[checked(sizeOfGroup * pageCapacity)];
            UIntPtr[] pStartFrom = new UIntPtr[1];
            UIntPtr[] pSize = new UIntPtr[1];
            List<CoreGroup> groups = new List<CoreGroup>(checked((int)requestedTotal));

            GCHandle startHandle = default;
            GCHandle sizeHandle = default;
            GCHandle bufferHandle = default;
            try
            {
                IntPtr startPointer = PinArray(pStartFrom, out startHandle);
                IntPtr sizePointer = PinArray(pSize, out sizeHandle);
                IntPtr bufferPointer = PinArray(buffer, out bufferHandle);

                uint copied = 0;
                while (copied < requestedTotal)
                {
                    uint pageRequest = Math.Min(PAGE_SIZE, requestedTotal - copied);
                    pStartFrom[0] = new UIntPtr(checked(startFrom + copied));
                    pSize[0] = new UIntPtr(pageRequest);

                    Error error = m_dll.adGroupGet(m_handle, startPointer, bufferPointer, sizePointer);
                    EnsureNativeSuccess(error, nameof(GetGroup));

                    uint pageCount = ToUInt32Checked(pSize[0], "group page count");
                    if (pageCount > pageRequest)
                        throw new InvalidOperationException("The native group API returned more records than the supplied buffer can hold.");
                    if (pageCount == 0)
                        break;

                    for (uint i = 0; i < pageCount; ++i)
                    {
                        int offset = checked((int)(i * (uint)sizeOfGroup));
                        IntPtr recordPointer = IntPtr.Add(bufferPointer, offset);
                        CoreDll.adGroup group = (CoreDll.adGroup)Marshal.PtrToStructure(recordPointer, groupObject.GetType());
                        groups.Add(new CoreGroup(ref group, this));
                    }

                    copied = checked(copied + pageCount);
                    if (pageCount < pageRequest)
                        break;
                }
            }
            finally
            {
                if (bufferHandle.IsAllocated) bufferHandle.Free();
                if (sizeHandle.IsAllocated) sizeHandle.Free();
                if (startHandle.IsAllocated) startHandle.Free();
            }

            if (groups.Count != requestedTotal)
                throw new InvalidOperationException("The native GetGroup API returned an incomplete page sequence.");

            return groups.ToArray();
        }

        /// <summary>
        /// Returns the group count.
        /// </summary>
        public uint GetGroupSize()
        {
            UIntPtr[] startFrom = { GetMaximumNativeSize() };
            GCHandle startHandle = default;
            try
            {
                IntPtr startPointer = PinArray(startFrom, out startHandle);
                Error error = m_dll.adGroupGet(m_handle, startPointer, new IntPtr(1), new IntPtr(1));
                if (error == Error.InvalidStartPosition)
                    return ToUInt32Checked(startFrom[0], "group count");

                EnsureNativeSuccess(error, nameof(GetGroupSize));
                return 0;
            }
            finally
            {
                if (startHandle.IsAllocated) startHandle.Free();
            }
        }

        /// <summary>
        /// Возврашает массив CoreImageInfo содержащихся в переданной группе.
        /// </summary>
        /// <param name="groupId"></param>
        /// <param name="startFrom"></param>
        /// <param name="size"></param>
        /// <returns></returns>
        public CoreImageInfo[] GetImageInfo(int groupId, uint startFrom, uint size)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(groupId);
            if (size == 0)
                return Array.Empty<CoreImageInfo>();

            uint imageInfoCount = GetImageInfoSize(groupId);
            if (startFrom >= imageInfoCount)
                return Array.Empty<CoreImageInfo>();

            uint requestedTotal = Math.Min(imageInfoCount - startFrom, size);
            if (requestedTotal > int.MaxValue)
                throw new InvalidOperationException("The image-info collection is too large for a managed array.");

            object imageInfoObject = new CoreDll.adImageInfoW();
            int sizeOfImageInfo = Marshal.SizeOf(imageInfoObject);
            int pageCapacity = checked((int)Math.Min(PAGE_SIZE, requestedTotal));
            byte[] buffer = new byte[checked(sizeOfImageInfo * pageCapacity)];
            UIntPtr[] pStartFrom = new UIntPtr[1];
            UIntPtr[] pSize = new UIntPtr[1];
            List<CoreImageInfo> imageInfos = new List<CoreImageInfo>(checked((int)requestedTotal));

            GCHandle startHandle = default;
            GCHandle sizeHandle = default;
            GCHandle bufferHandle = default;
            try
            {
                IntPtr startPointer = PinArray(pStartFrom, out startHandle);
                IntPtr sizePointer = PinArray(pSize, out sizeHandle);
                IntPtr bufferPointer = PinArray(buffer, out bufferHandle);

                uint copied = 0;
                while (copied < requestedTotal)
                {
                    uint pageRequest = Math.Min(PAGE_SIZE, requestedTotal - copied);
                    pStartFrom[0] = new UIntPtr(checked(startFrom + copied));
                    pSize[0] = new UIntPtr(pageRequest);

                    Error error = m_dll.adImageInfoGetW(m_handle, new IntPtr(groupId), startPointer, bufferPointer, sizePointer);
                    EnsureNativeSuccess(error, nameof(GetImageInfo));

                    uint pageCount = ToUInt32Checked(pSize[0], "image-info page count");
                    if (pageCount > pageRequest)
                        throw new InvalidOperationException("The native image-info API returned more records than the supplied buffer can hold.");
                    if (pageCount == 0)
                        break;

                    for (uint i = 0; i < pageCount; ++i)
                    {
                        int offset = checked((int)(i * (uint)sizeOfImageInfo));
                        IntPtr recordPointer = IntPtr.Add(bufferPointer, offset);
                        CoreDll.adImageInfoW imageInfo = (CoreDll.adImageInfoW)Marshal.PtrToStructure(recordPointer, imageInfoObject.GetType());
                        imageInfos.Add(new CoreImageInfo(ref imageInfo));
                    }

                    copied = checked(copied + pageCount);
                    if (pageCount < pageRequest)
                        break;
                }
            }
            finally
            {
                if (bufferHandle.IsAllocated) bufferHandle.Free();
                if (sizeHandle.IsAllocated) sizeHandle.Free();
                if (startHandle.IsAllocated) startHandle.Free();
            }

            if (imageInfos.Count != requestedTotal)
                throw new InvalidOperationException("The native GetImageInfo API returned an incomplete page sequence.");

            return imageInfos.ToArray();
        }

        /// <summary>
        /// Returns the number of images in the specified group.
        /// </summary>
        public uint GetImageInfoSize(int groupId)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(groupId);

            UIntPtr[] startFrom = { GetMaximumNativeSize() };
            GCHandle startHandle = default;
            try
            {
                IntPtr startPointer = PinArray(startFrom, out startHandle);
                Error error = m_dll.adImageInfoGetW(m_handle, new IntPtr(groupId), startPointer, new IntPtr(1), new IntPtr(1));
                if (error == Error.InvalidStartPosition)
                    return ToUInt32Checked(startFrom[0], "image-info count");

                EnsureNativeSuccess(error, nameof(GetImageInfoSize));
                return 0;
            }
            finally
            {
                if (startHandle.IsAllocated) startHandle.Free();
            }
        }

        /// <summary>
        /// Sets the selection.
        /// </summary>
        public bool SetSelection(int groupId, int index, CoreDll.SelectionType selectionType)
        {
            if (groupId < 0 || index < 0)
                return false;
            return m_dll.adImageInfoSelectionSet(m_handle, new IntPtr(groupId), new IntPtr(index), selectionType) == Error.Ok;
        }

        /// <summary>
        /// Returns the selection.
        /// </summary>
        public bool[] GetSelection(int groupId, uint startFrom, uint size)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(groupId);
            if (size == 0)
                return Array.Empty<bool>();
            if (size > int.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(size), "The selection range is too large for a managed array.");

            int[] selectionBuffer = new int[(int)size];
            UIntPtr[] pStartFrom = { new UIntPtr(startFrom) };
            UIntPtr[] pSelectionSize = { new UIntPtr(size) };
            GCHandle startHandle = default;
            GCHandle selectionHandle = default;
            GCHandle sizeHandle = default;
            try
            {
                IntPtr startPointer = PinArray(pStartFrom, out startHandle);
                IntPtr selectionPointer = PinArray(selectionBuffer, out selectionHandle);
                IntPtr sizePointer = PinArray(pSelectionSize, out sizeHandle);

                if (m_dll.adImageInfoSelectionGet(m_handle, new IntPtr(groupId), startPointer,
                    selectionPointer, sizePointer) != Error.Ok)
                    return null;

                uint returnedCount = ToUInt32Checked(pSelectionSize[0], "image selection count");
                if (returnedCount > size)
                    throw new InvalidOperationException("The native image-selection API returned more values than the supplied buffer can hold.");

                bool[] selection = new bool[returnedCount];
                for (int i = 0; i < selection.Length; ++i)
                    selection[i] = selectionBuffer[i] != CoreDll.FALSE;
                return selection;
            }
            finally
            {
                if (sizeHandle.IsAllocated) sizeHandle.Free();
                if (selectionHandle.IsAllocated) selectionHandle.Free();
                if (startHandle.IsAllocated) startHandle.Free();
            }
        }

        /// <summary>
        /// Renames the specified current image or image in a result group.
        /// </summary>
        public bool Rename(int groupId, int index, string newFileName)
        {
            if (groupId < 0 || index < 0 || string.IsNullOrWhiteSpace(newFileName))
                return false;
            return m_dll.adImageInfoRenameW(m_handle, new IntPtr(groupId), new IntPtr(index), newFileName) == Error.Ok;
        }
        /// <summary>
        /// Загружает изображение из файла в пользовательский буфер (ядро AntiDupl.dll,
        /// <c>adLoadBitmapW</c>) — используется в DINOv2-конвейере вместо OpenCV ImRead.
        /// Массив <paramref name="pBitmap"/> фиксируется (pin) на время P/Invoke: без фиксации
        /// GC может переместить небольшой сегмент с описанием буфера во время native-вызова,
        /// и ядро получит устаревший адрес (AV).
        /// </summary>
        public Error LoadBitmap(string path, AdBitmap[] pBitmap)
        {
            if (pBitmap == null || pBitmap.Length == 0)
                return Error.InvalidPointer;

            GCHandle h = GCHandle.Alloc(pBitmap, GCHandleType.Pinned);
            try
            {
                return m_dll.adLoadBitmapW(m_handle, path, h.AddrOfPinnedObject());
            }
            finally
            {
                h.Free();
            }
        }

        /// <summary>True if the core provides the adLoadBitmapLetterboxW export (aspect-preserving decode).</summary>
        public bool SupportsLoadBitmapLetterbox => m_dll.adLoadBitmapLetterboxW != null;

        /// <summary>True if the core provides the adLoadBitmapExW export (native dimensions reporting).</summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:IdentifiersShouldNotHaveIncorrectSuffix", Justification = "The Ex suffix mirrors the established native adLoadBitmapExW export and public managed API; renaming it would break existing callers.")]
        public bool SupportsLoadBitmapEx => m_dll.adLoadBitmapExW != null;

        /// <summary>True if the core provides the adLoadBitmapLetterboxMetricsW export (native metrics: blurring/blockiness).</summary>
        public bool SupportsLoadBitmapLetterboxMetrics => m_dll.adLoadBitmapLetterboxMetricsW != null;

        /// <summary>
        /// Загружает изображение в латербокс-канвас <paramref name="maxW"/>×<paramref name="maxH"/>
        /// (ядро AntiDupl.dll, <c>adLoadBitmapLetterboxW</c>): изображение вписывается в канвас
        /// без изменения пропорций и без увеличения, канвас зачёрнен, изображение — в левый верхний угол.
        /// Массив <paramref name="pBitmap"/> фиксируется (pin) на время P/Invoke: без фиксации
        /// GC может переместить сегмент с описанием буфера во время native-вызова (AV).
        /// </summary>
        public Error LoadBitmapLetterbox(string path, uint maxW, uint maxH, AdBitmap[] pBitmap)
        {
            if (pBitmap == null || pBitmap.Length == 0)
                return Error.InvalidPointer;

            GCHandle h = GCHandle.Alloc(pBitmap, GCHandleType.Pinned);
            try
            {
                return m_dll.adLoadBitmapLetterboxW(m_handle, path, maxW, maxH, h.AddrOfPinnedObject());
            }
            finally
            {
                h.Free();
            }
        }

        /// <summary>
        /// <c>adLoadBitmapExW</c>: то же, что <see cref="LoadBitmap"/>, но дополнительно
        /// возвращает нативные (до ресайза) размеры изображения — ядро и так их знает
        /// после TImage::Load, повторного чтения файла нет. Массивы pBitmap/pNative* пинятся
        /// на время P/Invoke (иначе GC может переместить сегменты во время native-вызова — AV).
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:IdentifiersShouldNotHaveIncorrectSuffix", Justification = "The Ex suffix mirrors the established native adLoadBitmapExW export and public managed API; renaming it would break existing callers.")]
        public Error LoadBitmapEx(string path, AdBitmap[] pBitmap, out int nativeWidth, out int nativeHeight)
        {
            nativeWidth = 0;
            nativeHeight = 0;
            if (pBitmap == null || pBitmap.Length == 0)
                return Error.InvalidPointer;

            int[] nw = new int[1];
            int[] nh = new int[1];
            GCHandle h = default;
            GCHandle hnw = default;
            GCHandle hnh = default;
            try
            {
                h = GCHandle.Alloc(pBitmap, GCHandleType.Pinned);
                hnw = GCHandle.Alloc(nw, GCHandleType.Pinned);
                hnh = GCHandle.Alloc(nh, GCHandleType.Pinned);
                Error e = m_dll.adLoadBitmapExW(m_handle, path, h.AddrOfPinnedObject(), hnw.AddrOfPinnedObject(), hnh.AddrOfPinnedObject());
                nativeWidth = nw[0];
                nativeHeight = nh[0];
                return e;
            }
            finally
            {
                if (hnh.IsAllocated) hnh.Free();
                if (hnw.IsAllocated) hnw.Free();
                if (h.IsAllocated) h.Free();
            }
        }

        /// <summary>
        /// <c>adLoadBitmapLetterboxMetricsW</c>: то же, что <see cref="LoadBitmapLetterbox"/>, плюс
        /// нативные размеры и метрики качества файла (blurring/blockiness на нативном сером растре,
        /// алгоритмы классического пайплайна). Повторного чтения файла нет: метрики считаются
        /// на растре, который ядро уже декодировало для letterbox-канваса.
        /// </summary>
        public Error LoadBitmapLetterboxMetrics(string path, uint maxW, uint maxH, AdBitmap[] pBitmap,
            out int nativeWidth, out int nativeHeight, out double blurring, out double blockiness)
        {
            nativeWidth = 0;
            nativeHeight = 0;
            blurring = 0;
            blockiness = 0;
            if (pBitmap == null || pBitmap.Length == 0)
                return Error.InvalidPointer;

            int[] nw = new int[1];
            int[] nh = new int[1];
            double[] blur = new double[1];
            double[] block = new double[1];
            GCHandle h = default;
            GCHandle hnw = default;
            GCHandle hnh = default;
            GCHandle hblur = default;
            GCHandle hblock = default;
            try
            {
                h = GCHandle.Alloc(pBitmap, GCHandleType.Pinned);
                hnw = GCHandle.Alloc(nw, GCHandleType.Pinned);
                hnh = GCHandle.Alloc(nh, GCHandleType.Pinned);
                hblur = GCHandle.Alloc(blur, GCHandleType.Pinned);
                hblock = GCHandle.Alloc(block, GCHandleType.Pinned);
                Error e = m_dll.adLoadBitmapLetterboxMetricsW(m_handle, path, maxW, maxH, h.AddrOfPinnedObject(),
                    hnw.AddrOfPinnedObject(), hnh.AddrOfPinnedObject(), hblur.AddrOfPinnedObject(), hblock.AddrOfPinnedObject());
                nativeWidth = nw[0];
                nativeHeight = nh[0];
                blurring = blur[0];
                blockiness = block[0];
                return e;
            }
            finally
            {
                if (hblock.IsAllocated) hblock.Free();
                if (hblur.IsAllocated) hblur.Free();
                if (hnh.IsAllocated) hnh.Free();
                if (hnw.IsAllocated) hnw.Free();
                if (h.IsAllocated) h.Free();
            }
        }

        private TResult GetOptions<TNative, TResult>(CoreDll.OptionsType optionsType, Func<TNative, TResult> converter)
            where TNative : struct
        {
            IntPtr buffer = Marshal.AllocHGlobal(Marshal.SizeOf<TNative>());
            try
            {
                EnsureNativeSuccess(m_dll.adOptionsGet(m_handle, optionsType, buffer), $"Get {optionsType} options");
                TNative nativeOptions = Marshal.PtrToStructure<TNative>(buffer);
                return converter(nativeOptions);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private void SetOptions<T>(CoreDll.OptionsType optionsType, T nativeOptions) where T : struct
        {
            IntPtr buffer = Marshal.AllocHGlobal(Marshal.SizeOf<T>());
            try
            {
                Marshal.StructureToPtr(nativeOptions, buffer, false);
                EnsureNativeSuccess(m_dll.adOptionsSet(m_handle, optionsType, buffer), $"Set {optionsType} options");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        //-----------Public properties----------------------------------------------

        #region Public properties

        /// <summary>
        /// Stores the search options value.
        /// </summary>
        public CoreSearchOptions searchOptions
        {
            get
            {
                return GetOptions<CoreDll.adSearchOptions, CoreSearchOptions>(CoreDll.OptionsType.Search, value => new CoreSearchOptions(value));
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                CoreDll.adSearchOptions nativeOptions = default;
                value.ConvertTo(ref nativeOptions);
                SetOptions(CoreDll.OptionsType.Search, nativeOptions);
            }
        }

        /// <summary>
        /// Stores the compare options value.
        /// </summary>
        public CoreCompareOptions compareOptions
        {
            get
            {
                return GetOptions<CoreDll.adCompareOptions, CoreCompareOptions>(CoreDll.OptionsType.Compare, value => new CoreCompareOptions(ref value));
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                CoreDll.adCompareOptions nativeOptions = default;
                value.ConvertTo(ref nativeOptions);
                SetOptions(CoreDll.OptionsType.Compare, nativeOptions);
            }
        }

        /// <summary>
        /// Stores the defect options value.
        /// </summary>
        public CoreDefectOptions defectOptions
        {
            get
            {
                return GetOptions<CoreDll.adDefectOptions, CoreDefectOptions>(CoreDll.OptionsType.Defect, value => new CoreDefectOptions(ref value));
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                CoreDll.adDefectOptions nativeOptions = default;
                value.ConvertTo(ref nativeOptions);
                SetOptions(CoreDll.OptionsType.Defect, nativeOptions);
            }
        }

        /// <summary>
        /// Stores the advanced options value.
        /// </summary>
        public CoreAdvancedOptions advancedOptions
        {
            get
            {
                return GetOptions<CoreDll.adAdvancedOptions, CoreAdvancedOptions>(CoreDll.OptionsType.Advanced, value => new CoreAdvancedOptions(ref value));
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                CoreDll.adAdvancedOptions nativeOptions = default;
                value.ConvertTo(ref nativeOptions);
                SetOptions(CoreDll.OptionsType.Advanced, nativeOptions);
            }
        }

        /// <summary>
        /// Stores the search path value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:PropertiesShouldNotReturnArrays", Justification = "This mutable array property is part of the established public CoreLib API; changing it would break existing consumers.")]
        public CorePathWithSubFolder[] searchPath
        {
            get
            {
                return GetPath(CoreDll.PathType.Search);
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                SetPath(CoreDll.PathType.Search, value);
            }
        }

        /// <summary>
        /// Stores the ignore path value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:PropertiesShouldNotReturnArrays", Justification = "This mutable array property is part of the established public CoreLib API; changing it would break existing consumers.")]
        public CorePathWithSubFolder[] ignorePath
        {
            get
            {
                return GetPath(CoreDll.PathType.Ignore);
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                SetPath(CoreDll.PathType.Ignore, value);
            }
        }
        
        /// <summary>
        /// Stores the valid path value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:PropertiesShouldNotReturnArrays", Justification = "This mutable array property is part of the established public CoreLib API; changing it would break existing consumers.")]
        public CorePathWithSubFolder[] validPath
        {
            get
            {
                return GetPath(CoreDll.PathType.Valid);
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                SetPath(CoreDll.PathType.Valid, value);
            }
        }

        /// <summary>
        /// Stores the delete path value.
        /// </summary>
        [global::System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1819:PropertiesShouldNotReturnArrays", Justification = "This mutable array property is part of the established public CoreLib API; changing it would break existing consumers.")]
        public CorePathWithSubFolder[] deletePath
        {
            get
            {
                return GetPath(CoreDll.PathType.Delete);
            }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                SetPath(CoreDll.PathType.Delete, value);
            }
        }

        /// <summary>
        /// Stores the ignore filename filter value.
        /// </summary>
        public string ignoreFilenameFilter
        {
            get
            {
                const int InitialBufferSize = 256;
                int bufferSize = InitialBufferSize;
                while (true)
                {
                    char[] filterBuffer = new char[bufferSize];
                    IntPtr[] filterSize = { IntPtr.Zero };
                    GCHandle bufferHandle = default;
                    GCHandle sizeHandle = default;
                    try
                    {
                        IntPtr bufferPointer = PinArray(filterBuffer, out bufferHandle);
                        IntPtr sizePointer = PinArray(filterSize, out sizeHandle);
                        Error error = m_dll.adIgnoreFilenameFilterGetW(m_handle, bufferPointer,
                            new IntPtr(bufferSize), sizePointer);
                        long requiredLength = filterSize[0].ToInt64();

                        if (error == Error.OutputBufferIsTooSmall)
                        {
                            if (requiredLength <= bufferSize || requiredLength > int.MaxValue)
                                throw new InvalidOperationException("The native filename filter API returned an invalid required buffer length.");
                            bufferSize = checked((int)requiredLength);
                            continue;
                        }

                        EnsureNativeSuccess(error, "Get ignore filename filter");
                        if (requiredLength <= 0 || requiredLength > bufferSize)
                            throw new InvalidOperationException("The native filename filter API returned an invalid filter length.");

                        int contentLength = checked((int)requiredLength) - 1;
                        if (contentLength < 0 || filterBuffer[contentLength] != '\0')
                            throw new InvalidOperationException("The native filename filter was not null-terminated.");
                        return new string(filterBuffer, 0, contentLength);
                    }
                    finally
                    {
                        if (sizeHandle.IsAllocated) sizeHandle.Free();
                        if (bufferHandle.IsAllocated) bufferHandle.Free();
                    }
                }
            }
            set
            {
                EnsureNativeSuccess(m_dll.adIgnoreFilenameFilterSetW(m_handle, value ?? string.Empty),
                    "Set ignore filename filter");
            }
        }

#endregion

        //-----------Private functions:--------------------------------------------
#region private

        private static string BufferToString(char[] buffer, int startIndex, int maxSize)
        {
            ArgumentNullException.ThrowIfNull(buffer);
            if (startIndex < 0 || maxSize < 0 || startIndex > buffer.Length || maxSize > buffer.Length - startIndex)
                throw new ArgumentOutOfRangeException(nameof(startIndex));

            int length = 0;
            while (length < maxSize && buffer[startIndex + length] != '\0')
                ++length;
            if (length == maxSize)
                throw new InvalidOperationException("The native path buffer contains an unterminated path.");
            return new string(buffer, startIndex, length);
        }

        private CorePathWithSubFolder[] GetPath(CoreDll.PathType pathType)
        {
            IntPtr[] pathCount = { IntPtr.Zero };
            GCHandle countHandle = default;
            try
            {
                IntPtr countPointer = PinArray(pathCount, out countHandle);
                // A non-null sentinel pointer is required because the native API
                // validates pPath before checking whether the supplied capacity is sufficient.
                Error queryError = m_dll.adPathGetW(m_handle, pathType, new IntPtr(1), countPointer);
                if (queryError == Error.Ok)
                    return Array.Empty<CorePathWithSubFolder>();
                if (queryError != Error.OutputBufferIsTooSmall)
                    EnsureNativeSuccess(queryError, $"Get {pathType} paths");

                long nativeCount = pathCount[0].ToInt64();
                if (nativeCount <= 0 || nativeCount > int.MaxValue / (CoreDll.MAX_PATH_EX + 1))
                    throw new InvalidOperationException("The native path API returned an invalid path count.");

                int count = checked((int)nativeCount);
                int stride = checked(CoreDll.MAX_PATH_EX + 1);
                char[] buffer = new char[checked(count * stride)];
                pathCount[0] = new IntPtr(count);
                GCHandle bufferHandle = default;
                try
                {
                    IntPtr bufferPointer = PinArray(buffer, out bufferHandle);
                    Error readError = m_dll.adPathGetW(m_handle, pathType, bufferPointer, countPointer);
                    EnsureNativeSuccess(readError, $"Read {pathType} paths");

                    int returnedCount = checked((int)pathCount[0].ToInt64());
                    if (returnedCount < 0 || returnedCount > count)
                        throw new InvalidOperationException("The native path API returned more paths than the supplied buffer can hold.");

                    CorePathWithSubFolder[] paths = new CorePathWithSubFolder[returnedCount];
                    for (int i = 0; i < returnedCount; ++i)
                    {
                        int offset = checked(i * stride);
                        paths[i] = new CorePathWithSubFolder
                        {
                            path = BufferToString(buffer, offset, CoreDll.MAX_PATH_EX),
                            enableSubFolder = buffer[offset + CoreDll.MAX_PATH_EX] == (char)1
                        };
                    }
                    return paths;
                }
                finally
                {
                    if (bufferHandle.IsAllocated) bufferHandle.Free();
                }
            }
            finally
            {
                if (countHandle.IsAllocated) countHandle.Free();
            }
        }

        private void SetPath(CoreDll.PathType pathType, CorePathWithSubFolder[] path)
        {
            ArgumentNullException.ThrowIfNull(path);
            int stride = checked(CoreDll.MAX_PATH_EX + 1);
            char[] buffer = new char[checked(path.Length * stride)];
            for (int i = 0; i < path.Length; i++)
            {
                CorePathWithSubFolder entry = path[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.path))
                    throw new ArgumentException($"Path entry {i} is null or empty.", nameof(path));
                if (entry.path.Length >= CoreDll.MAX_PATH_EX)
                    throw new ArgumentException($"Path entry {i} exceeds the native maximum path length ({CoreDll.MAX_PATH_EX - 1} characters).", nameof(path));

                int offset = checked(i * stride);
                entry.path.CopyTo(0, buffer, offset, entry.path.Length);
                buffer[offset + CoreDll.MAX_PATH_EX] = entry.enableSubFolder ? (char)1 : (char)0;
            }

            if (path.Length == 0)
            {
                EnsureNativeSuccess(m_dll.adPathWithSubFolderSetW(m_handle, pathType, IntPtr.Zero, IntPtr.Zero),
                    $"Set {pathType} paths");
                return;
            }

            GCHandle bufferHandle = default;
            try
            {
                IntPtr bufferPointer = PinArray(buffer, out bufferHandle);
                EnsureNativeSuccess(m_dll.adPathWithSubFolderSetW(m_handle, pathType, bufferPointer, new IntPtr(path.Length)),
                    $"Set {pathType} paths");
            }
            finally
            {
                if (bufferHandle.IsAllocated) bufferHandle.Free();
            }
        }

#endregion
    };
}
