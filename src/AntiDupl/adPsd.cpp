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
#include "adPerformance.h"
#include "adIO.h"
#include "adPsd.h"

#include <limits>
#include <new>

namespace ad
{
    namespace
    {
        class TGlobalUnlockGuard
        {
        public:
            explicit TGlobalUnlockGuard(HGLOBAL handle) : m_handle(handle) {}
            ~TGlobalUnlockGuard()
            {
                if (m_handle)
                    ::GlobalUnlock(m_handle);
            }

        private:
            HGLOBAL m_handle;
            TGlobalUnlockGuard(const TGlobalUnlockGuard&) = delete;
            TGlobalUnlockGuard& operator=(const TGlobalUnlockGuard&) = delete;
        };
    }

    namespace Psd
    {
        const int CHANNEL_COUNT_MAX = 56;
        const int CHANNEL_MAX = 255;
        const size_t MAX_PSD_OUTPUT_BYTES = 512u * 1024u * 1024u;
        const size_t MAX_PSD_OFFSET_ENTRIES = 8u * 1024u * 1024u;

        enum TMode
        {
            BitmapMode = 0,
            GrayscaleMode = 1,
            IndexedMode = 2,
            RGBMode = 3,
            CMYKMode = 4,
            MultichannelMode = 7,
            DuotoneMode = 8,
            LabMode = 9
        };

        enum TCompression
        {
            UndefinedCompression,
            NoCompression,
            RLECompression
        };

        enum TColorspace
        {
            UndefinedColorspace,
            RGBColorspace,
            GRAYColorspace,
            LabColorspace,
            CMYKColorspace
        };

        template <class T> __forceinline T ReadValue(const unsigned char*& pixels)
        {
            T value;
            memcpy(&value, pixels, sizeof(T));
            pixels += sizeof(T);
            return InvertByteOrder(value);
        }

        __forceinline unsigned short ReadShort(const unsigned char*& pixels)
        {
            return ReadValue<unsigned short>(pixels);
        }

        __forceinline unsigned long ReadLong(const unsigned char*& pixels)
        {
            return ReadValue<unsigned long>(pixels);
        }

        __forceinline unsigned char ScaleShortToChar(unsigned short value)
        {
            return static_cast<unsigned char>((value + 128) / 257);
        }

        __forceinline size_t OutputBytesPerSample(size_t depth)
        {
            switch (depth)
            {
            case 1: return 8;
            case 2: return 4;
            case 4: return 2;
            default: return 1;
            }
        }

        __forceinline bool UpdatePixelsAndCount(
            size_t depth,
            unsigned char compactPixel,
            unsigned char*& pixels,
            size_t& count,
            size_t capacity)
        {
            const size_t outputBytes = OutputBytesPerSample(depth);
            if (count > capacity || outputBytes > capacity - count)
                return false;

            switch (depth)
            {
            case 1:
                *pixels++ = (compactPixel >> 7) & 0x01 ? 0U : 255U;
                *pixels++ = (compactPixel >> 6) & 0x01 ? 0U : 255U;
                *pixels++ = (compactPixel >> 5) & 0x01 ? 0U : 255U;
                *pixels++ = (compactPixel >> 4) & 0x01 ? 0U : 255U;
                *pixels++ = (compactPixel >> 3) & 0x01 ? 0U : 255U;
                *pixels++ = (compactPixel >> 2) & 0x01 ? 0U : 255U;
                *pixels++ = (compactPixel >> 1) & 0x01 ? 0U : 255U;
                *pixels++ = (compactPixel >> 0) & 0x01 ? 0U : 255U;
                break;
            case 2:
                *pixels++ = (compactPixel >> 6) & 0x03;
                *pixels++ = (compactPixel >> 4) & 0x03;
                *pixels++ = (compactPixel >> 2) & 0x03;
                *pixels++ = compactPixel & 0x03;
                break;
            case 4:
                *pixels++ = (compactPixel >> 4) & 0x0f;
                *pixels++ = compactPixel & 0x0f;
                break;
            default:
                *pixels++ = compactPixel;
                break;
            }
            count += outputBytes;
            return true;
        }

        size_t DecodePixels(
            const unsigned char* compactPixels,
            size_t compactPixelsCount,
            size_t depth,
            unsigned char* pixels,
            size_t pixelsCount)
        {
            if (!compactPixels || !pixels)
                return 0;

            size_t sourcePosition = 0;
            size_t outputCount = 0;
            while (sourcePosition < compactPixelsCount && outputCount < pixelsCount)
            {
                const unsigned char packet = compactPixels[sourcePosition++];
                if (packet == 128)
                    continue;

                if (packet > 128)
                {
                    const size_t runLength = 257u - packet;
                    if (sourcePosition >= compactPixelsCount)
                        return outputCount;

                    const unsigned char value = compactPixels[sourcePosition++];
                    for (size_t i = 0; i < runLength; ++i)
                    {
                        if (!UpdatePixelsAndCount(depth, value, pixels, outputCount, pixelsCount))
                            return outputCount;
                    }
                }
                else
                {
                    const size_t runLength = static_cast<size_t>(packet) + 1;
                    if (runLength > compactPixelsCount - sourcePosition)
                        return outputCount;

                    for (size_t i = 0; i < runLength; ++i)
                    {
                        const unsigned char value = compactPixels[sourcePosition++];
                        if (!UpdatePixelsAndCount(depth, value, pixels, outputCount, pixelsCount))
                            return outputCount;
                    }
                }
            }
            return outputCount;
        }

        struct TInfo
        {
            unsigned short channels;
            unsigned short version;
            size_t height;
            size_t width;
            unsigned short depth;
            TMode mode;
            TColorspace colorspace;
            TCompression compression;
        };

        struct TPixel
        {
            unsigned char blue;
            unsigned char green;
            unsigned char red;
            unsigned char alpha;

            void Negate()
            {
                blue = 255 - blue;
                green = 255 - green;
                red = 255 - red;
            }
        };

        struct TImage
        {
            TInfo info;
            std::vector<TPixel> data;

            bool Load(IStream* pStream);

        private:
            size_t ReadOffset(IStream* pStream);
            size_t ReadSize(IStream* pStream);
            bool LoadInfo(IStream* pStream);
            bool LoadData(size_t type, const size_t* offsets, IStream* pStream);
        };

        __forceinline size_t TImage::ReadOffset(IStream* pStream)
        {
            if (info.version == 1)
                return ReadBigEndianShort(pStream);
            return ReadBigEndianLong(pStream);
        }

        __forceinline size_t TImage::ReadSize(IStream* pStream)
        {
            if (info.version == 1)
                return ReadBigEndianLong(pStream);

            const TUInt64 value = ReadBigEndianLongLong(pStream);
            if (value > static_cast<TUInt64>(std::numeric_limits<size_t>::max()))
                return std::numeric_limits<size_t>::max();
            return static_cast<size_t>(value);
        }

        bool TImage::LoadInfo(IStream* pStream)
        {
            if (!pStream)
                return false;

            unsigned char signature[4] = {};
            ReadBuffer(pStream, signature, 4);
            info.version = ReadBigEndianShort(pStream);
            if (memcmp(signature, "8BPS", 4) != 0 ||
                (info.version != 1 && info.version != 2))
                return false;

            ReadStubBuffer(pStream, 6);
            info.channels = ReadBigEndianShort(pStream);
            if (info.channels == 0 || info.channels > CHANNEL_COUNT_MAX)
                return false;

            info.height = ReadBigEndianLong(pStream);
            info.width = ReadBigEndianLong(pStream);
            if ((info.version == 1) && (info.height > 30000 || info.width > 30000))
                return false;

            if (info.width == 0 || info.height == 0 ||
                info.width > MAX_PSD_OUTPUT_BYTES / 4 ||
                info.height > MAX_PSD_OUTPUT_BYTES / (info.width * 4))
                return false;

            info.depth = ReadBigEndianShort(pStream);
            if (info.depth != 1 && info.depth != 8 && info.depth != 16)
                return false;

            info.mode = static_cast<TMode>(ReadBigEndianShort(pStream));
            switch (info.mode)
            {
            case LabMode:
                info.colorspace = LabColorspace;
                if (info.channels < 3) return false;
                break;
            case CMYKMode:
                info.colorspace = CMYKColorspace;
                if (info.channels < 4) return false;
                break;
            case RGBMode:
                info.colorspace = RGBColorspace;
                if (info.channels < 3) return false;
                break;
            case BitmapMode:
            case GrayscaleMode:
            case DuotoneMode:
                info.colorspace = GRAYColorspace;
                break;
            default:
                info.colorspace = UndefinedColorspace;
                return false;
            }

            info.compression = NoCompression;
            return true;
        }

        bool TImage::LoadData(size_t type, const size_t* offsets, IStream* pStream)
        {
            AD_FUNCTION_PERFORMANCE_TEST
            if (!pStream || type >= info.channels)
                return false;

            const size_t packetSize = info.depth > 8 ? 2 : 1;
            const size_t rowLength = info.depth == 1 ? (info.width + 7) / 8 : info.width * packetSize;
            if (rowLength == 0 || rowLength > MAX_PSD_OUTPUT_BYTES || rowLength > ULONG_MAX)
                return false;

            std::vector<unsigned char> pixels(rowLength, 0);
            std::vector<unsigned char> compactPixels;

            if (info.compression == RLECompression)
            {
                size_t maxEncodedLength = rowLength;
                if (rowLength > std::numeric_limits<size_t>::max() - (rowLength + 127) / 128)
                    return false;
                maxEncodedLength += (rowLength + 127) / 128;

                size_t maxRowLength = 0;
                for (size_t y = 0; y < info.height; ++y)
                {
                    if (offsets[y] > maxEncodedLength)
                        return false;
                    maxRowLength = std::max(maxRowLength, offsets[y]);
                }
                compactPixels.resize(maxRowLength);
            }

            for (size_t y = 0; y < info.height; ++y)
            {
                ULONG bytesRead = 0;
                size_t decodedCount = 0;
                if (info.compression != RLECompression)
                {
                    pStream->Read(pixels.data(), static_cast<ULONG>(rowLength), &bytesRead);
                    if (bytesRead != rowLength)
                        return false;
                }
                else
                {
                    const size_t encodedLength = offsets[y];
                    if (encodedLength == 0 || encodedLength > compactPixels.size() ||
                        encodedLength > ULONG_MAX)
                        return false;

                    pStream->Read(compactPixels.data(), static_cast<ULONG>(encodedLength), &bytesRead);
                    if (bytesRead != encodedLength)
                        return false;

                    // Depth 1 rows are packed bitmaps. Keep each PackBits byte intact
                    // here and unpack its bits while mapping the output pixels.
                    const size_t decodeDepth = info.depth == 1 ? 123456u : info.depth;
                    decodedCount = DecodePixels(
                        compactPixels.data(), encodedLength, decodeDepth,
                        pixels.data(), rowLength);
                    if (decodedCount != rowLength)
                        return false;
                }

                TPixel* q = &data[y * info.width];
                const unsigned char* p = pixels.data();
                for (size_t x = 0; x < info.width; ++x)
                {
                    unsigned char pixel = 0;
                    if (info.depth == 1)
                    {
                        const unsigned char packed = pixels[x / 8];
                        pixel = ((packed >> (7 - (x % 8))) & 0x01) ? 0U : 255U;
                    }
                    else if (packetSize == 1)
                    {
                        pixel = *p++;
                    }
                    else
                    {
                        pixel = ScaleShortToChar(ReadShort(p));
                    }

                    switch (type)
                    {
                    case 0:
                        q->red = pixel;
                        if (info.channels == 1)
                        {
                            q->green = q->red;
                            q->blue = q->red;
                            q->alpha = CHANNEL_MAX;
                        }
                        break;
                    case 1:
                        q->green = pixel;
                        break;
                    case 2:
                        q->blue = pixel;
                        if (info.channels == 3)
                            q->alpha = CHANNEL_MAX;
                        break;
                    case 3:
                    case 4:
                        q->alpha = pixel;
                        break;
                    default:
                        break;
                    }
                    ++q;
                }
            }
            return true;
        }

        bool TImage::Load(IStream* pStream)
        {
            AD_FUNCTION_PERFORMANCE_TEST
            if (!LoadInfo(pStream))
                return false;

            size_t length = ReadBigEndianLong(pStream);
            if (length > MAX_PSD_OUTPUT_BYTES)
                return false;
            if (length)
                ReadStubBuffer(pStream, length);

            length = ReadBigEndianLong(pStream);
            if (length > MAX_PSD_OUTPUT_BYTES)
                return false;
            if (length)
                ReadStubBuffer(pStream, length);

            length = ReadSize(pStream);
            if (length > MAX_PSD_OUTPUT_BYTES)
                return false;
            if (length == 8)
            {
                length = ReadBigEndianLong(pStream);
                length = ReadBigEndianLong(pStream);
                if (length > MAX_PSD_OUTPUT_BYTES)
                    return false;
            }
            if (length)
                ReadStubBuffer(pStream, length);

            std::vector<size_t> offsets(1, 0);
            const unsigned short compression = ReadBigEndianShort(pStream);
            if (compression == 1)
            {
                info.compression = RLECompression;
                if (info.height > MAX_PSD_OFFSET_ENTRIES / info.channels)
                    return false;
                const size_t offsetCount = info.height * info.channels;
                offsets.resize(offsetCount);
                for (size_t i = 0; i < offsetCount; ++i)
                    offsets[i] = ReadOffset(pStream);
            }
            else if (compression != 0)
            {
                return false;
            }

            const size_t pixelCount = info.width * info.height;
            if (pixelCount > MAX_PSD_OUTPUT_BYTES / sizeof(TPixel))
                return false;
            data.resize(pixelCount);
            AD_PERFORMANCE_TEST_SET_SIZE(pixelCount)

            for (size_t i = 0; i < static_cast<size_t>(info.channels); ++i)
            {
                const size_t* channelOffsets = info.compression == RLECompression
                    ? offsets.data() + i * info.height : offsets.data();
                if (!LoadData(i, channelOffsets, pStream))
                    return false;
            }

            if (info.colorspace == CMYKColorspace)
            {
                for (size_t i = 0; i < data.size(); ++i)
                    data[i].Negate();
            }
            return true;
        }
    }

    TPsd* TPsd::Load(HGLOBAL hGlobal)
    {
        AD_FUNCTION_PERFORMANCE_TEST
        if (!hGlobal)
            return NULL;

        IStream* pStream = NULL;
        if (::CreateStreamOnHGlobal(hGlobal, FALSE, &pStream) != S_OK || !pStream)
            return NULL;

        Psd::TImage image;
        bool result = false;
        try
        {
            result = image.Load(pStream);
        }
        catch (...)
        {
            result = false;
        }
        pStream->Release();

        if (!result || image.data.empty())
            return NULL;

        const size_t width = image.info.width;
        const size_t height = image.info.height;
        const size_t stride = width * TView::PixelSize(TView::Bgra32);
        TView* pView = new (std::nothrow) TView(
            width, height, stride, TView::Bgra32, NULL);
        if (!pView || !pView->data || pView->stride <= 0 ||
            static_cast<size_t>(pView->stride) < stride)
        {
            delete pView;
            return NULL;
        }

        for (size_t row = 0; row < height; ++row)
            memcpy(pView->data + row * pView->stride,
                image.data.data() + row * width, 4 * width);

        TPsd* pPsd = new (std::nothrow) TPsd();
        if (!pPsd)
        {
            delete pView;
            return NULL;
        }

        pPsd->m_pView = pView;
        pPsd->m_format = TImage::Psd;
        AD_PERFORMANCE_TEST_SET_SIZE(height * width)
        return pPsd;
    }

    bool TPsd::Supported(HGLOBAL hGlobal)
    {
        if (!hGlobal)
            return false;

        unsigned char* data = static_cast<unsigned char*>(::GlobalLock(hGlobal));
        if (!data)
            return false;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        const size_t size = static_cast<size_t>(::GlobalSize(hGlobal));
        return size >= 4 && memcmp(data, "8BPS", 4) == 0;
    }
}
