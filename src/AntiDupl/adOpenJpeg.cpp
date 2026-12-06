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
#define OPJ_STATIC
#include "openjpeg.h"

#include "adPerformance.h"
#include "adOpenJpeg.h"

#include <algorithm>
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

        struct Blob
        {
            unsigned char* data;
            OPJ_SIZE_T size;
            OPJ_SIZE_T pos;
        };

        static CODEC_FORMAT OpenJpegCodecFormat(const unsigned char* data, size_t size)
        {
            if (!data)
                return OPJ_CODEC_UNKNOWN;

            const unsigned char j2k[2] = { 0xff, 0x4f };
            const unsigned char jp2[4] = { 0x6a, 0x50, 0x20, 0x20 };
            if (size >= sizeof(j2k) && memcmp(data, j2k, sizeof(j2k)) == 0)
                return OPJ_CODEC_J2K;
            if (size >= 8 && memcmp(data + 4, jp2, sizeof(jp2)) == 0)
                return OPJ_CODEC_JP2;
            return OPJ_CODEC_UNKNOWN;
        }

        static OPJ_SIZE_T ReadFromBlob(void* buffer, OPJ_SIZE_T size, Blob* blob)
        {
            if (!blob || !blob->data || !buffer || blob->pos > blob->size)
                return static_cast<OPJ_SIZE_T>(-1);

            const OPJ_SIZE_T remaining = blob->size - blob->pos;
            const OPJ_SIZE_T readSize = std::min(size, remaining);
            if (readSize == 0)
                return static_cast<OPJ_SIZE_T>(-1);

            memcpy(buffer, blob->data + blob->pos, readSize);
            blob->pos += readSize;
            return readSize;
        }

        static OPJ_UINT64 GetBlobLength(Blob* blob)
        {
            return blob ? static_cast<OPJ_UINT64>(blob->size) : 0;
        }

        static OPJ_SIZE_T WriteToBlob(void* buffer, OPJ_SIZE_T size, Blob* blob)
        {
            (void)buffer;
            (void)size;
            (void)blob;
            assert(0);
            return static_cast<OPJ_SIZE_T>(-1);
        }

        static OPJ_OFF_T SkipFromBlob(OPJ_OFF_T skip, Blob* blob)
        {
            if (!blob || blob->pos > blob->size)
                return -1;

            if (skip >= 0)
            {
                const OPJ_SIZE_T amount = static_cast<OPJ_SIZE_T>(skip);
                if (amount > blob->size - blob->pos)
                    return -1;
                blob->pos += amount;
            }
            else
            {
                // Avoid negating the minimum signed value directly.
                const OPJ_SIZE_T amount = static_cast<OPJ_SIZE_T>(-(skip + 1)) + 1;
                if (amount > blob->pos)
                    return -1;
                blob->pos -= amount;
            }
            return skip;
        }

        static OPJ_BOOL SeekInBlob(OPJ_OFF_T offset, Blob* blob)
        {
            if (!blob || offset < 0)
                return OPJ_FALSE;

            const OPJ_SIZE_T position = static_cast<OPJ_SIZE_T>(offset);
            if (position > blob->size)
                return OPJ_FALSE;

            blob->pos = position;
            return OPJ_TRUE;
        }

        static opj_stream_t* OPJ_CALLCONV CreateBlobStream(
            unsigned char* data, OPJ_SIZE_T size)
        {
            if (!data || size == 0)
                return NULL;

            opj_stream_t* stream = opj_stream_default_create(OPJ_TRUE);
            if (!stream)
                return NULL;

            Blob* blob = static_cast<Blob*>(malloc(sizeof(Blob)));
            if (!blob)
            {
                opj_stream_destroy(stream);
                return NULL;
            }

            blob->data = data;
            blob->size = size;
            blob->pos = 0;
            opj_stream_set_user_data(stream, blob, (opj_stream_free_user_data_fn)free);
            opj_stream_set_user_data_length(stream, size);
            opj_stream_set_read_function(stream, (opj_stream_read_fn)ReadFromBlob);
            opj_stream_set_write_function(stream, (opj_stream_write_fn)WriteToBlob);
            opj_stream_set_skip_function(stream, (opj_stream_skip_fn)SkipFromBlob);
            opj_stream_set_seek_function(stream, (opj_stream_seek_fn)SeekInBlob);
            return stream;
        }

        static TView* CreateBgraView(size_t width, size_t height)
        {
            const size_t maxBytes = static_cast<size_t>(std::numeric_limits<int>::max());
            if (width == 0 || height == 0 || width > maxBytes / 4 ||
                height > maxBytes / (width * 4))
                return NULL;

            const size_t stride = width * TView::PixelSize(TView::Bgra32);
            TView* view = new (std::nothrow) TView(
                width, height, stride, TView::Bgra32, NULL);
            if (!view || !view->data || view->stride <= 0 ||
                static_cast<size_t>(view->stride) < stride ||
                height > maxBytes / static_cast<size_t>(view->stride))
            {
                delete view;
                return NULL;
            }
            return view;
        }
    }

    void InterleaveBgra(
        uint8_t* bgra, size_t size,
        const int* blue, int bluePrecision, bool blueSigned,
        const int* green, int greenPrecision, bool greenSigned,
        const int* red, int redPrecision, bool redSigned,
        uint8_t alpha)
    {
        assert(bluePrecision > 0 && greenPrecision > 0 && redPrecision > 0 &&
            bluePrecision < 32 && greenPrecision < 32 && redPrecision < 32);
        assert((bluePrecision >= 8 && greenPrecision >= 8 && redPrecision >= 8) ||
            (bluePrecision <= 8 && greenPrecision <= 8 && redPrecision <= 8));

        const int blueAdjust = blueSigned ? 1 << (bluePrecision - 1) : 0;
        const int greenAdjust = greenSigned ? 1 << (greenPrecision - 1) : 0;
        const int redAdjust = redSigned ? 1 << (redPrecision - 1) : 0;
        if (bluePrecision >= 8 && greenPrecision >= 8 && redPrecision >= 8)
        {
            const int blueShift = bluePrecision - 8;
            const int greenShift = greenPrecision - 8;
            const int redShift = redPrecision - 8;
            for (size_t i = 0; i < size; ++i, bgra += 4)
            {
                bgra[0] = (blue[i] + blueAdjust) >> blueShift;
                bgra[1] = (green[i] + greenAdjust) >> greenShift;
                bgra[2] = (red[i] + redAdjust) >> redShift;
                bgra[3] = alpha;
            }
        }
        else
        {
            const int blueShift = 8 - bluePrecision;
            const int greenShift = 8 - greenPrecision;
            const int redShift = 8 - redPrecision;
            for (size_t i = 0; i < size; ++i, bgra += 4)
            {
                bgra[0] = (blue[i] + blueAdjust) << blueShift;
                bgra[1] = (green[i] + greenAdjust) << greenShift;
                bgra[2] = (red[i] + redAdjust) << redShift;
                bgra[3] = alpha;
            }
        }
    }

    void InterleaveBgra(
        uint8_t* bgra, size_t size,
        const int* gray, int grayPrecision, bool graySigned,
        uint8_t alpha)
    {
        assert(grayPrecision > 0 && grayPrecision < 32);

        const int grayAdjust = graySigned ? 1 << (grayPrecision - 1) : 0;
        if (grayPrecision >= 8)
        {
            const int grayShift = grayPrecision - 8;
            for (size_t i = 0; i < size; ++i, bgra += 4)
            {
                const int value = (gray[i] + grayAdjust) >> grayShift;
                bgra[0] = value;
                bgra[1] = value;
                bgra[2] = value;
                bgra[3] = alpha;
            }
        }
        else
        {
            const int grayShift = 8 - grayPrecision;
            for (size_t i = 0; i < size; ++i, bgra += 4)
            {
                const int value = (gray[i] + grayAdjust) << grayShift;
                bgra[0] = value;
                bgra[1] = value;
                bgra[2] = value;
                bgra[3] = alpha;
            }
        }
    }

    void RowYuv444ToBgra(unsigned char* bgra, size_t width,
        const int* y, const int* u, const int* v, int shift, unsigned char alpha)
    {
        const int* end = y + width;
        for (; y < end; y += 1, u += 1, v += 1, bgra += 4)
        {
            const int y0 = y[0] << shift;
            const int u0 = u[0] << shift;
            const int v0 = v[0] << shift;
            bgra[0] = Simd::Base::YuvToBlue(y0, u0);
            bgra[1] = Simd::Base::YuvToGreen(y0, u0, v0);
            bgra[2] = Simd::Base::YuvToRed(y0, v0);
            bgra[3] = alpha;
        }
    }

    void Yuv444ToBgra(unsigned char* bgra, size_t width, size_t height, size_t stride,
        const int* y, const int* u, const int* v, int shift, unsigned char alpha)
    {
        for (size_t row = 0; row < height; ++row)
        {
            RowYuv444ToBgra(bgra, width, y, u, v, shift, alpha);
            bgra += stride;
            y += width;
            u += width;
            v += width;
        }
    }

    void Yuv422ToBgra(unsigned char* bgra, size_t width, size_t height, size_t stride,
        const int* y, const int* u, const int* v, int shift, unsigned char alpha)
    {
        assert(height % 2 == 0);
        const size_t uvHeight = height / 2;
        for (size_t row = 0; row < uvHeight; ++row)
        {
            RowYuv444ToBgra(bgra, width, y, u, v, shift, alpha);
            bgra += stride;
            y += width;
            RowYuv444ToBgra(bgra, width, y, u, v, shift, alpha);
            bgra += stride;
            y += width;
            u += width;
            v += width;
        }
    }

    void RowYuv420ToBgra(unsigned char* bgra, size_t width,
        const int* y, const int* u, const int* v, int shift, unsigned char alpha)
    {
        const int* end = y + width;
        for (; y < end; y += 2, u += 1, v += 1, bgra += 8)
        {
            const int y0 = y[0] << shift;
            const int u0 = u[0] << shift;
            const int v0 = v[0] << shift;
            bgra[0] = Simd::Base::YuvToBlue(y0, u0);
            bgra[1] = Simd::Base::YuvToGreen(y0, u0, v0);
            bgra[2] = Simd::Base::YuvToRed(y0, v0);
            bgra[3] = alpha;
            const int y1 = y[1] << shift;
            bgra[4] = Simd::Base::YuvToBlue(y1, u0);
            bgra[5] = Simd::Base::YuvToGreen(y1, u0, v0);
            bgra[6] = Simd::Base::YuvToRed(y1, v0);
            bgra[7] = alpha;
        }
    }

    void Yuv420ToBgra(unsigned char* bgra, size_t width, size_t height, size_t stride,
        const int* y, const int* u, const int* v, int shift, unsigned char alpha)
    {
        assert(width % 2 == 0 && height % 2 == 0);
        const size_t uvWidth = width / 2;
        const size_t uvHeight = height / 2;
        for (size_t row = 0; row < uvHeight; ++row)
        {
            RowYuv420ToBgra(bgra, width, y, u, v, shift, alpha);
            bgra += stride;
            y += width;
            RowYuv420ToBgra(bgra, width, y, u, v, shift, alpha);
            bgra += stride;
            y += width;
            u += uvWidth;
            v += uvWidth;
        }
    }

    void YuvToBgra(unsigned char* bgra, size_t width, size_t height, size_t stride,
        const int* y, const int* u, const int* v, int dx, int dy, int precision, unsigned char alpha)
    {
        assert(precision >= 8 && (dx == 1 || dx == 2) &&
            (dy == 1 || dy == 2) && (dy != 1 || dx != 2));

        if (dy == 2)
        {
            if (dx == 2)
                Yuv420ToBgra(bgra, width, height, stride, y, u, v, precision - 8, alpha);
            else
                Yuv422ToBgra(bgra, width, height, stride, y, u, v, precision - 8, alpha);
        }
        else
        {
            Yuv444ToBgra(bgra, width, height, stride, y, u, v, precision - 8, alpha);
        }
    }

    TOpenJpeg* TOpenJpeg::Load(HGLOBAL hGlobal)
    {
        if (!hGlobal)
            return NULL;

        unsigned char* data = static_cast<unsigned char*>(::GlobalLock(hGlobal));
        if (!data)
            return NULL;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        const size_t dataSize = static_cast<size_t>(::GlobalSize(hGlobal));
        TView* pView = Load(data, dataSize);
        if (!pView)
            return NULL;

        TOpenJpeg* pOpenJpeg = new (std::nothrow) TOpenJpeg();
        if (!pOpenJpeg)
        {
            delete pView;
            return NULL;
        }

        pOpenJpeg->m_pView = pView;
        pOpenJpeg->m_format = TImage::Jp2;
        return pOpenJpeg;
    }

    bool TOpenJpeg::Supported(HGLOBAL hGlobal)
    {
        if (!hGlobal)
            return false;

        unsigned char* data = static_cast<unsigned char*>(::GlobalLock(hGlobal));
        if (!data)
            return false;

        TGlobalUnlockGuard unlockGuard(hGlobal);
        return OpenJpegCodecFormat(data, static_cast<size_t>(::GlobalSize(hGlobal))) != OPJ_CODEC_UNKNOWN;
    }

    TView* TOpenJpeg::Load(unsigned char* data, size_t size)
    {
        AD_FUNCTION_PERFORMANCE_TEST

        const CODEC_FORMAT codecFormat = OpenJpegCodecFormat(data, size);
        if (codecFormat == OPJ_CODEC_UNKNOWN || size == 0)
            return NULL;

        std::unique_ptr<opj_codec_t, decltype(&opj_destroy_codec)> codec(
            opj_create_decompress(codecFormat), &opj_destroy_codec);
        if (!codec)
            return NULL;

        opj_dparameters_t parameters;
        opj_set_default_decoder_parameters(&parameters);
        if (!opj_setup_decoder(codec.get(), &parameters))
            return NULL;

        std::unique_ptr<opj_stream_t, decltype(&opj_stream_destroy)> stream(
            CreateBlobStream(data, static_cast<OPJ_SIZE_T>(size)), &opj_stream_destroy);
        if (!stream)
            return NULL;

        opj_image_t* rawImage = NULL;
        if (!opj_read_header(stream.get(), codec.get(), &rawImage) || !rawImage)
            return NULL;
        std::unique_ptr<opj_image_t, decltype(&opj_image_destroy)> image(
            rawImage, &opj_image_destroy);

        if (image->x1 <= image->x0 || image->y1 <= image->y0 ||
            image->numcomps == 0 || !image->comps)
            return NULL;

        const size_t width = static_cast<size_t>(image->x1 - image->x0);
        const size_t height = static_cast<size_t>(image->y1 - image->y0);
        const size_t maxBytes = static_cast<size_t>(std::numeric_limits<int>::max());
        if (width == 0 || height == 0 || width > static_cast<size_t>(SHRT_MAX) ||
            height > static_cast<size_t>(SHRT_MAX) || width > maxBytes / 4 ||
            height > maxBytes / (width * 4))
            return NULL;

        if (image->color_space == OPJ_CLRSPC_UNKNOWN)
            return NULL;

        // Reject impossible output dimensions before OpenJPEG allocates decoded planes.
        if (!opj_decode(codec.get(), stream.get(), image.get()))
            return NULL;

        TView* pView = NULL;
        opj_image_comp_t& c0 = image->comps[0];

        if (image->numcomps >= 3)
        {
            opj_image_comp_t& c1 = image->comps[1];
            opj_image_comp_t& c2 = image->comps[2];
            if (!c0.data || !c1.data || !c2.data ||
                c0.prec < 8 || c0.prec >= 32 ||
                c1.prec < 8 || c1.prec >= 32 ||
                c2.prec < 8 || c2.prec >= 32)
                return NULL;

            if (image->color_space == OPJ_CLRSPC_SRGB ||
                image->color_space == OPJ_CLRSPC_UNSPECIFIED)
            {
                if (c0.dx == 1 && c1.dx == 1 && c2.dx == 1 &&
                    c0.dy == 1 && c1.dy == 1 && c2.dy == 1 &&
                    c0.w >= width && c1.w >= width && c2.w >= width &&
                    c0.h >= height && c1.h >= height && c2.h >= height)
                {
                    pView = CreateBgraView(width, height);
                    if (pView)
                    {
                        InterleaveBgra(pView->data, width * height,
                            c2.data, c2.prec, c2.sgnd != 0,
                            c1.data, c1.prec, c1.sgnd != 0,
                            c0.data, c0.prec, c0.sgnd != 0, 0xFF);
                    }
                }
            }
            else if (image->color_space == OPJ_CLRSPC_SYCC)
            {
                if (c0.dx == 1 && c0.dy == 1 &&
                    (c1.dx == 1 || c1.dx == 2) &&
                    (c1.dy == 1 || c1.dy == 2) &&
                    (c1.dy != 1 || c1.dx != 2) &&
                    c2.dx == c1.dx && c2.dy == c1.dy &&
                    width % c1.dx == 0 && height % c1.dy == 0 &&
                    c0.w >= width && c0.h >= height &&
                    c1.w >= width / c1.dx && c2.w >= width / c2.dx &&
                    c1.h >= height / c1.dy && c2.h >= height / c2.dy)
                {
                    pView = CreateBgraView(width, height);
                    if (pView)
                    {
                        YuvToBgra(pView->data, width, height, pView->stride,
                            c0.data, c1.data, c2.data, c1.dx, c1.dy, c0.prec, 0xFF);
                    }
                }
            }
        }
        else if (image->color_space == OPJ_CLRSPC_GRAY ||
            image->color_space == OPJ_CLRSPC_UNSPECIFIED)
        {
            if (c0.data && c0.prec >= 8 && c0.prec < 32 &&
                c0.dx == 1 && c0.dy == 1 && c0.w >= width && c0.h >= height)
            {
                pView = CreateBgraView(width, height);
                if (pView)
                {
                    InterleaveBgra(pView->data, width * height,
                        c0.data, c0.prec, c0.sgnd != 0, 0xFF);
                }
            }
        }

        AD_PERFORMANCE_TEST_SET_SIZE(width * height)
        return pView;
    }
}
