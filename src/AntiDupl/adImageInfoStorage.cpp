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
#include "adIO.h"
#include "adEngine.h"
#include "adStatus.h"
#include "adImageInfoStorage.h"
#include "adFileStream.h"

#include <memory>
#include <new>

namespace ad
{
    // A corrupt index must not be able to reserve billions of image records.
    // One million entries is already substantially above normal desktop use.
    static const size_t IMAGE_INFO_RECORD_COUNT_MAX = 1000000;

    TImageInfoStorage::TImageInfoStorage(TEngine *pEngine)
        :m_pStatus(pEngine->Status())
    {
    }

    TImageInfoPtr TImageInfoStorage::Add(const TImageInfoPtr pImageInfo)
    {
        TAddMap::iterator it = m_addMap.find(pImageInfo);
        if (it == m_addMap.end())
        {
            TImageInfoPtr p = new TImageInfo(*pImageInfo);
            TAddMap::iterator insertedIt;
            bool inserted = false;
            try
            {
                std::pair<TAddMap::iterator, bool> insertedPair =
                    m_addMap.insert(TAddMap::value_type(pImageInfo, p));
                if (!insertedPair.second)
                {
                    delete p;
                    return insertedPair.first->second;
                }
                insertedIt = insertedPair.first;
                inserted = true;
                m_mainList.push_back(p);
            }
            catch (...)
            {
                if (inserted)
                    m_addMap.erase(insertedIt);
                delete p;
                throw;
            }
            return p;
        }
        return it->second;
    }

    TImageInfoPtr TImageInfoStorage::Get(size_t index) const
    {
        return (index < m_loadVector.size() ? m_loadVector[index] : NULL);
    }

    void TImageInfoStorage::Load(const TInputFileStream & inputFile, bool check)
    {
        Clear();

        const size_t size = inputFile.LoadSizeChecked(IMAGE_INFO_RECORD_COUNT_MAX);
        try
        {
            m_loadVector.reserve(size);
        }
        catch (const std::bad_alloc &)
        {
            throw TException(AD_ERROR_INVALID_FILE_FORMAT);
        }

        TImageInfo imageInfo;
        for (size_t i = 0; i < size; i++)
        {
            try
            {
                inputFile.Load(imageInfo);
                std::unique_ptr<TImageInfo> pImageInfo(new TImageInfo(imageInfo));
                // Insert into the owning list first. If vector insertion fails,
                // undo the list insertion before unique_ptr releases the item.
                m_mainList.push_back(pImageInfo.get());
                try
                {
                    m_loadVector.push_back(pImageInfo.get());
                }
                catch (...)
                {
                    m_mainList.pop_back();
                    throw;
                }
                pImageInfo.release();
            }
            catch (const std::bad_alloc &)
            {
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);
            }

            m_pStatus->SetProgress(i, size);
            if (m_pStatus->Stopped())
                return;
        }

        for (size_t i = 0; i < size; i++)
        {
            TImageInfo *pImageInfo = m_loadVector[i];
            pImageInfo->removed = check && !pImageInfo->Actual();
            m_pStatus->SetProgress(i, size);
            if (m_pStatus->Stopped())
                return;
        }
    }

    void TImageInfoStorage::Save(const TOutputFileStream & outputFile) const
    {
        size_t size = m_mainList.size();
        outputFile.SaveSize(size);
        size_t index = 0;
        for (TMainList::const_iterator it = m_mainList.begin(); it != m_mainList.end(); ++it, ++index)
        {
            (*it)->index = index;
            outputFile.Save(**it);
            m_pStatus->SetProgress(index, size);
            if (m_pStatus->Stopped())
                return;
        }
    }

    void TImageInfoStorage::Clear()
    {
        for (TMainList::iterator it = m_mainList.begin(); it != m_mainList.end(); ++it)
            delete *it;
        m_mainList.clear();
        m_loadVector.clear();
        m_addMap.clear();
    }

    void TImageInfoStorage::RemoveUnlinked()
    {
        for (TMainList::iterator it = m_mainList.begin(); it != m_mainList.end();)
        {
            if ((*it)->links == 0)
            {
                delete *it;
                it = m_mainList.erase(it);
            }
            else
                ++it;
        }
    }
}
