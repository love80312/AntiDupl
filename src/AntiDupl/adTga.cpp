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
#include "adTga.h"

#include <new>
#include <memory>
#include <limits>
#include <stdexcept>

namespace ad
{
	namespace Tga
	{
		const unsigned char TGAColormap = 1;
		const unsigned char TGARGB = 2;
		const unsigned char TGAMonochrome  = 3;
		const unsigned char TGARLEColormap = 9;
		const unsigned char TGARLERGB = 10;
		const unsigned char TGARLEMonochrome = 11;

        // Keep the temporary decoded pixels within the same 256 MiB source-view
        // bound enforced by the central collector. Validate before vector growth.
        static const size_t TGA_MAX_DECODED_PIXELS = 64u * 1024u * 1024u;
        static const size_t TGA_MAX_DECODED_BYTES = 256u * 1024u * 1024u;

		AD_INLINE unsigned char Scale5BitToChar(unsigned char value)
		{
			return value << 3 | value >> 2;
		}

		struct TInfo
		{
			unsigned char idLength;
			unsigned char colorMapType;
			unsigned char imageType;
			unsigned short colorMapIndex;
			unsigned short colorMapLength;
			unsigned char colorMapSize;
			unsigned short xOrigin;
			unsigned short yOrigin;
			unsigned short width;
			unsigned short height;
			unsigned char bitsPerPixel;
			unsigned char attributes;
		};

		struct TPixel
		{
			unsigned char blue;
			unsigned char green;
			unsigned char red;
			unsigned char alpha;
		};

		struct TImage
		{
			TInfo info;
			std::string comment;
			std::vector<TPixel> colors;
			std::vector<TPixel> data;

			bool Load(IStream* pStream);
			bool LoadInfo(IStream* pStream);
		private:
			bool LoadColorMap(IStream* pStream);
			bool LoadData(IStream* pStream);
		};

		bool TImage::Load(IStream* pStream)
		{
			if(!LoadInfo(pStream))
				return false;

			comment.resize(info.idLength, 0);
            if (!comment.empty())
                ReadBuffer(pStream, reinterpret_cast<unsigned char*>(&comment[0]), comment.size());

            if (info.colorMapType != 0)
                colors.resize(info.colorMapLength);

			if(info.colorMapType != 0 && !LoadColorMap(pStream))
				return false;

            const size_t width = static_cast<size_t>(info.width);
            const size_t height = static_cast<size_t>(info.height);
            if (height == 0 || width > TGA_MAX_DECODED_PIXELS / height)
                return false;
            const size_t pixelCount = width * height;
            if (pixelCount > TGA_MAX_DECODED_BYTES / sizeof(TPixel) ||
                pixelCount > data.max_size())
                return false;
            try
            {
                data.resize(pixelCount);
            }
            catch (const std::bad_alloc &)
            {
                data.clear();
                return false;
            }
            catch (const std::length_error &)
            {
                data.clear();
                return false;
            }
			if(!LoadData(pStream))
				return false;

			return true;
		}

		bool TImage::LoadInfo(IStream* pStream)
		{
			info.idLength = ReadByte(pStream);
			info.colorMapType = ReadByte(pStream);
			info.imageType = ReadByte(pStream);
			info.colorMapIndex = ReadLittleEndianShort(pStream);
			info.colorMapLength = ReadLittleEndianShort(pStream);
			info.colorMapSize = ReadByte(pStream);
			info.xOrigin = ReadLittleEndianShort(pStream);
			info.yOrigin = ReadLittleEndianShort(pStream);
			info.width = ReadLittleEndianShort(pStream);
			info.height = ReadLittleEndianShort(pStream);
			info.bitsPerPixel = ReadByte(pStream);
			info.attributes = ReadByte(pStream);
			if (info.colorMapType > 1)
				return false;
			if (info.colorMapType == 1)
			{
				if (info.imageType != TGAColormap && info.imageType != TGARLEColormap)
					return false;
				if (info.colorMapSize != 8 && info.colorMapSize != 15 && info.colorMapSize != 16 && info.colorMapSize != 24 && info.colorMapSize != 32)
					return false;
			}
			else
			{
				if (info.imageType != TGARGB && info.imageType != TGAMonochrome && info.imageType != TGARLERGB && info.imageType != TGARLEMonochrome)
					return false;
			}
			if (info.xOrigin != 0)
				return false;
			if (info.yOrigin != 0)
				return false;
			if (info.width < 1)
				return false;
			if (info.height < 1)
				return false;
            if ((info.attributes & 0xC0U) == 0xC0U) // Reserved interleave mode.
                return false;

            if (info.colorMapType != 0)
            {
                // Color-map pixel values are indices, not packed RGB values.
                if (info.bitsPerPixel != 8 && info.bitsPerPixel != 16)
                    return false;
                const size_t indexLimit = info.bitsPerPixel == 8 ? 256u : 65536u;
                if (static_cast<size_t>(info.colorMapIndex) > indexLimit ||
                    static_cast<size_t>(info.colorMapLength) > indexLimit - info.colorMapIndex)
                    return false;
            }
            else if (info.imageType == TGAMonochrome || info.imageType == TGARLEMonochrome)
            {
                if (info.bitsPerPixel != 8 && info.bitsPerPixel != 16)
                    return false;
            }
            else if (info.bitsPerPixel != 15 && info.bitsPerPixel != 16 &&
                info.bitsPerPixel != 24 && info.bitsPerPixel != 32)
            {
                return false;
            }
			return true;
		}

		bool TImage::LoadColorMap(IStream* pStream)
		{
			for (size_t i = 0; i < colors.size(); i++)
			{
				TPixel & p = colors[i];
				switch (info.colorMapSize)
				{
				case 8:
				default:
					{
						unsigned char gray = ReadByte(pStream);
						p.red = gray;
						p.green = gray;
						p.blue = gray;
						p.alpha = 0xFF;
						break;
					}
				case 15:
				case 16:
					{
						unsigned char j = ReadByte(pStream);
						unsigned char k = ReadByte(pStream);
						p.red = Scale5BitToChar((k & 0x7c) >> 2);
						p.green = Scale5BitToChar(((k & 0x03) << 3) | ((j & 0xe0) >> 5));
						p.blue = Scale5BitToChar(j & 0x1f);
						p.alpha = (info.colorMapSize == 16 && (info.attributes & 0x0FU)) ?
							((k & 0x80) ? 0xFF : 0x00) : 0xFF;
						break;
					}
				case 24:
					{
						p.blue = ReadByte(pStream);
						p.green = ReadByte(pStream);
						p.red = ReadByte(pStream);
						p.alpha = 0xFF;
						break;
					}
				case 32:
					{
						p.blue = ReadByte(pStream);
						p.green = ReadByte(pStream);
						p.red = ReadByte(pStream);
						const unsigned char alpha = ReadByte(pStream);
						p.alpha = (info.attributes & 0x0FU) ? alpha : 0xFF;
						break;
					}
				}
			}
			return true;
		}


        bool TImage::LoadData(IStream* pStream)
        {
            if (pStream == NULL || info.width == 0 || info.height == 0 || data.empty())
                return false;

            const size_t width = static_cast<size_t>(info.width);
            const size_t height = static_cast<size_t>(info.height);
            const size_t pixelCount = data.size();
            const unsigned int interleaveMode = (info.attributes >> 6) & 0x03U;
            if (interleaveMode == 3U)
                return false;

            const size_t interleaveStep = interleaveMode == 0U ? 1u :
                (interleaveMode == 1U ? 2u : 4u);
            std::vector<size_t> fileRowToImageRow;
            try
            {
                fileRowToImageRow.resize(height);
            }
            catch (const std::bad_alloc &)
            {
                return false;
            }
            catch (const std::length_error &)
            {
                return false;
            }

            size_t mappedRows = 0;
            for (size_t pass = 0; pass < interleaveStep; ++pass)
            {
                for (size_t row = pass; row < height; row += interleaveStep)
                    fileRowToImageRow[mappedRows++] = row;
            }
            if (mappedRows != height)
                return false;

            const bool topOrigin = (info.attributes & 0x20U) != 0;
            const bool rightOrigin = (info.attributes & 0x10U) != 0;
            const bool rle = info.imageType == TGARLEColormap ||
                info.imageType == TGARLERGB || info.imageType == TGARLEMonochrome;

            const auto readPixel = [this, pStream](TPixel &pixel) -> bool
            {
                if (info.colorMapType != 0)
                {
                    const size_t paletteIndex = info.bitsPerPixel == 8 ?
                        static_cast<size_t>(ReadByte(pStream)) :
                        static_cast<size_t>(ReadLittleEndianShort(pStream));
                    if (paletteIndex < info.colorMapIndex ||
                        paletteIndex - info.colorMapIndex >= colors.size())
                        return false;
                    pixel = colors[paletteIndex - info.colorMapIndex];
                    return true;
                }

                if (info.imageType == TGAMonochrome || info.imageType == TGARLEMonochrome)
                {
                    const unsigned char gray = ReadByte(pStream);
                    pixel.red = gray;
                    pixel.green = gray;
                    pixel.blue = gray;
                    if (info.bitsPerPixel == 16)
                    {
                        const unsigned char alpha = ReadByte(pStream);
                        pixel.alpha = (info.attributes & 0x0FU) ? alpha : 0xFF;
                    }
                    else
                    {
                        pixel.alpha = 0xFF;
                    }
                    return true;
                }

                switch (info.bitsPerPixel)
                {
                case 15:
                case 16:
                    {
                        const unsigned char low = ReadByte(pStream);
                        const unsigned char high = ReadByte(pStream);
                        pixel.red = Scale5BitToChar((high & 0x7CU) >> 2);
                        pixel.green = Scale5BitToChar(
                            ((high & 0x03U) << 3) | ((low & 0xE0U) >> 5));
                        pixel.blue = Scale5BitToChar(low & 0x1FU);
                        // In 5-5-5-1 TGA, a set high bit means opaque.
                        pixel.alpha = (info.bitsPerPixel == 16 && (info.attributes & 0x0FU)) ?
                            ((high & 0x80U) ? 0xFF : 0x00) : 0xFF;
                        return true;
                    }
                case 24:
                    pixel.blue = ReadByte(pStream);
                    pixel.green = ReadByte(pStream);
                    pixel.red = ReadByte(pStream);
                    pixel.alpha = 0xFF;
                    return true;
                case 32:
                    pixel.blue = ReadByte(pStream);
                    pixel.green = ReadByte(pStream);
                    pixel.red = ReadByte(pStream);
                    {
                        const unsigned char alpha = ReadByte(pStream);
                        pixel.alpha = (info.attributes & 0x0FU) ? alpha : 0xFF;
                    }
                    return true;
                default:
                    return false;
                }
            };

            const auto storePixel = [&](size_t decodedIndex, const TPixel &pixel)
            {
                const size_t fileY = decodedIndex / width;
                const size_t fileX = decodedIndex % width;
                size_t imageY = fileRowToImageRow[fileY];
                if (!topOrigin)
                    imageY = height - 1u - imageY;
                const size_t imageX = rightOrigin ? width - 1u - fileX : fileX;
                data[imageY * width + imageX] = pixel;
            };

            size_t decoded = 0;
            while (decoded < pixelCount)
            {
                size_t packetCount = 1;
                bool runPacket = false;
                TPixel runPixel = {};

                if (rle)
                {
                    const unsigned char packetHeader = ReadByte(pStream);
                    packetCount = static_cast<size_t>(packetHeader & 0x7FU) + 1u;
                    runPacket = (packetHeader & 0x80U) != 0;
                    // A malformed packet must not write beyond the allocated
                    // decoded image, even when it crosses a row boundary.
                    if (packetCount > pixelCount - decoded)
                        return false;
                    if (runPacket && !readPixel(runPixel))
                        return false;
                }

                for (size_t i = 0; i < packetCount; ++i)
                {
                    TPixel pixel = runPixel;
                    if (!runPacket && !readPixel(pixel))
                        return false;
                    storePixel(decoded++, pixel);
                }
            }

            return true;
        }

	}

        TTga* TTga::Load(HGLOBAL hGlobal)
    {
        AD_FUNCTION_PERFORMANCE_TEST

        if (hGlobal == NULL)
            return NULL;

        IStream *pStream = NULL;
        if (::CreateStreamOnHGlobal(hGlobal, FALSE, &pStream) != S_OK || pStream == NULL)
            return NULL;

        Tga::TImage image;
        bool loaded = false;
        try
        {
            loaded = image.Load(pStream);
        }
        catch (...)
        {
            loaded = false;
        }
        pStream->Release();

        if (!loaded || image.data.empty())
            return NULL;

        const size_t width = static_cast<size_t>(image.info.width);
        const size_t height = static_cast<size_t>(image.info.height);
        if (width == 0 || height == 0 ||
            width > (std::numeric_limits<size_t>::max)() / TView::PixelSize(TView::Bgra32))
            return NULL;

        const size_t stride = width * TView::PixelSize(TView::Bgra32);
        if (height > Tga::TGA_MAX_DECODED_BYTES / stride)
            return NULL;

        std::unique_ptr<TView> pView;
        try
        {
            pView.reset(new TView(width, height, stride, TView::Bgra32, NULL));
        }
        catch (...)
        {
            return NULL;
        }

        if (!pView || pView->data == NULL || pView->stride <= 0 ||
            static_cast<size_t>(pView->stride) < stride ||
            height > Tga::TGA_MAX_DECODED_BYTES / static_cast<size_t>(pView->stride))
            return NULL;

        for (size_t row = 0; row < height; ++row)
        {
            for (size_t col = 0; col < width; ++col)
            {
                const Tga::TPixel &src = image.data[row * width + col];
                unsigned char *dst = pView->data + row * pView->stride +
                    col * TView::PixelSize(TView::Bgra32);
                dst[0] = src.blue;
                dst[1] = src.green;
                dst[2] = src.red;
                dst[3] = src.alpha;
            }
        }

        TTga *pTga = new (std::nothrow) TTga();
        if (pTga == NULL)
            return NULL;
        pTga->m_pView = pView.release();
        pTga->m_format = TImage::Tga;
        AD_PERFORMANCE_TEST_SET_SIZE(height * width)
        return pTga;
    }

	bool TTga::Supported(HGLOBAL hGlobal)
	{
		if(hGlobal)
		{
			IStream* pStream = NULL;
			if(::CreateStreamOnHGlobal(hGlobal, FALSE, &pStream) == S_OK)
			{
				Tga::TImage image;
				bool result = false;
				try
				{
					result = image.LoadInfo(pStream);
				}
				catch (...)
				{
				}
				pStream->Release();
				return result;
			}
		}
		return false;
	}
}
