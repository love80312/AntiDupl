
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
using System.Diagnostics;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading;

using AntiDupl.NET.Core.Enums;
using AntiDupl.NET.Core.Original;


namespace AntiDupl.NET.Core
{
    /// <summary>
    /// Provides managed access to the native AntiDupl image-processing core.
    /// Handles the native engine lifetime, options, search operations,
    /// comparison results, image metadata, and bitmap-loading functions.
    /// </summary>
    public class CoreLib : IDisposable
    {
        private const uint VERSION_SIZE = 40;
        private const uint PAGE_SIZE = 16;

        private IntPtr m_handle = IntPtr.Zero;
        private CoreDll m_dll = null;

        //-----------Public functions----------------------------------------------

        /// <summary>
        /// Initializes the native AntiDupl core using the specified user-data path.
        /// Loads the native library and creates the core engine after checking
        /// its version compatibility.
        /// </summary>
        /// <param name="userPath">The directory used by the native core for user data.</param>
        public CoreLib(string userPath)
        {
            Debug.Assert(!string.IsNullOrEmpty(userPath), nameof(userPath));
            try
            {
                m_dll = new CoreDll();
            }
            catch
            {
                throw new Exception("Can't load core library!");
            }

            if (Version.Compatible(GetVersion(CoreDll.VersionType.AntiDupl)))
            {
                m_handle = m_dll.adCreateW(userPath);
                // Нулевой handle — движок не создан (невалидный userPath и т.п.):
                // дальше каждый вызов уйдёт в никуда с неясной причиной.
                Debug.Assert(m_handle != IntPtr.Zero, "adCreateW returned an invalid engine handle");
            }
            else
                throw new Exception("Incompatible core library version!");
        }

        /// <summary>
        /// Finalizes the managed wrapper and releases the native core resources.
        /// </summary>
        ~CoreLib()
        {
            Dispose();
        }

        /// <summary>
        /// Releases the native engine handle.
        /// If the core reports that it is busy, requests it to stop and retries
        /// the release.
        /// </summary>
        public void Release()
        {
            if (m_dll != null && m_handle != IntPtr.Zero)
            {
                if (m_dll.adRelease(m_handle) == Error.AccessDenied)
                {
                    Stop();
                    Thread.Sleep(10);
                    m_dll.adRelease(m_handle);
                }
            }
        }

        /// <summary>
        /// Releases the native engine and unloads the native library.
        /// This method is safe to call before the object is finalized.
        /// </summary>
        public void Dispose()
        {
            Release();
            if (m_dll != null)
            {
                m_dll.Dispose();
                m_dll = null;
            }
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Retrieves the version of the native core or one of its components.
        /// </summary>
        /// <param name="versionType">The component whose version is requested.</param>
        /// <returns>The parsed version, or <see langword="null"/> if it cannot be retrieved.</returns>
        public CoreVersion GetVersion(CoreDll.VersionType versionType)
        {
            try
            {
                sbyte[] versionB = new sbyte[VERSION_SIZE];
                IntPtr[] sizeB = new IntPtr[1];
                sizeB[0] = new IntPtr(VERSION_SIZE);
                GCHandle versionH = GCHandle.Alloc(versionB, GCHandleType.Pinned);
                GCHandle sizeH = GCHandle.Alloc(sizeB, GCHandleType.Pinned);
                try
                {
                    IntPtr versionP = versionH.AddrOfPinnedObject();
                    IntPtr sizeP = sizeH.AddrOfPinnedObject();
                    if (m_dll.adVersionGet(versionType, versionP, sizeP) == Error.Ok)
                    {
                        return new CoreVersion(versionB);
                    }
                }
                finally
                {
                    versionH.Free();
                    sizeH.Free();
                }
            }
            catch(Exception)
            {
            }
            return null;
        }

        /// <summary>
        /// Determines whether the native engine handle has been initialized.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if a native engine handle exists;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool IsInited()
        {
            return m_handle != IntPtr.Zero;
        }

        /// <summary>
        /// Determines whether the native core is currently performing work.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the main thread is in an active state;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool IsWork()
        {
            CoreStatus status = StatusGet(CoreDll.ThreadType.Main, 0);
            if (status != null)
                return status.state != CoreDll.StateType.None;
            else
                return false;
        }

        /// <summary>
        /// Requests the native core to stop its current operation.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the stop request succeeds;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool Stop()
        {
            return m_dll.adStop(m_handle) == Error.Ok;
        }

        /// <summary>
        /// Starts the native core search operation.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the search operation starts successfully;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool Search()
        {
            return m_dll.adSearch(m_handle) == Error.Ok;
        }

        // Поддерживает ли ядро deep (DINOv2) поиск: есть ли экспорт adScanCandidatesW.
        // Старая AntiDupl.dll без нового экспорта даёт null — deep-режим должен быть отключён.
        /// <summary>
        /// Gets whether the loaded native library provides the candidate-scanning
        /// export required by the deep-search workflow.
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
        /// Scans files with the current search filters and returns candidate metadata
        /// without collecting image data or performing image comparisons.
        /// This is a synchronous, potentially blocking operation and should be
        /// called from a background thread.
        /// </summary>
        /// <returns>
        /// The scanned candidates. An empty array is returned when the scan-only
        /// export is unavailable or no candidates are returned.
        /// </returns>
        public CoreCandidate[] ScanCandidates()
        {
            CoreCandidate[] candidates = new CoreCandidate[0];
            try
            {
                if (m_dll.adScanCandidatesW == null)
                    return candidates;

                // Буфер — сырой char[], закреплённый GCHandle (как в GetPath/SetPath),
                // а НЕ массив adCandidateInfoW[]: CLR раскладывает struct-массивы с другим
                // шагом элемента (поле string в массиве хранится ссылкой — 24 байта вместо
                // 65552), и записи ядра с нативным шагом ушли бы за пределы массива (AV).
                // Нативная запись записи: path — MAX_PATH_EX wchar, затем size (8), time (8).
                const int entryChars = CoreDll.MAX_PATH_EX + 8; // 8 char = 16 байт под size+time
                IntPtr[] size = new IntPtr[1];
                GCHandle sizeH = GCHandle.Alloc(size, GCHandleType.Pinned);
                try
                {
                    // Первый вызов двухшагового соглашения: буфер не нужен (NULL допустим).
                    if (m_dll.adScanCandidatesW(m_handle, IntPtr.Zero, sizeH.AddrOfPinnedObject()) ==
                                    Error.OutputBufferIsTooSmall)
                    {
                        int count = size[0].ToInt32();
                        if (count > 0)
                        {
                            char[] buffer = new char[count * entryChars];
                            GCHandle bufferH = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                            try
                            {
                                if (m_dll.adScanCandidatesW(m_handle, bufferH.AddrOfPinnedObject(),
                                    sizeH.AddrOfPinnedObject()) == Error.Ok)
                                {
                                    count = size[0].ToInt32();
                                    candidates = new CoreCandidate[count];
                                    IntPtr basePtr = bufferH.AddrOfPinnedObject();
                                    for (int i = 0; i < count; ++i)
                                    {
                                        IntPtr entry = basePtr + i * entryChars * 2;
                                        CoreCandidate candidate = new CoreCandidate();
                                        candidate.path = Marshal.PtrToStringUni(entry);
                                        candidate.size = (ulong)Marshal.ReadInt64(entry + CoreDll.MAX_PATH_EX * 2);
                                        candidate.time = (ulong)Marshal.ReadInt64(entry + (CoreDll.MAX_PATH_EX + 4) * 2);
                                        candidates[i] = candidate;
                                    }
                                }
                            }
                            finally
                            {
                                bufferH.Free();
                            }
                        }
                    }
                }
                finally
                {
                    sizeH.Free();
                }
            }
            catch (Exception)
            {
            }
            return candidates;
        }

        /// <summary>
        /// Loads the specified file into the native core.
        /// </summary>
        /// <param name="fileType">The type of data file to load.</param>
        /// <param name="fileName">The path of the file to load.</param>
        /// <param name="check">Whether the native core should validate the loaded data.</param>
        /// <returns>
        /// <see langword="true"/> if the file is loaded successfully;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool Load(CoreDll.FileType fileType, string fileName, bool check)
        {
            return m_dll.adLoadW(m_handle, fileType, fileName, check ? CoreDll.TRUE : CoreDll.FALSE) == Error.Ok;
        }

        /// <summary>
        /// Saves the specified type of native-core data to a file.
        /// </summary>
        /// <param name="fileType">The type of data file to save.</param>
        /// <param name="fileName">The destination file path.</param>
        /// <returns>
        /// <see langword="true"/> if the file is saved successfully;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool Save(CoreDll.FileType fileType, string fileName)
        {
            return m_dll.adSaveW(m_handle, fileType, fileName) == Error.Ok;
        }

        /// <summary>
        /// Clears the specified type of data from the native core.
        /// </summary>
        /// <param name="fileType">The type of data to clear.</param>
        /// <returns>
        /// <see langword="true"/> if the data is cleared successfully;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool Clear(CoreDll.FileType fileType)
        {
            return m_dll.adClear(m_handle, fileType) == Error.Ok;
        }

        /// <summary>
        /// Restores the native core's default option values.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the default options are applied successfully;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool SetDefaultOptions()
        {
            return m_dll.adOptionsSet(m_handle, CoreDll.OptionsType.SetDefault, IntPtr.Zero) == Error.Ok;
        }

        /// <summary>
        /// Retrieves the current search and processing statistics from the native core.
        /// </summary>
        /// <returns>The current statistics, or <see langword="null"/> if retrieval fails.</returns>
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
            catch (Exception)
            {
            }
            return null;
        }

        /// <summary>
        /// Retrieves the status of the specified native-core thread.
        /// </summary>
        /// <param name="threadType">The type of thread whose status is requested.</param>
        /// <param name="threadId">The identifier of the thread.</param>
        /// <returns>The thread status, or <see langword="null"/> if it cannot be retrieved.</returns>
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
            catch (Exception)
            {
            }
            return null;
        }

        /// <summary>
        /// Sorts the current result list using the specified sort key and direction.
        /// </summary>
        /// <param name="sortType">The result field or grouping key used for sorting.</param>
        /// <param name="increasing">Whether the sort order is ascending.</param>
        /// <returns>
        /// <see langword="true"/> if sorting succeeds; otherwise, <see langword="false"/>.
        /// </returns>
        public bool SortResult(CoreDll.SortType sortType, bool increasing)
        {
            return m_dll.adResultSort(m_handle, sortType, increasing ? CoreDll.TRUE : CoreDll.FALSE) == Error.Ok;
        }

        /// <summary>
        /// Applies a global action to the current result list.
        /// </summary>
        /// <param name="globalActionType">The global action to perform.</param>
        /// <returns>
        /// <see langword="true"/> if the action succeeds; otherwise, <see langword="false"/>.
        /// </returns>
        public bool ApplyToResult(CoreDll.GlobalActionType globalActionType)
        {
            return m_dll.adResultApply(m_handle, globalActionType) == Error.Ok;
        }

        /// <summary>
        /// Applies an action to the current or selected result target.
        /// </summary>
        /// <param name="localActionType">The local action to perform.</param>
        /// <param name="targetType">The result target to which the action is applied.</param>
        /// <returns>
        /// <see langword="true"/> if the action succeeds; otherwise, <see langword="false"/>.
        /// </returns>
        public bool ApplyToResult(CoreDll.LocalActionType localActionType, CoreDll.TargetType targetType)
        {
            return m_dll.adResultApplyTo(m_handle, localActionType, targetType) == Error.Ok;
        }

        /// <summary>
        /// Determines whether the specified action can be applied to the current result state.
        /// </summary>
        /// <param name="actionEnableType">The action category to check.</param>
        /// <returns>
        /// <see langword="true"/> if the action is available; otherwise, <see langword="false"/>.
        /// </returns>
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
            catch(Exception)
            {
            }
            return false;
        }

        /// <summary>
        /// Renames the currently active image using the specified rename mode.
        /// </summary>
        /// <param name="renameCurrentType">Selects which image in the current result is renamed.</param>
        /// <param name="newFileName">The new file name.</param>
        /// <returns>
        /// <see langword="true"/> if the rename succeeds; otherwise, <see langword="false"/>.
        /// </returns>
        public bool RenameCurrent(CoreDll.RenameCurrentType renameCurrentType, string newFileName)
        {
            return m_dll.adRenameCurrentW(m_handle, renameCurrentType, newFileName) == Error.Ok;
        }

        /// <summary>
        /// Moves the currently active image group to the specified directory.
        /// </summary>
        /// <param name="directory">The destination directory.</param>
        /// <returns>
        /// <see langword="true"/> if the move succeeds; otherwise, <see langword="false"/>.
        /// </returns>
        public bool MoveCurrentGroup(string directory)
        {
            return m_dll.adMoveCurrentGroupW(m_handle, directory) == Error.Ok;
        }

        /// <summary>
        /// Renames the currently active image group using the specified file name.
        /// </summary>
        /// <param name="fileName">The file name used for the group rename operation.</param>
        /// <returns>
        /// <see langword="true"/> if the rename succeeds; otherwise, <see langword="false"/>.
        /// </returns>
        public bool RenameCurrentGroupAs(string fileName)
        {
            return m_dll.adRenameCurrentGroupAsW(m_handle, fileName) == Error.Ok;
        }

        /// <summary>
        /// Retrieves a range of comparison and defect results.
        /// </summary>
        /// <param name="startFrom">The zero-based index of the first result to retrieve.</param>
        /// <param name="size">The maximum number of results to retrieve.</param>
        /// <returns>
        /// The requested results, or <see langword="null"/> if the starting index
        /// is outside the result list.
        /// </returns>
        public CoreResult[] GetResult(uint startFrom, uint size)
        {
            uint resultSize = GetResultSize();
            if (resultSize > startFrom)
            {
                object resultObject = new CoreDll.adResultW();
                int sizeOfResult = Marshal.SizeOf(resultObject);
                byte[] buffer = new byte[sizeOfResult * PAGE_SIZE];
                size = Math.Min(resultSize - startFrom, size);
                CoreResult[] results = new CoreResult[size];
                uint pageCount = (uint)(size / PAGE_SIZE + (size % PAGE_SIZE > 0 ? 1 : 0));
                for (uint page = 0; page < pageCount; ++page)
                {
                    UIntPtr[] pStartFrom = new UIntPtr[1];
                    pStartFrom[0] = new UIntPtr(startFrom + page * PAGE_SIZE);

                    UIntPtr[] pSize = new UIntPtr[1];
                    pSize[0] = new UIntPtr(PAGE_SIZE);

                    if (m_dll.adResultGetW(m_handle, Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0),
                        Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0),
                        Marshal.UnsafeAddrOfPinnedArrayElement(pSize, 0)) == Error.Ok)
                    {
                        for (uint i = 0; i < pSize[0].ToUInt32(); ++i)
                        {
                            IntPtr pResult = Marshal.UnsafeAddrOfPinnedArrayElement(buffer, (int)(i * sizeOfResult));
                            CoreDll.adResultW result = (CoreDll.adResultW)Marshal.PtrToStructure(pResult, resultObject.GetType());
                            results[page * PAGE_SIZE + i] = new CoreResult(ref result);
                        }

                    }
                }
                return results;
            }
            return null;
        }

        /// <summary>
        /// Gets the total number of results currently held by the native core.
        /// </summary>
        /// <returns>The total result count.</returns>
        public uint GetResultSize()
        {
            try
            {
                UIntPtr[] startFromB = new UIntPtr[1];
                startFromB[0] = new UIntPtr(uint.MaxValue);
                GCHandle startFromH = GCHandle.Alloc(startFromB, GCHandleType.Pinned);
                try
                {
                    IntPtr startFromP = startFromH.AddrOfPinnedObject();
                    IntPtr resultP = new IntPtr(1);
                    IntPtr resultSizeP = new IntPtr(1);
                    if (m_dll.adResultGetW(m_handle, startFromP, resultP, resultSizeP) == Error.InvalidStartPosition)
                    {
                        return startFromB[0].ToUInt32();
                    }
                }
                finally
                {
                    startFromH.Free();
                }
            }
            catch(Exception)
            {
            }
            return 0;
        }

        /// <summary>
        /// Sets the selection state of a range of results.
        /// </summary>
        /// <param name="startFrom">The zero-based index of the first result.</param>
        /// <param name="size">The number of results whose selection state is changed.</param>
        /// <param name="value">The selection state to apply.</param>
        /// <returns>
        /// <see langword="true"/> if the selection update succeeds; otherwise,
        /// <see langword="false"/>.
        /// </returns>
        public bool SetSelection(uint startFrom, uint size, bool value)
        {
            UIntPtr[] pStartFrom = new UIntPtr[1];
            pStartFrom[0] = new UIntPtr(startFrom);
            return m_dll.adSelectionSet(m_handle, Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0), new UIntPtr(size),
                value ? CoreDll.TRUE : CoreDll.FALSE) == Error.Ok;
        }

        /// <summary>
        /// Retrieves the selection states for a range of results.
        /// </summary>
        /// <param name="startFrom">The zero-based index of the first result.</param>
        /// <param name="size">The maximum number of selection states to retrieve.</param>
        /// <returns>The selection states, or <see langword="null"/> if retrieval fails.</returns>
        public bool[] GetSelection(uint startFrom, uint size)
        {
            int[] pSelection = new int[size];
            UIntPtr[] pStartFrom = new UIntPtr[1];
            pStartFrom[0] = new UIntPtr(startFrom);
            UIntPtr[] pSelectionSize = new UIntPtr[1];
            pSelectionSize[0] = new UIntPtr(size);
            if (m_dll.adSelectionGet(m_handle, Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0),
                Marshal.UnsafeAddrOfPinnedArrayElement(pSelection, 0),
                Marshal.UnsafeAddrOfPinnedArrayElement(pSelectionSize, 0)) == Error.Ok)
            {
                bool[] selection = new bool[pSelectionSize[0].ToUInt32()];
                for (int i = 0; i < selection.Length; ++i)
                    selection[i] = pSelection[i] != CoreDll.FALSE;
                return selection;
            }
            return null;
        }

        /// <summary>
        /// Sets the currently active result index.
        /// </summary>
        /// <param name="index">The zero-based result index to activate.</param>
        /// <returns>
        /// <see langword="true"/> if the current result is changed successfully;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool SetCurrent(int index)
        {
            return m_dll.adCurrentSet(m_handle, new IntPtr(index)) == Error.Ok;
        }

        /// <summary>
        /// Gets the index of the currently active result.
        /// </summary>
        /// <returns>The current result index, or -1 if it cannot be retrieved.</returns>
        public int GetCurrent()
        {
            IntPtr[] index = new IntPtr[1];
            index[0] = new IntPtr();
            if (m_dll.adCurrentGet(m_handle, Marshal.UnsafeAddrOfPinnedArrayElement(index, 0)) == Error.Ok)
            {
                return index[0].ToInt32();
            }
            return -1;
        }

        /// <summary>
        /// Retrieves a range of image groups from the native core.
        /// </summary>
        /// <param name="startFrom">The zero-based index of the first group.</param>
        /// <param name="size">The maximum number of groups to retrieve.</param>
        /// <returns>
        /// The requested groups, or <see langword="null"/> if the starting index
        /// is outside the group list.
        /// </returns>
        public CoreGroup[] GetGroup(uint startFrom, uint size)
        {
            uint groupSize = GetGroupSize();
            if (groupSize > startFrom)
            {
                object groupObject = new CoreDll.adGroup();
                int sizeOfGroup = Marshal.SizeOf(groupObject);
                size = Math.Min(groupSize - startFrom, size);
                byte[] buffer = new byte[sizeOfGroup * size];
                CoreGroup[] groups = new CoreGroup[size];
                UIntPtr[] pStartFrom = new UIntPtr[1];
                pStartFrom[0] = new UIntPtr(startFrom);
                UIntPtr[] pSize = new UIntPtr[1];
                pSize[0] = new UIntPtr(size);
                if (m_dll.adGroupGet(m_handle, Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0),
                    Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0),
                    Marshal.UnsafeAddrOfPinnedArrayElement(pSize, 0)) == Error.Ok)
                {
                    for (uint i = 0; i < pSize[0].ToUInt32(); ++i)
                    {
                        IntPtr pGroup = Marshal.UnsafeAddrOfPinnedArrayElement(buffer, (int)(i * sizeOfGroup));
                        CoreDll.adGroup group = (CoreDll.adGroup)Marshal.PtrToStructure(pGroup, groupObject.GetType());
                        groups[i] = new CoreGroup(ref group, this);
                    }
                }
                return groups;
            }
            return null;
        }

        /// <summary>
        /// Gets the total number of image groups held by the native core.
        /// </summary>
        /// <returns>The total group count.</returns>
        public uint GetGroupSize()
        {
            UIntPtr[] pStartFrom = new UIntPtr[1];
            pStartFrom[0] = new UIntPtr(uint.MaxValue);
            if (m_dll.adGroupGet(m_handle, Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0),
                new IntPtr(1), new IntPtr(1)) == Error.InvalidStartPosition)
            {
                return pStartFrom[0].ToUInt32();
            }
            return 0;
        }

        /// <summary>
        /// Retrieves image metadata for a range of images in the specified group.
        /// </summary>
        /// <param name="groupId">The identifier of the group.</param>
        /// <param name="startFrom">The zero-based index of the first image in the group.</param>
        /// <param name="size">The maximum number of images to retrieve.</param>
        /// <returns>
        /// The requested image metadata, or <see langword="null"/> if the starting
        /// index is outside the group.
        /// </returns>
        public CoreImageInfo[] GetImageInfo(int groupId, uint startFrom, uint size)
        {
            uint imageInfoSize = GetImageInfoSize(groupId);
            if (imageInfoSize > startFrom)
            {
                object imageInfoObject = new CoreDll.adImageInfoW();
                int sizeOfImageInfo = Marshal.SizeOf(imageInfoObject);
                byte[] buffer = new byte[sizeOfImageInfo * PAGE_SIZE];
                size = Math.Min(imageInfoSize - startFrom, size);
                CoreImageInfo[] imageInfos = new CoreImageInfo[size];
                uint pageCount = (uint)(size / PAGE_SIZE + (size % PAGE_SIZE > 0 ? 1 : 0));
                for (uint page = 0; page < pageCount; ++page)
                {
                    UIntPtr[] pStartFrom = new UIntPtr[1];
                    pStartFrom[0] = new UIntPtr(startFrom + page * PAGE_SIZE);

                    UIntPtr[] pSize = new UIntPtr[1];
                    pSize[0] = new UIntPtr(PAGE_SIZE);

                    if (m_dll.adImageInfoGetW(m_handle, new IntPtr(groupId), Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0),
                        Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0),
                        Marshal.UnsafeAddrOfPinnedArrayElement(pSize, 0)) == Error.Ok)
                    {
                        for (uint i = 0; i < pSize[0].ToUInt32(); ++i)
                        {
                            IntPtr pImageInfo = Marshal.UnsafeAddrOfPinnedArrayElement(buffer, (int)(i * sizeOfImageInfo));
                            CoreDll.adImageInfoW imageInfo = (CoreDll.adImageInfoW)Marshal.PtrToStructure(pImageInfo, imageInfoObject.GetType());
                            imageInfos[page * PAGE_SIZE + i] = new CoreImageInfo(ref imageInfo);
                        }

                    }
                }
                return imageInfos;
            }
            return null;
        }

        /// <summary>
        /// Gets the total number of images in the specified group.
        /// </summary>
        /// <param name="groupId">The identifier of the group.</param>
        /// <returns>The number of images in the group.</returns>
        public uint GetImageInfoSize(int groupId)
        {
            UIntPtr[] pStartFrom = new UIntPtr[1];
            pStartFrom[0] = new UIntPtr(uint.MaxValue);
            if (m_dll.adImageInfoGetW(m_handle, new IntPtr(groupId), Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0),
                new IntPtr(1), new IntPtr(1)) == Error.InvalidStartPosition)
            {
                return pStartFrom[0].ToUInt32();
            }
            return 0;
        }

        /// <summary>
        /// Applies a selection operation to one image within a group.
        /// </summary>
        /// <param name="groupId">The identifier of the group.</param>
        /// <param name="index">The zero-based index of the image in the group.</param>
        /// <param name="selectionType">The selection operation to perform.</param>
        /// <returns>
        /// <see langword="true"/> if the selection operation succeeds;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool SetSelection(int groupId, int index, CoreDll.SelectionType selectionType)
        {
            return m_dll.adImageInfoSelectionSet(m_handle, new IntPtr(groupId), new IntPtr(index), selectionType) == Error.Ok;
        }

        /// <summary>
        /// Retrieves the selection states for a range of images within a group.
        /// </summary>
        /// <param name="groupId">The identifier of the group.</param>
        /// <param name="startFrom">The zero-based index of the first image.</param>
        /// <param name="size">The maximum number of selection states to retrieve.</param>
        /// <returns>The selection states, or <see langword="null"/> if retrieval fails.</returns>
        public bool[] GetSelection(int groupId, uint startFrom, uint size)
        {
            int[] pSelection = new int[size];
            UIntPtr[] pStartFrom = new UIntPtr[1];
            pStartFrom[0] = new UIntPtr(startFrom);
            UIntPtr[] pSelectionSize = new UIntPtr[1];
            pSelectionSize[0] = new UIntPtr(size);
            if (m_dll.adImageInfoSelectionGet(m_handle, new IntPtr(groupId), Marshal.UnsafeAddrOfPinnedArrayElement(pStartFrom, 0),
                Marshal.UnsafeAddrOfPinnedArrayElement(pSelection, 0),
                Marshal.UnsafeAddrOfPinnedArrayElement(pSelectionSize, 0)) == Error.Ok)
            {
                bool[] selection = new bool[pSelectionSize[0].ToUInt32()];
                for (int i = 0; i < selection.Length; ++i)
                    selection[i] = pSelection[i] != CoreDll.FALSE;
                return selection;
            }
            return null;
        }

        /// <summary>
        /// Renames an image at the specified position within a group.
        /// </summary>
        /// <param name="groupId">The identifier of the group.</param>
        /// <param name="index">The zero-based index of the image in the group.</param>
        /// <param name="newFileName">The new file name.</param>
        /// <returns>
        /// <see langword="true"/> if the rename succeeds; otherwise, <see langword="false"/>.
        /// </returns>
        public bool Rename(int groupId, int index, string newFileName)
        {
            return m_dll.adImageInfoRenameW(m_handle, new IntPtr(groupId), new IntPtr(index), newFileName) == Error.Ok;
        }

        /// <summary>
        /// Loads an image file into the supplied bitmap buffer using the native
        /// <c>adLoadBitmapW</c> export. The buffer is pinned during the native call.
        /// </summary>
        /// <param name="path">The image file path.</param>
        /// <param name="pBitmap">The bitmap descriptor buffer supplied to the native core.</param>
        /// <returns>The native loading result.</returns>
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

        /// <summary>
        /// Gets whether the native library provides the
        /// <c>adLoadBitmapLetterboxW</c> export for aspect-preserving bitmap loading.
        /// </summary>
        public bool SupportsLoadBitmapLetterbox => m_dll.adLoadBitmapLetterboxW != null;

        /// <summary>
        /// Gets whether the native library provides the <c>adLoadBitmapExW</c>
        /// export for retrieving the original image dimensions.
        /// </summary>
        public bool SupportsLoadBitmapEx => m_dll.adLoadBitmapExW != null;

        /// <summary>
        /// Gets whether the native library provides the
        /// <c>adLoadBitmapLetterboxMetricsW</c> export for retrieving image metrics.
        /// </summary>
        public bool SupportsLoadBitmapLetterboxMetrics => m_dll.adLoadBitmapLetterboxMetricsW != null;

        /// <summary>
        /// Loads an image into a letterbox canvas with the specified maximum dimensions.
        /// The image is fitted without changing its aspect ratio or enlarging it.
        /// The bitmap descriptor buffer is pinned during the native call.
        /// </summary>
        /// <param name="path">The image file path.</param>
        /// <param name="maxW">The maximum canvas width in pixels.</param>
        /// <param name="maxH">The maximum canvas height in pixels.</param>
        /// <param name="pBitmap">The bitmap descriptor buffer supplied to the native core.</param>
        /// <returns>The native loading result.</returns>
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
        /// Loads an image using <c>adLoadBitmapExW</c> and also retrieves its
        /// original dimensions before resizing. The image file is decoded only once.
        /// </summary>
        /// <param name="path">The image file path.</param>
        /// <param name="pBitmap">The bitmap descriptor buffer supplied to the native core.</param>
        /// <param name="nativeWidth">Receives the original image width in pixels.</param>
        /// <param name="nativeHeight">Receives the original image height in pixels.</param>
        /// <returns>The native loading result.</returns>
        public Error LoadBitmapEx(string path, AdBitmap[] pBitmap, out int nativeWidth, out int nativeHeight)
        {
            nativeWidth = 0;
            nativeHeight = 0;
            if (pBitmap == null || pBitmap.Length == 0)
                return Error.InvalidPointer;

            int[] nw = new int[1];
            int[] nh = new int[1];
            GCHandle h = GCHandle.Alloc(pBitmap, GCHandleType.Pinned);
            GCHandle hnw = GCHandle.Alloc(nw, GCHandleType.Pinned);
            GCHandle hnh = GCHandle.Alloc(nh, GCHandleType.Pinned);
            try
            {
                Error e = m_dll.adLoadBitmapExW(m_handle, path, h.AddrOfPinnedObject(), hnw.AddrOfPinnedObject(), hnh.AddrOfPinnedObject());
                nativeWidth = nw[0];
                nativeHeight = nh[0];
                return e;
            }
            finally
            {
                h.Free();
                hnw.Free();
                hnh.Free();
            }
        }

        /// <summary>
        /// Loads an image into a letterbox canvas and retrieves its original dimensions,
        /// blurring measurement, and blockiness measurement from the native core.
        /// The metrics are calculated from the image already decoded for the canvas.
        /// </summary>
        /// <param name="path">The image file path.</param>
        /// <param name="maxW">The maximum canvas width in pixels.</param>
        /// <param name="maxH">The maximum canvas height in pixels.</param>
        /// <param name="pBitmap">The bitmap descriptor buffer supplied to the native core.</param>
        /// <param name="nativeWidth">Receives the original image width in pixels.</param>
        /// <param name="nativeHeight">Receives the original image height in pixels.</param>
        /// <param name="blurring">Receives the native blurring measurement.</param>
        /// <param name="blockiness">Receives the native blockiness measurement.</param>
        /// <returns>The native loading result.</returns>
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
            GCHandle h = GCHandle.Alloc(pBitmap, GCHandleType.Pinned);
            GCHandle hnw = GCHandle.Alloc(nw, GCHandleType.Pinned);
            GCHandle hnh = GCHandle.Alloc(nh, GCHandleType.Pinned);
            GCHandle hblur = GCHandle.Alloc(blur, GCHandleType.Pinned);
            GCHandle hblock = GCHandle.Alloc(block, GCHandleType.Pinned);
            try
            {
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
                h.Free();
                hnw.Free();
                hnh.Free();
                hblur.Free();
                hblock.Free();
            }
        }

        //-----------Public properties----------------------------------------------

        #region Public properties

        /// <summary>
        /// Gets or sets the file-search options used by the native core.
        /// </summary>
        public CoreSearchOptions searchOptions
        {
            get
            {
                CoreDll.adSearchOptions[] options = new CoreDll.adSearchOptions[1];
                m_dll.adOptionsGet(m_handle, CoreDll.OptionsType.Search, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
                return new CoreSearchOptions(options[0]);
            }
            set
            {
                CoreDll.adSearchOptions[] options = new CoreDll.adSearchOptions[1];
                value.ConvertTo(ref options[0]);
                m_dll.adOptionsSet(m_handle, CoreDll.OptionsType.Search, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
            }
        }

        /// <summary>
        /// Gets or sets the image-comparison options used by the native core.
        /// </summary>
        public CoreCompareOptions compareOptions
        {
            get
            {
                CoreDll.adCompareOptions[] options = new CoreDll.adCompareOptions[1];
                m_dll.adOptionsGet(m_handle, CoreDll.OptionsType.Compare, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
                return new CoreCompareOptions(ref options[0]);
            }
            set
            {
                CoreDll.adCompareOptions[] options = new CoreDll.adCompareOptions[1];
                value.ConvertTo(ref options[0]);
                m_dll.adOptionsSet(m_handle, CoreDll.OptionsType.Compare, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
            }
        }

        /// <summary>
        /// Gets or sets the defective-image detection options used by the native core.
        /// </summary>
        public CoreDefectOptions defectOptions
        {
            get
            {
                CoreDll.adDefectOptions[] options = new CoreDll.adDefectOptions[1];
                m_dll.adOptionsGet(m_handle, CoreDll.OptionsType.Defect, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
                return new CoreDefectOptions(ref options[0]);
            }
            set
            {
                CoreDll.adDefectOptions[] options = new CoreDll.adDefectOptions[1];
                value.ConvertTo(ref options[0]);
                m_dll.adOptionsSet(m_handle, CoreDll.OptionsType.Defect, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
            }
        }

        /// <summary>
        /// Gets or sets the advanced processing options used by the native core.
        /// </summary>
        public CoreAdvancedOptions advancedOptions
        {
            get
            {
                CoreDll.adAdvancedOptions[] options = new CoreDll.adAdvancedOptions[1];
                m_dll.adOptionsGet(m_handle, CoreDll.OptionsType.Advanced, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
                return new CoreAdvancedOptions(ref options[0]);
            }
            set
            {
                CoreDll.adAdvancedOptions[] options = new CoreDll.adAdvancedOptions[1]; //создаем массив из одного значения
                value.ConvertTo(ref options[0]); //конвертируем переданный класс
                m_dll.adOptionsSet(m_handle, CoreDll.OptionsType.Advanced, Marshal.UnsafeAddrOfPinnedArrayElement(options, 0));
            }
        }

        /// <summary>
        /// Gets or sets the list of search paths.
        /// </summary>
        public CorePathWithSubFolder[] searchPath
        {
            get
            {
                return GetPath(CoreDll.PathType.Search);
            }
            set
            {
                SetPath(CoreDll.PathType.Search, value);
            }
        }

        /// <summary>
        /// Gets or sets the list of paths excluded from searching.
        /// </summary>
        public CorePathWithSubFolder[] ignorePath
        {
            get
            {
                return GetPath(CoreDll.PathType.Ignore);
            }
            set
            {
                SetPath(CoreDll.PathType.Ignore, value);
            }
        }

        /// <summary>
        /// Gets or sets the list of paths explicitly accepted by the search filters.
        /// </summary>
        public CorePathWithSubFolder[] validPath
        {
            get
            {
                return GetPath(CoreDll.PathType.Valid);
            }
            set
            {
                SetPath(CoreDll.PathType.Valid, value);
            }
        }

        /// <summary>
        /// Gets or sets the list of paths marked for deletion by the native core.
        /// </summary>
        public CorePathWithSubFolder[] deletePath
        {
            get
            {
                return GetPath(CoreDll.PathType.Delete);
            }
            set
            {
                SetPath(CoreDll.PathType.Delete, value);
            }
        }

        /// <summary>
        /// Gets or sets the regular-expression filter used to ignore file names.
        /// </summary>
        public string ignoreFilenameFilter
        {
            get
            {
                try
                {
                    const int MAX_FILTER_SIZE = 1024;
                    char[] filterBuffer = new char[MAX_FILTER_SIZE];
                    IntPtr[] pFilterSize = new IntPtr[1];

                    GCHandle bufferH = GCHandle.Alloc(filterBuffer, GCHandleType.Pinned);
                    try
                    {
                        IntPtr bufferPtr = bufferH.AddrOfPinnedObject();
                        IntPtr pFilterSizePtr = Marshal.UnsafeAddrOfPinnedArrayElement(pFilterSize, 0);

                        if (m_dll.adIgnoreFilenameFilterGetW(m_handle, bufferPtr, new IntPtr(MAX_FILTER_SIZE), pFilterSizePtr) == Error.Ok)
                        {
                            int filterLen = pFilterSize[0].ToInt32();
                            if (filterLen > 0 && filterLen <= MAX_FILTER_SIZE)
                            {
                                return new string(filterBuffer, 0, filterLen - 1);
                            }
                        }
                    }
                    finally
                    {
                        bufferH.Free();
                    }
                }
                catch (Exception)
                {
                }
                return "";
            }
            set
            {
                m_dll.adIgnoreFilenameFilterSetW(m_handle, value ?? "");
            }
        }

#endregion

        //-----------Private functions:--------------------------------------------
#region private

        static private string BufferToString(char[] buffer, int startIndex, int maxSize)
        {
            if (startIndex >= buffer.Length)
                return null;
            int i = 0, n = Math.Min(maxSize, buffer.Length - startIndex);
            for (; i < n; ++i)
            {
                if (buffer[startIndex + i] == (char)0)
                    break;
            }
            return new string(buffer, startIndex, i);
        }

        private CorePathWithSubFolder[] GetPath(CoreDll.PathType pathType)
        {
            CorePathWithSubFolder[] pathWSF = new CorePathWithSubFolder[0];
            IntPtr[] size = new IntPtr[1];
            string[] path = new string[0];
            if (m_dll.adPathGetW(m_handle, pathType, new IntPtr(1), Marshal.UnsafeAddrOfPinnedArrayElement(size, 0)) ==
                            Error.OutputBufferIsTooSmall)
            {
                char[] buffer = new char[(CoreDll.MAX_PATH_EX + 1) * size[0].ToInt32()];
                if (m_dll.adPathGetW(m_handle, pathType, Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0),
                    Marshal.UnsafeAddrOfPinnedArrayElement(size, 0)) == Error.Ok)
                {
                    pathWSF = new CorePathWithSubFolder[size[0].ToInt32()];
                    for (int i = 0; i < size[0].ToInt32(); ++i)
                    {
                        pathWSF[i] = new CorePathWithSubFolder();
                        pathWSF[i].path = BufferToString(buffer, i * (CoreDll.MAX_PATH_EX + 1), CoreDll.MAX_PATH_EX);
                        if (buffer[(CoreDll.MAX_PATH_EX + 1) * i + CoreDll.MAX_PATH_EX] == (char)1)
                            pathWSF[i].enableSubFolder = true;
                        else
                            pathWSF[i].enableSubFolder = false;
                    }
                }
            }
            return pathWSF;
        }

        private bool SetPath(CoreDll.PathType pathType, CorePathWithSubFolder[] path)
        {
            char[] buffer = new char[path.Length * (CoreDll.MAX_PATH_EX + 1)];
            for (int i = 0; i < path.Length; i++)
            {
                path[i].path.CopyTo(0, buffer, i * (CoreDll.MAX_PATH_EX + 1), path[i].path.Length);
                buffer[(CoreDll.MAX_PATH_EX + 1) * i + CoreDll.MAX_PATH_EX] = path[i].enableSubFolder ? (char)1 : (char)0;
            }

            return m_dll.adPathWithSubFolderSetW(m_handle,
                pathType,
                Marshal.UnsafeAddrOfPinnedArrayElement(buffer, 0),
                new IntPtr(path.Length)) == Error.Ok;
        }

#endregion
    };
}
