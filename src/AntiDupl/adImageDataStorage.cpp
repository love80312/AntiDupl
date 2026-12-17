/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2023 Yermalayeu Ihar.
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
#include "adFileUtils.h"
#include "adEngine.h"
#include "adStatus.h"
#include "adOptions.h"
#include "adImageDataStorage.h"
#include "adIO.h"
#include "adFileStream.h"
#include "adException.h"
#include <algorithm>
#include <limits>
#include <memory>

namespace ad
{
    const TChar FILE_EXTENSION[] = TEXT(".adi");

    const TChar INDEX_FILE_NAME[] = TEXT("index");
    const TChar BACKUP_FILE_NAME[] = TEXT("backup");

    const char INDEX_CONTROL_BYTES[] = "adii";
    const char DATA_CONTROL_BYTES[] = "adid";

    // Data files use signed short keys and the writer allocates keys from zero.
    static const size_t IMAGE_DATA_INDEX_RECORD_COUNT_MAX = 32768;
    static const size_t IMAGE_DATA_DATABASE_MEMORY_MAX = 1024u * 1024u * 1024u;

    static size_t MaxImageDataRecordsPerFile(size_t reducedImageSize)
    {
        if (reducedImageSize < REDUCED_IMAGE_SIZE_MIN ||
            reducedImageSize % REDUCED_IMAGE_SIZE_MIN != 0)
            return 0;
        const size_t ratio = reducedImageSize / REDUCED_IMAGE_SIZE_MIN;
        if (ratio == 0 || ratio > (std::numeric_limits<size_t>::max)() / ratio)
            return 0;
        const size_t area = ratio * ratio;
        return area == 0 ? 0 : IMAGE_DATA_FILE_SIZE_MAX / area;
    }

    static size_t MaxImageDataRecordsInMemory(size_t reducedImageSize)
    {
        if (reducedImageSize != 0 &&
            reducedImageSize > (std::numeric_limits<size_t>::max)() / reducedImageSize)
            return 0;
        size_t bytesPerRecord = reducedImageSize * reducedImageSize;
        const size_t overhead = FAST_DATA_SIZE + COLOR_DATA_SIZE + sizeof(TImageData) + 256;
        if (bytesPerRecord > (std::numeric_limits<size_t>::max)() - overhead)
            return 0;
        bytesPerRecord += overhead;
        return bytesPerRecord == 0 ? 0 : IMAGE_DATA_DATABASE_MEMORY_MAX / bytesPerRecord;
    }

    //-------------------------------------------------------------------------

    TImageDataStorage::TImageDataStorage(TEngine *pEngine)
        : m_pStatus(pEngine->Status()),
          m_pOptions(pEngine->Options()),
          m_needToSave(false),
          m_rebuildDatabase(false),
          m_loadedBackup(false)
    {
    }

    TImageDataStorage::TStorage::iterator TImageDataStorage::Find(const TImageInfo& imageInfo)
    {
        TStorage::iterator it = m_storage.lower_bound(imageInfo.hash);
        TStorage::iterator itEnd = m_storage.upper_bound(imageInfo.hash);
        for (; it != itEnd; ++it)
        {
            if (TPath::EqualByPath(it->second->path, imageInfo.path))
                return it;
        }
        return m_storage.end();
    }

    TImageDataStorage::TStorage::iterator TImageDataStorage::Insert(TImageData* pImageData)
    {
        return m_storage.insert(TStorage::value_type(pImageData->hash, pImageData));
    }

    void TImageDataStorage::ClearMemory()
    {
        for (TStorage::iterator it = m_storage.begin(); it != m_storage.end(); ++it)
            delete it->second;
        m_storage.clear();
    }

    void TImageDataStorage::Check()
    {
        m_pStatus->Reset();
        size_t size = m_storage.size(), i = 0;
        for (TStorage::iterator it = m_storage.begin(); it != m_storage.end();)
        {
            if (m_pStatus->Stopped())
                break;

            if (!it->second->Actual(true))
            {
                delete it->second;
                it = m_storage.erase(it);
            }
            else
                ++it;

            m_pStatus->SetProgress(i++, size);
        }
        m_pStatus->Reset();
    }

    // Loads image data from the cache storage.
    TImageDataPtr TImageDataStorage::Get(const TImageInfo& imageInfo)
    {
        TStorage::iterator it = Find(imageInfo);
        if (it != m_storage.end())
        {
            if (it->second->size != imageInfo.size || it->second->time != imageInfo.time)
            {
                delete it->second;
                it->second = new TImageData(imageInfo, m_pOptions->advanced.reducedImageSize);
                m_needToSave = true;
            }
        }
        else
        {
            it = Insert(new TImageData(imageInfo, m_pOptions->advanced.reducedImageSize));
            m_needToSave = true;
        }
        return it->second;
    }

    adError TImageDataStorage::Load(const TChar *path, bool allLoad)
    {
        ClearMemory();
        m_needToSave = false;
        m_rebuildDatabase = false;
        m_loadedBackup = false;

        if (!IsDirectoryExists(path))
        {
            m_needToSave = true;
            m_rebuildDatabase = true;
            return AD_ERROR_DIRECTORY_IS_NOT_EXIST;
        }

        const TString indexFile = CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION);
        const TString backupFile = CreatePath(path, TString(BACKUP_FILE_NAME) + FILE_EXTENSION);

        // Each candidate is loaded transactionally with respect to m_storage.
        // If an index is readable but one of its referenced data files is not,
        // discard every record loaded from it before trying the backup index.
        const auto tryLoadCandidate = [&](const TChar *fileName) -> adError
        {
            ClearMemory();
            m_needToSave = false;

            TIndex index;
            if (!LoadIndex(index, fileName, allLoad))
                return AD_ERROR_INVALID_FILE_FORMAT;

            const size_t totalRecordLimit = MaxImageDataRecordsInMemory(
                m_pOptions->advanced.reducedImageSize);
            if (totalRecordLimit == 0)
                return AD_ERROR_INVALID_FILE_FORMAT;

            size_t totalRecords = 0;
            for (TIndex::iterator it = index.begin(); it != index.end(); ++it)
            {
                if (it->second.type != TData::Old)
                    continue;
                if (it->second.size == 0 || it->second.size > totalRecordLimit - totalRecords)
                    return AD_ERROR_INVALID_FILE_FORMAT;
                totalRecords += it->second.size;
            }

            m_pStatus->Reset();
            size_t completedRecords = 0;
            for (TIndex::iterator it = index.begin(); it != index.end(); ++it)
            {
                if (m_pStatus->Stopped())
                {
                    m_pStatus->Reset();
                    ClearMemory();
                    m_needToSave = false;
                    return AD_ERROR_UNKNOWN;
                }

                if (it->second.type == TData::Old)
                {
                    if (!LoadData(it->second, path, it->second.key))
                    {
                        m_pStatus->Reset();
                        ClearMemory();
                        m_needToSave = false;
                        return AD_ERROR_INVALID_FILE_FORMAT;
                    }
                    m_pStatus->SetProgress(completedRecords, totalRecords);
                    completedRecords += it->second.size;
                }
            }
            m_pStatus->Reset();
            return AD_OK;
        };

        adError primaryError = tryLoadCandidate(indexFile.c_str());
        if (primaryError == AD_OK)
            return AD_OK;

        adError backupError = tryLoadCandidate(backupFile.c_str());
        if (backupError == AD_OK)
        {
            // A valid backup recovered the cache. Remember its provenance so
            // the next save does not trust a structurally readable but unusable
            // primary index over the candidate that was fully validated.
            m_needToSave = true;
            m_loadedBackup = true;
            return AD_OK;
        }

        // Neither the primary nor backup database is complete. The cache is
        // optional, so clear partial records and mark it for a clean rebuild on
        // the next save. Search must never consume a partially loaded database.
        ClearMemory();
        m_needToSave = true;
        m_rebuildDatabase = true;
        m_loadedBackup = false;
        return backupError != AD_ERROR_INVALID_FILE_FORMAT ? backupError : primaryError;
    }

    bool TImageDataStorage::LoadIndexForSave(TIndex & index, const TChar *path, bool allLoad) const
    {
        const TString primaryFile = CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION);
        const TString backupFile = CreatePath(path, TString(BACKUP_FILE_NAME) + FILE_EXTENSION);
        TIndex primaryIndex;
        TIndex backupIndex;
        const bool primaryValid = LoadIndex(primaryIndex, primaryFile.c_str(), allLoad);
        const bool backupValid = LoadIndex(backupIndex, backupFile.c_str(), allLoad);

        // Load() fully validated the candidate whose provenance is recorded in
        // m_loadedBackup. Prefer that same generation. Do not persist records
        // from the alternate generation: its data files were not validated as a
        // set. Its keys are still reserved until both replacement indexes have
        // been committed, so a retry cannot overwrite the fallback's data files.
        // A later save may be retried after the primary has been committed but
        // the backup copy failed. In that state, keys present only in the old
        // backup must not be reused for new data files, or the fallback backup
        // would be destroyed before its replacement is committed.
        const auto reserveOtherGenerationKeys = [](TIndex & selected, const TIndex & other)
        {
            for (TIndex::const_iterator it = other.begin(); it != other.end(); ++it)
            {
                if (selected.find(it->first) != selected.end())
                    continue;

                TData reserved(it->second.key);
                reserved.type = TData::Old;
                reserved.size = it->second.size;
                reserved.first = it->second.first;
                reserved.last = it->second.last;
                selected.insert(TIndex::value_type(reserved.key, reserved));
            }
        };

        if (m_loadedBackup)
        {
            if (!backupValid)
            {
                index.clear();
                return false;
            }
            index.swap(backupIndex);
            if (primaryValid)
                reserveOtherGenerationKeys(index, primaryIndex);
            return true;
        }

        if (primaryValid)
        {
            index.swap(primaryIndex);
            if (backupValid)
                reserveOtherGenerationKeys(index, backupIndex);
            return true;
        }

        if (backupValid)
        {
            index.swap(backupIndex);
            return true;
        }

        index.clear();
        return false;
    }

    adError TImageDataStorage::Save(const TChar *path)
    {
        if (!IsDirectoryExists(path))
            return AD_ERROR_DIRECTORY_IS_NOT_EXIST;

        if (m_needToSave || m_rebuildDatabase)
        {
            TIndex index;
            if (!m_rebuildDatabase && !LoadIndexForSave(index, path, false))
            {
                const TString primaryFile = CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION);
                const TString backupFile = CreatePath(path, TString(BACKUP_FILE_NAME) + FILE_EXTENSION);
                if (IsFileExists(primaryFile.c_str()) || IsFileExists(backupFile.c_str()))
                    m_rebuildDatabase = true;
                index.clear();
            }

            if (!UpdateIndex(index))
                return AD_ERROR_INVALID_FILE_FORMAT;

            // SaveIndex writes all data files first, then atomically replaces the
            // primary index. The old primary index therefore remains usable if a
            // data-file write fails midway through this operation.
            if (!SaveIndex(index, path))
                return AD_ERROR_CANT_WRITE_FILE;

            // The new primary index is now complete. From this point onward it
            // is the preferred candidate even if committing the backup fails.
            m_rebuildDatabase = false;
            m_loadedBackup = false;
            m_needToSave = true;

            const TString indexFile = CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION);
            const TString backupFile = CreatePath(path, TString(BACKUP_FILE_NAME) + FILE_EXTENSION);
            const TString backupTempFile = CreatePath(path, TEXT("backup.tmp.adi"));

            // Stage the backup separately. Do not remove old data records until
            // both the primary and backup indexes refer to the new complete set.
            if (!::CopyFile(indexFile.c_str(), backupTempFile.c_str(), FALSE))
            {
                ::DeleteFile(backupTempFile.c_str());
                return AD_ERROR_CANT_WRITE_FILE;
            }
            if (!::MoveFileEx(backupTempFile.c_str(), backupFile.c_str(),
                MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
            {
                ::DeleteFile(backupTempFile.c_str());
                return AD_ERROR_CANT_WRITE_FILE;
            }

            if (!m_rebuildDatabase)
                DeleteOldIndex(index, path);

            m_needToSave = false;
            m_rebuildDatabase = false;
        }

        return AD_OK;
    }

    adError TImageDataStorage::ClearDatabase(const TChar *directory)
    {
        const adError loadError = Load(directory, true);
        if (loadError != AD_OK)
        {
            ClearMemory();
            return loadError;
        }

        Check();

        // Reload the metadata for the fully validated generation. New records
        // must not overwrite files referenced by the candidate that was loaded.
        TIndex index;
        const TString indexFile = CreatePath(directory, TString(INDEX_FILE_NAME) + FILE_EXTENSION);
        const TString backupFile = CreatePath(directory, TString(BACKUP_FILE_NAME) + FILE_EXTENSION);
        if (!LoadIndexForSave(index, directory, true))
        {
            ClearMemory();
            m_needToSave = true;
            m_rebuildDatabase = true;
            return AD_ERROR_INVALID_FILE_FORMAT;
        }

        if (!UpdateIndex(index))
        {
            ClearMemory();
            return AD_ERROR_INVALID_FILE_FORMAT;
        }

        // Keep the old data files and backup index until the replacement
        // primary and backup indexes have both been committed successfully.
        if (!SaveIndex(index, directory))
        {
            ClearMemory();
            m_needToSave = true;
            return AD_ERROR_CANT_WRITE_FILE;
        }

        m_rebuildDatabase = false;
        m_loadedBackup = false;
        m_needToSave = true;

        const TString backupTempFile = CreatePath(directory, TEXT("backup.tmp.adi"));
        if (!::CopyFile(indexFile.c_str(), backupTempFile.c_str(), FALSE))
        {
            ::DeleteFile(backupTempFile.c_str());
            ClearMemory();
            m_needToSave = true;
            return AD_ERROR_CANT_WRITE_FILE;
        }
        if (!::MoveFileEx(backupTempFile.c_str(), backupFile.c_str(),
            MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
        {
            ::DeleteFile(backupTempFile.c_str());
            ClearMemory();
            m_needToSave = true;
            return AD_ERROR_CANT_WRITE_FILE;
        }

        DeleteOldIndex(index, directory);
        ClearMemory();
        m_needToSave = false;
        m_rebuildDatabase = false;
        return AD_OK;
    }

    void TImageDataStorage::CreateSorted(TVector & sorted) const
    {
        sorted.clear();

        size_t size = 0;
        for (TStorage::const_iterator it = m_storage.begin(); it != m_storage.end(); ++it)
        {
            if (it->second->NeedToSave())
                ++size;
        }

        if (size)
        {
            sorted.reserve(size);
            for (TStorage::const_iterator it = m_storage.begin(); it != m_storage.end(); ++it)
            {
                if (it->second->NeedToSave())
                    sorted.push_back(it->second);
            }

            struct TPathComparer
            {
                bool operator ()(const TImageDataPtr pImageData1, const TImageDataPtr pImageData2) const
                {
                    return TPath::LesserByPath(pImageData1->path, pImageData2->path);
                }
            };
            std::sort(sorted.begin(), sorted.end(), TPathComparer());
        }
    }

    // Keep records whose paths are included by the current search paths.
    void TImageDataStorage::SetOld(TIndex & index, bool allLoad) const
    {
        for (TIndex::iterator it = index.begin(); it != index.end(); ++it)
        {
            TData & data = it->second;
            if (allLoad)
                data.type = TData::Old;
            else
            {
                for (size_t i = 0; i < m_pOptions->searchPaths.Size(); ++i)
                {
                    const TPath & path = m_pOptions->searchPaths[i];
                    if ((!TPath::LesserByPath(path, data.first) && !TPath::BiggerByPath(path, data.last))
                        || path.IsSubPath(data.first) || path.IsSubPath(data.last))
                    {
                        data.type = TData::Old;
                        break;
                    }
                }
            }
        }
    }

    // Prepare records for persistence.
    bool TImageDataStorage::UpdateIndex(TIndex & index) const
    {
        const size_t dataSizeMax = MaxImageDataRecordsPerFile(
            m_pOptions->advanced.reducedImageSize);
        if (dataSizeMax == 0 || index.size() > IMAGE_DATA_INDEX_RECORD_COUNT_MAX)
            return false;

        TVector sorted;
        CreateSorted(sorted);

        const size_t requiredFiles = sorted.empty() ? 0 : 1 + (sorted.size() - 1) / dataSizeMax;
        if (requiredFiles > IMAGE_DATA_INDEX_RECORD_COUNT_MAX - index.size())
            return false;

        int nextKey = 0;
        for (size_t begin = 0; begin < sorted.size();)
        {
            while (nextKey <= (std::numeric_limits<short>::max)() &&
                index.find(static_cast<short>(nextKey)) != index.end())
                ++nextKey;

            if (nextKey > (std::numeric_limits<short>::max)())
                return false;

            const short key = static_cast<short>(nextKey++);
            const size_t chunkSize = (std::min)(dataSizeMax, sorted.size() - begin);
            const size_t end = begin + chunkSize;

            TData & data = index[key];
            data.type = TData::New;
            data.key = key;
            data.size = chunkSize;
            data.first = sorted[begin]->path;
            data.last = sorted[end - 1]->path;
            data.data = TVector(sorted.begin() + begin, sorted.begin() + end);
            begin = end;
        }
        return true;
    }

    // Delete data files belonging to records no longer referenced by the index.
    void TImageDataStorage::DeleteOldIndex(TIndex & index, const TChar *path) const
    {
        for (TIndex::const_iterator it = index.begin(); it != index.end(); ++it)
        {
            if (it->second.type == TData::Old)
            {
                TString fileName = CreatePath(path, GetDataFileName(it->second.key));
                if (IsFileExists(fileName.c_str()))
                    ::DeleteFile(fileName.c_str());
            }
        }
    }

    TString TImageDataStorage::GetDataFileName(short key) const
    {
        TStringStream ss;
        ss << std::hex << ((key >> 12) & 0xF) << ((key >> 8) & 0xF)
           << ((key >> 4) & 0xF) << ((key >> 0) & 0xF) << FILE_EXTENSION;
        return ss.str();
    }

    // Save data files before writing a new index. The temporary index is moved
    // into place only after every referenced data file has been written.
    bool TImageDataStorage::SaveIndex(const TIndex & index, const TChar *path) const
    {
        size_t size = 0;
        size_t dataSize = 0;
        for (TIndex::const_iterator it = index.begin(); it != index.end(); ++it)
        {
            if (it->second.type == TData::New || it->second.type == TData::Skip)
            {
                ++size;
                if (it->second.type == TData::New)
                    dataSize += it->second.size;
            }
        }

        const TString indexTempFile = CreatePath(path, TEXT("index.tmp.adi"));
        const TString indexFile = CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION);
        m_pStatus->Reset();

        try
        {
            size_t progress = 0;
            for (TIndex::const_iterator it = index.begin(); it != index.end(); ++it)
            {
                if (it->second.type == TData::New)
                {
                    if (!SaveData(it->second, path))
                    {
                        ::DeleteFile(indexTempFile.c_str());
                        m_pStatus->Reset();
                        return false;
                    }
                    m_pStatus->SetProgress(progress, dataSize);
                    progress += it->second.size;
                }
            }

            {
                TOutputFileStream outputFile(indexTempFile.c_str(), INDEX_CONTROL_BYTES);
                outputFile.Save(m_pOptions->advanced.reducedImageSize);
                outputFile.SaveSize(size);

                for (TIndex::const_iterator it = index.begin(); it != index.end(); ++it)
                {
                    if (it->second.type == TData::New || it->second.type == TData::Skip)
                    {
                        outputFile.Save(it->second.key);
                        outputFile.Save(it->second.first);
                        outputFile.Save(it->second.last);
                        outputFile.SaveSize(it->second.size);
                    }
                }
            }

            if (!::MoveFileEx(indexTempFile.c_str(), indexFile.c_str(),
                MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH))
            {
                ::DeleteFile(indexTempFile.c_str());
                m_pStatus->Reset();
                return false;
            }
        }
        catch (...)
        {
            ::DeleteFile(indexTempFile.c_str());
            m_pStatus->Reset();
            return false;
        }

        m_pStatus->Reset();
        return true;
    }

    // Save image records for one data-file key.
    bool TImageDataStorage::SaveData(const TData & data, const TChar *path) const
    {
        try
        {
            TString fileName = CreatePath(path, GetDataFileName(data.key));
            TOutputFileStream outputFile(fileName.c_str(), DATA_CONTROL_BYTES);

            outputFile.Save(m_pOptions->advanced.reducedImageSize);
            outputFile.Save(data.key);
            outputFile.Save(data.first);
            outputFile.Save(data.last);
            outputFile.SaveSize(data.size);
            for (size_t i = 0; i < data.data.size(); ++i)
                outputFile.Save(*data.data[i]);
        }
        catch (...)
        {
            return false;
        }
        return true;
    }

    bool TImageDataStorage::LoadIndex(TIndex & index, const TChar *fileName, bool allLoad) const
    {
        try
        {
            TInputFileStream inputFile(fileName, INDEX_CONTROL_BYTES);
            inputFile.Check<TUInt32>(m_pOptions->advanced.reducedImageSize);

            const size_t maxDataRecords = MaxImageDataRecordsPerFile(
                m_pOptions->advanced.reducedImageSize);
            if (maxDataRecords == 0)
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);

            size_t size = inputFile.LoadSizeChecked(IMAGE_DATA_INDEX_RECORD_COUNT_MAX);
            index.clear();
            for (size_t i = 0; i < size; ++i)
            {
                TData data;
                inputFile.Load(data.key);
                if (data.key < 0 || index.find(data.key) != index.end())
                    throw TException(AD_ERROR_INVALID_FILE_FORMAT);
                inputFile.Load(data.first);
                inputFile.Load(data.last);
                inputFile.LoadSizeChecked(data.size, maxDataRecords);
                if (data.size == 0 || TPath::BiggerByPath(data.first, data.last))
                    throw TException(AD_ERROR_INVALID_FILE_FORMAT);
                index.insert(TIndex::value_type(data.key, data));
            }

            SetOld(index, allLoad);
        }
        catch (...)
        {
            index.clear();
            return false;
        }
        return true;
    }

    // Load the data file referenced by one index record.
    bool TImageDataStorage::LoadData(TData & data, const TChar *path, short key)
    {
        try
        {
            TString fileName = CreatePath(path, GetDataFileName(key));
            TInputFileStream inputFile(fileName.c_str(), DATA_CONTROL_BYTES);

            inputFile.Check<TUInt32>(m_pOptions->advanced.reducedImageSize);
            inputFile.LoadChecked(data.key, key, key);

            TPath first;
            TPath last;
            inputFile.Load(first);
            inputFile.Load(last);
            if (!TPath::EqualByPath(first, data.first) ||
                !TPath::EqualByPath(last, data.last))
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);

            const size_t maxDataRecords = MaxImageDataRecordsPerFile(
                m_pOptions->advanced.reducedImageSize);
            if (maxDataRecords == 0)
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);

            const size_t actualRecordCount = inputFile.LoadSizeChecked(maxDataRecords);
            if (actualRecordCount != data.size)
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);

            TImageData imageData(m_pOptions->advanced.reducedImageSize);
            for (size_t i = 0; i < data.size; ++i)
            {
                inputFile.Load(imageData);
                if (Find(imageData) == m_storage.end())
                {
                    std::unique_ptr<TImageData> loadedImage(new TImageData(imageData));
                    Insert(loadedImage.get());
                    loadedImage.release();
                }
            }

            // Older cached records need a new decode pass for current metrics.
            if (inputFile.Version() < FILE_VERSION)
                m_needToSave = true;
        }
        catch (...)
        {
            return false;
        }
        return true;
    }

    void TImageDataStorage::SetSaveState(const bool needToSave)
    {
        m_needToSave = needToSave;
    }
}
