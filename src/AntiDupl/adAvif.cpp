/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2023 Yermalayeu Ihar,
*               2013-2023 Borisov Dmitry.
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

#include "adAvif.h"
#include "adPerformance.h"
#include "adLogger.h"

#include <avif/avif.h>
#include <limits>
#include <memory>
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

        struct TAvifRgbImageGuard
        {
            explicit TAvifRgbImageGuard(avifRGBImage& image) : m_image(image) {}
            ~TAvifRgbImageGuard() { avifRGBImageFreePixels(&m_image); }
            avifRGBImage& m_image;
        };
    }

    bool TAvif::Supported(HGLOBAL hGlobal)
    {
        if (!hGlobal)
            return false;

        uint8_t* data = static_cast<uint8_t*>(::GlobalLock(hGlobal));
        if (!data)
            return false;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        const size_t dataSize = static_cast<size_t>(::GlobalSize(hGlobal));
        if (dataSize == 0)
            return false;

        const avifROData avifData = { data, dataSize };
        return avifPeekCompatibleFileType(&avifData);
    }

    TAvif* TAvif::Load(HGLOBAL hGlobal)
    {
        AD_FUNCTION_PERFORMANCE_TEST

        if (!hGlobal)
            return NULL;

        uint8_t* data = static_cast<uint8_t*>(::GlobalLock(hGlobal));
        if (!data)
            return NULL;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        const size_t dataSize = static_cast<size_t>(::GlobalSize(hGlobal));
        if (dataSize == 0)
            return NULL;

        std::unique_ptr<avifDecoder, decltype(&avifDecoderDestroy)> decoder(
            avifDecoderCreate(), &avifDecoderDestroy);
        if (!decoder)
            return NULL;

        avifResult result = avifDecoderSetIOMemory(decoder.get(), data, dataSize);
        if (result != AVIF_RESULT_OK)
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG(avifResultToString(result));
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        result = avifDecoderParse(decoder.get());
        if (result != AVIF_RESULT_OK)
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG(avifResultToString(result));
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        result = avifDecoderNextImage(decoder.get());
        if (result != AVIF_RESULT_OK || !decoder->image)
        {
#ifdef AD_LOGGER_ENABLE
            if (result != AVIF_RESULT_OK)
                AD_LOG(avifResultToString(result));
            else
                AD_LOG("AVIF decoder returned an empty image.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        const size_t width = static_cast<size_t>(decoder->image->width);
        const size_t height = static_cast<size_t>(decoder->image->height);
        const size_t maxBytes = static_cast<size_t>(std::numeric_limits<int>::max());
        if (width == 0 || height == 0 || width > maxBytes / 4 ||
            height > maxBytes / (width * 4))
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG("AVIF image dimensions exceed the supported output size.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        avifRGBImage bgraImage;
        memset(&bgraImage, 0, sizeof(bgraImage));
        TAvifRgbImageGuard rgbImageGuard(bgraImage);

        avifRGBImageSetDefaults(&bgraImage, decoder->image);
        bgraImage.format = AVIF_RGB_FORMAT_BGRA;
        bgraImage.depth = 8;
        avifRGBImageAllocatePixels(&bgraImage);

        if (!bgraImage.pixels || bgraImage.width != width ||
            bgraImage.height != height || bgraImage.rowBytes < width * 4 ||
            bgraImage.rowBytes == 0 || height > maxBytes / bgraImage.rowBytes)
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG("AVIF output buffer allocation failed or returned an invalid stride.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        result = avifImageYUVToRGB(decoder->image, &bgraImage);
        if (result != AVIF_RESULT_OK)
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG(avifResultToString(result));
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        TView* pViewBgra = new (std::nothrow) TView(
            width, height, bgraImage.rowBytes, TView::Bgra32, NULL);
        if (!pViewBgra || !pViewBgra->data)
        {
            delete pViewBgra;
            return NULL;
        }

        const size_t copySize = height * bgraImage.rowBytes;
        memcpy(pViewBgra->data, bgraImage.pixels, copySize);
        AD_PERFORMANCE_TEST_SET_SIZE(width * height)

        TAvif* pAvif = new (std::nothrow) TAvif();
        if (!pAvif)
        {
            delete pViewBgra;
            return NULL;
        }

        pAvif->m_pView = pViewBgra;
        pAvif->m_format = TImage::Avif;
        return pAvif;
    }
}
