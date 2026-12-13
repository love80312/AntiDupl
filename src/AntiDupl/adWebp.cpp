/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2019 Yermalayeu Ihar,
*               2013-2019 Borisov Dmitry.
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
#include "adWebp.h"
#include "adPerformance.h"

#include "webp/decode.h"

#include <limits>
#include <new>

namespace ad
{
    namespace
    {
        const size_t MAX_DECODE_IMAGE_PIXELS = 64u * 1024u * 1024u;
        const size_t MAX_DECODE_IMAGE_DIMENSION = 32768u;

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

        bool IsSupportedWebpOutputSize(const WebPBitstreamFeatures& features)
        {
            if (features.width <= 0 || features.height <= 0)
                return false;

            const size_t width = static_cast<size_t>(features.width);
            const size_t height = static_cast<size_t>(features.height);
            const size_t maxBytes = static_cast<size_t>(std::numeric_limits<int>::max());

            // Match the GDI+ and collection limits before allocating the BGRA
            // output. Checking the byte-size limit alone allowed a valid header
            // to trigger multi-gigabyte allocations before the caller rejected it.
            if (width > MAX_DECODE_IMAGE_DIMENSION || height > MAX_DECODE_IMAGE_DIMENSION ||
                width > MAX_DECODE_IMAGE_PIXELS / height)
                return false;

            return width <= maxBytes / 4 && height <= maxBytes / (width * 4);
        }
    }

    bool TWebp::Supported(HGLOBAL hGlobal)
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

        WebPBitstreamFeatures features = {};
        const VP8StatusCode code = WebPGetFeatures(data, dataSize, &features);
        return code == VP8_STATUS_OK && IsSupportedWebpOutputSize(features);
    }

    TWebp* TWebp::Load(HGLOBAL hGlobal)
    {
        if (!hGlobal)
            return NULL;

        uint8_t* data = static_cast<uint8_t*>(::GlobalLock(hGlobal));
        if (!data)
            return NULL;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        const size_t dataSize = static_cast<size_t>(::GlobalSize(hGlobal));
        if (dataSize == 0)
            return NULL;

        WebPBitstreamFeatures features = {};
        if (WebPGetFeatures(data, dataSize, &features) != VP8_STATUS_OK ||
            !IsSupportedWebpOutputSize(features))
            return NULL;

        const size_t width = static_cast<size_t>(features.width);
        const size_t height = static_cast<size_t>(features.height);
        TView* pView = new (std::nothrow) TView(width, height, TView::Bgra32);
        if (!pView || !pView->data)
        {
            delete pView;
            return NULL;
        }

        pView->Recreate(width, height, TView::Bgra32);
        if (!pView->data || pView->stride <= 0 ||
            pView->stride > std::numeric_limits<int>::max() ||
            pView->DataSize() > static_cast<size_t>(std::numeric_limits<int>::max()))
        {
            delete pView;
            return NULL;
        }

        if (!WebPDecodeBGRAInto(
            data, dataSize, pView->data, pView->DataSize(), static_cast<int>(pView->stride)))
        {
            delete pView;
            return NULL;
        }

        TWebp* pWebp = new (std::nothrow) TWebp();
        if (!pWebp)
        {
            delete pView;
            return NULL;
        }

        pWebp->m_pView = pView;
        pWebp->m_format = TImage::Webp;
        return pWebp;
    }
}
