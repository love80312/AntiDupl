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
#include "adTurboJpeg.h"
#include "adGdiplus.h"

#ifdef AD_TURBO_JPEG_ENABLE
#include "turbojpeg.h"

#include <limits>
#include <new>

FILE _iob[] = { *stdin, *stdout, *stderr };
extern "C" FILE * __cdecl __iob_func(void)
{
    return _iob;
}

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
    }

    struct TurboJpeg
    {
        TurboJpeg()
            : _handle(::tjInitDecompress())
        {
        }

        ~TurboJpeg()
        {
            if (_handle)
                ::tjDestroy(_handle);
        }

        TView* Decompress(const unsigned char* data, size_t size)
        {
            if (!_handle || !data || size == 0 ||
                size > static_cast<size_t>(std::numeric_limits<unsigned long>::max()))
                return NULL;

            int subsamp = 0;
            int colorspace = 0;
            int width = 0;
            int height = 0;
            const int flags = 0;

            if (::tjDecompressHeader3(
                _handle, data, static_cast<unsigned long>(size),
                &width, &height, &subsamp, &colorspace) != 0)
                return NULL;

            const size_t maxBytes = static_cast<size_t>(std::numeric_limits<int>::max());
            if (width <= 0 || height <= 0)
                return NULL;

            const size_t imageWidth = static_cast<size_t>(width);
            const size_t imageHeight = static_cast<size_t>(height);
            // Apply the same decoded-pixel and dimension limits as GDI+,
            // WebP and the collector before the output bitmap is allocated.
            if (imageWidth > MAX_DECODE_IMAGE_DIMENSION ||
                imageHeight > MAX_DECODE_IMAGE_DIMENSION ||
                imageWidth > MAX_DECODE_IMAGE_PIXELS / imageHeight ||
                imageWidth > maxBytes / 4 || imageHeight > maxBytes / (imageWidth * 4))
                return NULL;

            TView* pView = new (std::nothrow) TView(
                imageWidth, imageHeight, TView::Bgra32, NULL, 4);
            if (!pView || !pView->data)
            {
                delete pView;
                return NULL;
            }

            if (pView->stride <= 0 ||
                pView->stride > std::numeric_limits<int>::max() ||
                pView->DataSize() > maxBytes)
            {
                delete pView;
                return NULL;
            }

            const int decodeResult = ::tjDecompress2(
                _handle, data, static_cast<unsigned long>(size), pView->data,
                width, 0, height, ::TJPF_BGRA, flags);
            if (decodeResult != 0 && ::tjGetErrorCode(_handle) != ::TJERR_WARNING)
            {
                delete pView;
                return NULL;
            }

            return pView;
        }

    private:
        ::tjhandle _handle;
    };

    thread_local TurboJpeg turboJpeg;

    TTurboJpeg* TTurboJpeg::Load(HGLOBAL hGlobal)
    {
        if (!hGlobal)
            return NULL;

        const unsigned char* data = static_cast<const unsigned char*>(::GlobalLock(hGlobal));
        if (!data)
            return NULL;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        const size_t size = static_cast<size_t>(::GlobalSize(hGlobal));
        TView* pView = turboJpeg.Decompress(data, size);
        if (!pView)
            return NULL;

        TTurboJpeg* pTurboJpeg = new (std::nothrow) TTurboJpeg();
        if (!pTurboJpeg)
        {
            delete pView;
            return NULL;
        }

        pTurboJpeg->m_format = TImage::Jpeg;
        pTurboJpeg->m_pView = pView;
        TGdiplus::LoadExif(hGlobal, pTurboJpeg->m_exifInfo);
        return pTurboJpeg;
    }

    bool TTurboJpeg::Supported(HGLOBAL hGlobal)
    {
        if (!hGlobal)
            return false;

        const unsigned char* data = static_cast<const unsigned char*>(::GlobalLock(hGlobal));
        if (!data)
            return false;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        const size_t size = static_cast<size_t>(::GlobalSize(hGlobal));
        return size >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF;
    }
}
#endif//AD_TURBO_JPEG_ENABLE
