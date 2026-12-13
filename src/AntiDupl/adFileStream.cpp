/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2023 Yermalayeu Ihar,
*               2013-2018 Borisov Dmitry.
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

#include "adFileStream.h"
#include "adPath.h"
#include "adImageInfo.h"
#include "adImageData.h"
#include "adFileUtils.h"
#include "adResult.h"

namespace ad
{
    static const size_t FILE_STREAM_STRING_SIZE_MAX = 16u * 1024u * 1024u;

    TFileStream::TFileStream(const TChar * fileName, const char * format)
        : m_fileName(fileName)
        , m_format(format)
        , m_hFile(INVALID_HANDLE_VALUE)
        , m_version(FILE_VERSION)
    {
    }

    TFileStream::~TFileStream()
    {
        if (m_hFile != INVALID_HANDLE_VALUE)
            ::CloseHandle(m_hFile);
    }

    TInputFileStream::TInputFileStream(const TChar * fileName, const char * format_)
        : TFileStream(fileName, format_)
    {
        if (!IsFileExists(fileName))
            throw TException(AD_ERROR_FILE_IS_NOT_EXIST);

        m_hFile = CreateFile(m_fileName.c_str(), GENERIC_READ, 0, NULL, OPEN_EXISTING, 0, NULL);
        if (m_hFile == INVALID_HANDLE_VALUE)
            throw TException(AD_ERROR_CANT_OPEN_FILE);

        try
        {
            std::string format = m_format;
            Load((void*)format.c_str(), m_format.size());
            if (format != m_format)
                throw TException(AD_ERROR_INVALID_FILE_FORMAT);

            m_version = LoadChecked<TUInt32>(1, FILE_VERSION);
        }
        catch (...)
        {
            ::CloseHandle(m_hFile);
            m_hFile = INVALID_HANDLE_VALUE;
            throw;
        }
    }

    size_t TInputFileStream::LoadSize() const
    {
        const TUInt64 size = Load<TUInt64>();
        if (size > static_cast<TUInt64>((std::numeric_limits<size_t>::max)()))
            throw TException(AD_ERROR_INVALID_FILE_FORMAT);
        return static_cast<size_t>(size);
    }

    void TInputFileStream::LoadSize(size_t & size) const
    {
        size = LoadSize();
    }

    size_t TInputFileStream::LoadSizeChecked(size_t sizeMax) const
    {
        return static_cast<size_t>(LoadChecked<TUInt64>(0, static_cast<TUInt64>(sizeMax)));
    }

    void TInputFileStream::LoadSizeChecked(size_t & size, size_t sizeMax) const
    {
        size = LoadSizeChecked(sizeMax);
    }

    void TInputFileStream::Load(void * buffer, size_t size) const
    {
        if (size == 0)
            return;
        if (buffer == NULL || m_hFile == INVALID_HANDLE_VALUE)
            throw TException(AD_ERROR_CANT_READ_FILE);

        unsigned char * destination = static_cast<unsigned char*>(buffer);
        size_t remaining = size;
        while (remaining > 0)
        {
            const DWORD request = static_cast<DWORD>(
                (std::min)(remaining, static_cast<size_t>(MAXDWORD)));
            DWORD bytesRead = 0;
            if (!ReadFile(m_hFile, destination, request, &bytesRead, NULL) || bytesRead == 0)
                throw TException(AD_ERROR_CANT_READ_FILE);
            destination += bytesRead;
            remaining -= bytesRead;
        }
    }

    void TInputFileStream::Load(TString & string) const
    {
        const size_t size = LoadSizeChecked(FILE_STREAM_STRING_SIZE_MAX);
        if (size > string.max_size() || size > (std::numeric_limits<size_t>::max)() / sizeof(TChar))
            throw TException(AD_ERROR_INVALID_FILE_FORMAT);

        string.resize(size, 0);
        if (size != 0)
            Load(&string[0], size * sizeof(TChar));
    }

    void TInputFileStream::Load(TPath & path) const
    {
        TString string;
        Load(string);
        if (!TPath::Valid(string.size()))
            throw TException(AD_ERROR_INVALID_FILE_FORMAT);
        path = string;
    }

    void TInputFileStream::Load(TImageInfo & imageInfo) const
    {
        imageInfo = TImageInfo();
        Load(imageInfo.path);
        Load(imageInfo.size);
        Load(imageInfo.time);
        Load(imageInfo.hash);
        if (imageInfo.hash != imageInfo.path.GetCrc32())
            throw TException(AD_ERROR_INVALID_FILE_FORMAT);
        Load(imageInfo.type);
        Load(imageInfo.width);
        Load(imageInfo.height);
        if (m_version > 1)
            Load(imageInfo.blockiness);
        if (m_version > 2)
            Load(imageInfo.blurring);
        if (m_version > 3)
            Load(imageInfo.imageExif);
    }

    void TInputFileStream::Load(TPixelData & pixelData) const
    {
        size_t side = LoadSize();
        if (side != pixelData.side)
            throw TException(AD_ERROR_INVALID_FILE_FORMAT);
        Load(pixelData.main, pixelData.size);
        if (m_version > 3)
        {
            Load(pixelData.average);
            Load(pixelData.varianceSquare);
        }
        if (m_version > 5)
            Load(pixelData.pixelHash);
        if (m_version > 6)
            Load(pixelData.color, COLOR_DATA_SIZE);
        if (m_version > 7)
            Load(pixelData.alpha, COLOR_ALPHA_DATA_SIZE);
        if (m_version > 8)
            Load(pixelData.hasTransparency);
        else
            pixelData.hasTransparency = false;
    }

    void TInputFileStream::Load(TImageData & imageData) const
    {
        Load((TImageInfo&)imageData);
        Load(imageData.defect);
        Load(imageData.crc32c);
        Load(imageData.data->filled);
        imageData.data->pixelHash = 0;
        imageData.data->hasTransparency = false;
        if (imageData.data->filled)
            Load(*imageData.data);

        if (m_version < 5)
        {
            imageData.data->filled = false;
            imageData.blockiness = -1;
            imageData.blurring = -1;
        }

        if (m_version < 10)
        {
            // Version 10 refreshes the blockiness/blur metrics and the
            // format-specific JPEG/PNG/WebP integrity checks. Re-decode older
            // records and rerun defect checks instead of reusing stale values.
            imageData.data->filled = false;
            imageData.defect = AD_DEFECT_UNDEFINE;
        }
    }

    void TInputFileStream::Load(TResult & result) const
    {
        Load(result.type);
        result.first = (TImageInfoPtr)LoadSize();
        result.second = (TImageInfoPtr)LoadSize();
        Load(result.defect);
        Load(result.difference);
        Load(result.transform);
        LoadSizeChecked(result.group, SIZE_CHECK_LIMIT);
        Load(result.groupSize);
        Load(result.hint);
    }

    void TInputFileStream::Load(TImageExif & imageExif) const
    {
        Load(imageExif.isEmpty);
        Load(imageExif.imageDescription);
        Load(imageExif.equipMake);
        Load(imageExif.equipModel);
        Load(imageExif.softwareUsed);
        Load(imageExif.dateTime);
        Load(imageExif.artist);
        Load(imageExif.userComment);
    }

    TOutputFileStream::TOutputFileStream(const TChar * fileName, const char * format)
        : TFileStream(fileName, format)
    {
        m_hFile = CreateFile(m_fileName.c_str(), GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL);
        if (m_hFile == INVALID_HANDLE_VALUE)
            throw TException(AD_ERROR_CANT_CREATE_FILE);

        try
        {
            Save(m_format.c_str(), m_format.size());
            Save(m_version);
        }
        catch (...)
        {
            ::CloseHandle(m_hFile);
            m_hFile = INVALID_HANDLE_VALUE;
            throw;
        }
    }

    void TOutputFileStream::SaveSize(size_t size) const
    {
        Save<TUInt64>(static_cast<TUInt64>(size));
    }

    void TOutputFileStream::Save(const TImageExif & imageExif) const
    {
        Save(imageExif.isEmpty);
        Save(imageExif.imageDescription);
        Save(imageExif.equipMake);
        Save(imageExif.equipModel);
        Save(imageExif.softwareUsed);
        Save(imageExif.dateTime);
        Save(imageExif.artist);
        Save(imageExif.userComment);
    }

    void TOutputFileStream::Save(const void * buffer, size_t size) const
    {
        if (size == 0)
            return;
        if (buffer == NULL || m_hFile == INVALID_HANDLE_VALUE)
            throw TException(AD_ERROR_CANT_WRITE_FILE);

        const unsigned char * source = static_cast<const unsigned char*>(buffer);
        size_t remaining = size;
        while (remaining > 0)
        {
            const DWORD request = static_cast<DWORD>(
                (std::min)(remaining, static_cast<size_t>(MAXDWORD)));
            DWORD bytesWritten = 0;
            if (!WriteFile(m_hFile, source, request, &bytesWritten, NULL) || bytesWritten == 0)
                throw TException(AD_ERROR_CANT_WRITE_FILE);
            source += bytesWritten;
            remaining -= bytesWritten;
        }
    }

    void TOutputFileStream::Save(const TString & string) const
    {
        if (string.size() > FILE_STREAM_STRING_SIZE_MAX ||
            string.size() > (std::numeric_limits<size_t>::max)() / sizeof(TChar))
            throw TException(AD_ERROR_INVALID_FILE_FORMAT);
        SaveSize(string.size());
        if (!string.empty())
            Save(string.c_str(), sizeof(TChar) * string.size());
    }

    void TOutputFileStream::Save(const TPath & path) const
    {
        Save(path.Original());
    }

    void TOutputFileStream::Save(const TImageInfo & imageInfo) const
    {
        Save(imageInfo.path);
        Save(imageInfo.size);
        Save(imageInfo.time);
        Save(imageInfo.hash);
        Save(imageInfo.type);
        Save(imageInfo.width);
        Save(imageInfo.height);
        Save(imageInfo.blockiness);
        Save(imageInfo.blurring);
        Save(imageInfo.imageExif);
    }

    void TOutputFileStream::Save(const TPixelData & pixelData) const
    {
        SaveSize(pixelData.side);
        Save(pixelData.main, pixelData.size);
        Save(pixelData.average);
        Save(pixelData.varianceSquare);
        Save(pixelData.pixelHash);
        Save(pixelData.color, COLOR_DATA_SIZE);
        Save(pixelData.alpha, COLOR_ALPHA_DATA_SIZE);
        Save(pixelData.hasTransparency);
    }

    void TOutputFileStream::Save(const TImageData & imageData) const
    {
        Save((const TImageInfo&)imageData);
        Save(imageData.defect);
        Save(imageData.crc32c);
        Save(imageData.data->filled);
        if (imageData.data->filled)
            Save(*imageData.data);
    }

    void TOutputFileStream::Save(const TResult & result) const
    {
        Save(result.type);
        SaveSize(result.first->index);
        SaveSize(result.second->index);
        Save(result.defect);
        Save(result.difference);
        Save(result.transform);
        SaveSize(result.group);
        Save(result.groupSize);
        Save(result.hint);
    }
}
