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
		:m_pStatus(pEngine->Status()),
		m_pOptions(pEngine->Options()), 
		m_needToSave (false)
	{
	}

	TImageDataStorage::TStorage::iterator TImageDataStorage::Find(const TImageInfo& imageInfo)
	{
		TStorage::iterator it = m_storage.lower_bound(imageInfo.hash);
		TStorage::iterator itEnd = m_storage.upper_bound(imageInfo.hash);
		for(;it != itEnd; ++it)
		{
			if(TPath::EqualByPath(it->second->path, imageInfo.path))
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
		for(TStorage::iterator it = m_storage.begin(); it != m_storage.end(); ++it)
			delete it->second;
		m_storage.clear();
	}

	void TImageDataStorage::Check()
	{
		m_pStatus->Reset();
		size_t size = m_storage.size(), i = 0;
		for(TStorage::iterator it = m_storage.begin(); it != m_storage.end(); )
		{
			if(m_pStatus->Stopped())
				break;

			if(!it->second->Actual(true))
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

	// Загружает в хранилише m_storage переданный файл
	TImageDataPtr TImageDataStorage::Get(const TImageInfo& imageInfo)
	{
		TStorage::iterator it = Find(imageInfo);
		// Если файл найден в хранилише
		if(it != m_storage.end())
		{
			if(it->second->size != imageInfo.size || it->second->time != imageInfo.time)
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
		if(!IsDirectoryExists(path))
			return AD_ERROR_DIRECTORY_IS_NOT_EXIST;

		TIndex index;
		if( LoadIndex(index, CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION).c_str(), allLoad) || 
			LoadIndex(index, CreatePath(path, TString(BACKUP_FILE_NAME) + FILE_EXTENSION).c_str(), allLoad))
		{
			size_t size = 0;
            const size_t totalRecordLimit = MaxImageDataRecordsInMemory(
                m_pOptions->advanced.reducedImageSize);
            if (totalRecordLimit == 0)
                return AD_ERROR_INVALID_FILE_FORMAT;
			for(TIndex::iterator it = index.begin(); it != index.end(); ++it)
				if(it->second.type == TData::Old)
                {
                    if (it->second.size > totalRecordLimit - size)
                        return AD_ERROR_INVALID_FILE_FORMAT;
					size += it->second.size;
                }

			m_pStatus->Reset();
			size_t i = 0;
			for(TIndex::iterator it = index.begin(); it != index.end(); ++it)
			{
				if(m_pStatus->Stopped())
				{
					m_pStatus->Reset();
					return AD_ERROR_UNKNOWN;
				}

				if(it->second.type == TData::Old)
				{
					if (!LoadData(it->second, path, it->second.key))
						return AD_ERROR_UNKNOWN;
					m_pStatus->SetProgress(i, size);
					i += it->second.size;
				}
			}
			m_pStatus->Reset();
			return AD_OK;
		}
		return AD_ERROR_UNKNOWN;
	}

	adError TImageDataStorage::Save(const TChar *path)
	{
		if(!IsDirectoryExists(path))
			return AD_ERROR_DIRECTORY_IS_NOT_EXIST;

		if (m_needToSave)
		{
			TIndex index;
			if(!LoadIndex(index, CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION).c_str()))
				LoadIndex(index, CreatePath(path, TString(BACKUP_FILE_NAME) + FILE_EXTENSION).c_str());
            if (!UpdateIndex(index))
                return AD_ERROR_INVALID_FILE_FORMAT;
			if(SaveIndex(index, path))
			{
				DeleteOldIndex(index, path);
				::CopyFile(
					CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION).c_str(),
					CreatePath(path, TString(BACKUP_FILE_NAME) + FILE_EXTENSION).c_str(),
					FALSE);
				m_needToSave = false;
				return AD_OK;
			}
		}
		
		return AD_OK;
	}

	adError TImageDataStorage::ClearDatabase(const TChar *directory)
	{
		if (Load(directory, true) == AD_OK)
		{
			Check();

			TIndex index;
            if (!UpdateIndex(index))
            {
                ClearMemory();
                return AD_ERROR_INVALID_FILE_FORMAT;
            }

            // Do not delete the existing database until the replacement index
            // and record layout have passed all capacity checks.
            DeleteFiles(directory, FILE_EXTENSION);
			if(SaveIndex(index, directory))
			{
				ClearMemory();
				return AD_OK;
			}
		}
		ClearMemory();
		return AD_ERROR_UNKNOWN;
	}


	void TImageDataStorage::CreateSorted(TVector & sorted) const
	{
		sorted.clear();

		size_t size = 0;
		for(TStorage::const_iterator it = m_storage.begin(); it != m_storage.end(); ++it)
		{
			if(it->second->NeedToSave()) //data filled
				size++;
		}

		if(size)
		{
			sorted.reserve(size);
			size_t i = 0;
			for(TStorage::const_iterator it = m_storage.begin(); it != m_storage.end(); ++it)
			{
				if(it->second->NeedToSave())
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

	// Если файлы есть в путях поиска то оставляем в базе.
	void TImageDataStorage::SetOld(TIndex & index, bool allLoad) const
	{
		for(TIndex::iterator it = index.begin(); it != index.end(); ++it)
		{
			TData & data = it->second;
			if (allLoad)
				data.type = TData::Old;
			else
			{
				for(size_t i = 0; i < m_pOptions->searchPaths.Size(); ++i)
				{
					const TPath & path = m_pOptions->searchPaths[i];
					if((!TPath::LesserByPath(path, data.first) && !TPath::BiggerByPath(path, data.last)) 
						|| path.IsSubPath(data.first) || path.IsSubPath(data.last))
					{
						data.type = TData::Old;
						break;
					}
				}
			}
		}
	}

	// Заполняем TData данные для хранения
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
        for (size_t begin = 0; begin < sorted.size(); )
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

	//удаляем старый файл хранилища изображений
	void TImageDataStorage::DeleteOldIndex(TIndex & index, const TChar *path) const
	{
		for(TIndex::const_iterator it = index.begin(); it != index.end(); ++it)
		{
			if(it->second.type == TData::Old)
			{
				TString fileName = CreatePath(path, GetDataFileName(it->second.key));
				if(IsFileExists(fileName.c_str()))
				{
					::DeleteFile(fileName.c_str());
				}
			}
		}
	}

	TString TImageDataStorage::GetDataFileName(short key) const
	{
		TStringStream ss;
		ss << std::hex << ((key >> 12)&0xF) << ((key >> 8)&0xF) << ((key >> 4)&0xF) << ((key >> 0)&0xF) << FILE_EXTENSION;
		return ss.str();
	}

	// Сохранение данных в файл
	bool TImageDataStorage::SaveIndex(const TIndex & index, const TChar *path) const
	{
		size_t size = 0, dataSize = 0;
		for(TIndex::const_iterator it = index.begin(); it != index.end(); ++it)
		{
			if(it->second.type == TData::New || it->second.type == TData::Skip)
			{
				size++;
				if(it->second.type == TData::New)
					dataSize += it->second.size;
			}
		}

		bool dataSaveResult = true;
		m_pStatus->Reset();
		try
		{
			TString fileName = CreatePath(path, TString(INDEX_FILE_NAME) + FILE_EXTENSION);
			// Файл индекса
			TOutputFileStream outputFile(fileName.c_str(), INDEX_CONTROL_BYTES);

			outputFile.Save(m_pOptions->advanced.reducedImageSize);
			outputFile.SaveSize(size);

			size_t i = 0;
			for(TIndex::const_iterator it = index.begin(); it != index.end(); ++it)
			{
				if(it->second.type == TData::New || it->second.type == TData::Skip)
				{
					outputFile.Save(it->second.key);
					outputFile.Save(it->second.first);
					outputFile.Save(it->second.last);
					outputFile.SaveSize(it->second.size);
					if(it->second.type == TData::New)
					{
						dataSaveResult = SaveData(it->second, path) && dataSaveResult;
						m_pStatus->SetProgress(i, dataSize);
						i += it->second.size;
					}
				}
			}
		}
		catch (TException e)
		{
			dataSaveResult = e.Error == AD_OK;
		}
		m_pStatus->Reset();

		return dataSaveResult;
	}

	// Сохранение данных о картинках в 0000.adi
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
			// Сохраняем количество изображений
			outputFile.SaveSize(data.size); 
			for(size_t i = 0; i < data.data.size(); ++i)
				outputFile.Save(*data.data[i]);
		}
		catch (TException e)
		{
			return e.Error == AD_OK;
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
			for(size_t i = 0; i < size; i++)
			{
				TData data;
				inputFile.Load(data.key);
                if (data.key < 0 || index.find(data.key) != index.end())
                    throw TException(AD_ERROR_INVALID_FILE_FORMAT);
				inputFile.Load(data.first);
				inputFile.Load(data.last);
                inputFile.LoadSizeChecked(data.size, maxDataRecords);
				index.insert(TIndex::value_type(data.key, data));
			}

			SetOld(index, allLoad);
		}
		catch (TException e)
		{
            index.clear();
			return e.Error == AD_OK;
		}
        catch (...)
        {
            index.clear();
            return false;
        }
		return true;
	}

	//key - номер файла индекса 0001.adi - 1
	bool TImageDataStorage::LoadData(TData & data, const TChar *path, short key)
	{
		try
		{
			TString fileName = CreatePath(path, GetDataFileName(key));
			TInputFileStream inputFile(fileName.c_str(), DATA_CONTROL_BYTES);

			inputFile.Check<TUInt32>(m_pOptions->advanced.reducedImageSize);

			inputFile.LoadChecked(data.key, key, key);
			inputFile.Load(data.first);
			inputFile.Load(data.last);
            const size_t maxDataRecords = MaxImageDataRecordsPerFile(
                m_pOptions->advanced.reducedImageSize);
            if (maxDataRecords == 0)
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);
            const size_t expectedRecordCount = data.size;
            const size_t actualRecordCount = inputFile.LoadSizeChecked(maxDataRecords);
            if (actualRecordCount != expectedRecordCount)
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);

			TImageData imageData(m_pOptions->advanced.reducedImageSize);
			for(size_t i = 0; i < data.size; i++)
			{
				inputFile.Load(imageData);
				if(Find(imageData) == m_storage.end())
                {
                    std::unique_ptr<TImageData> loadedImage(new TImageData(imageData));
                    Insert(loadedImage.get());
                    loadedImage.release();
                }
			}
			// Records of an older format are filled again during the search
			// (TInputFileStream::Load). Unless the database is saved then, it
			// keeps the old records, and every search decodes those images
			// again.
			if(inputFile.Version() < FILE_VERSION)
				m_needToSave = true;
		}
		catch (TException e)
		{
			return e.Error == AD_OK;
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
