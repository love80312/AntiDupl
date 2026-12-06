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

#include "adJxl.h"
#include "adPerformance.h"
#include "adLogger.h"

#include <jxl/decode.h>
#include <jxl/decode_cxx.h>
#include <jxl/resizable_parallel_runner.h>
#include <jxl/resizable_parallel_runner_cxx.h>

#include <algorithm>
#include <limits>
#include <new>
#include <vector>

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

    bool TJxl::Supported(HGLOBAL hGlobal)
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

        const JxlSignature signature = JxlSignatureCheck(data, dataSize);
        return signature != JXL_SIG_NOT_ENOUGH_BYTES && signature != JXL_SIG_INVALID;
    }

    TJxl* TJxl::Load(HGLOBAL hGlobal)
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

        auto runner = JxlResizableParallelRunnerMake(nullptr);
        if (!runner)
            return NULL;

        auto decoder = JxlDecoderMake(nullptr);
        if (!decoder)
            return NULL;

        if (JXL_DEC_SUCCESS != JxlDecoderSubscribeEvents(
            decoder.get(), JXL_DEC_BASIC_INFO | JXL_DEC_COLOR_ENCODING | JXL_DEC_FULL_IMAGE))
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG("JxlDecoderSubscribeEvents failed.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        if (JXL_DEC_SUCCESS != JxlDecoderSetParallelRunner(
            decoder.get(), JxlResizableParallelRunner, runner.get()))
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG("JxlDecoderSetParallelRunner failed.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        JxlBasicInfo info = {};
        const JxlPixelFormat format = { 4, JXL_TYPE_UINT8, JXL_NATIVE_ENDIAN, 0 };
        size_t expectedOutputSize = 0;
        std::vector<uint8_t> pixels;
        bool outputBufferSet = false;

        if (JXL_DEC_SUCCESS != JxlDecoderSetInput(decoder.get(), data, dataSize))
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG("JxlDecoderSetInput failed.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }
        JxlDecoderCloseInput(decoder.get());

        for (;;)
        {
            const JxlDecoderStatus status = JxlDecoderProcessInput(decoder.get());

            if (status == JXL_DEC_ERROR)
            {
#ifdef AD_LOGGER_ENABLE
                AD_LOG("JPEG XL decoder error.");
#endif//AD_LOGGER_ENABLE
                return NULL;
            }
            if (status == JXL_DEC_NEED_MORE_INPUT)
            {
#ifdef AD_LOGGER_ENABLE
                AD_LOG("JPEG XL decoder requested more input after the complete file was supplied.");
#endif//AD_LOGGER_ENABLE
                return NULL;
            }
            if (status == JXL_DEC_BASIC_INFO)
            {
                if (JXL_DEC_SUCCESS != JxlDecoderGetBasicInfo(decoder.get(), &info))
                {
#ifdef AD_LOGGER_ENABLE
                    AD_LOG("JxlDecoderGetBasicInfo failed.");
#endif//AD_LOGGER_ENABLE
                    return NULL;
                }

                const size_t maxOutputSize = static_cast<size_t>(std::numeric_limits<int>::max());
                const size_t width = static_cast<size_t>(info.xsize);
                const size_t height = static_cast<size_t>(info.ysize);
                if (width == 0 || height == 0 || width > maxOutputSize / 4 ||
                    height > maxOutputSize / (width * 4))
                {
#ifdef AD_LOGGER_ENABLE
                    AD_LOG("JPEG XL dimensions exceed the supported output size.");
#endif//AD_LOGGER_ENABLE
                    return NULL;
                }
                expectedOutputSize = width * height * 4;

                // The application already parallelizes image collection. Limit
                // nested JPEG XL workers to avoid multiplying the thread count.
                size_t suggestedThreads = JxlResizableParallelRunnerSuggestThreads(
                    info.xsize, info.ysize);
                if (suggestedThreads == 0)
                    suggestedThreads = 1;
                JxlResizableParallelRunnerSetThreads(
                    runner.get(), std::min<size_t>(suggestedThreads, 2));
            }
            else if (status == JXL_DEC_COLOR_ENCODING)
            {
                size_t iccSize = 0;
                if (JXL_DEC_SUCCESS != JxlDecoderGetICCProfileSize(
                    decoder.get(), JXL_COLOR_PROFILE_TARGET_DATA, &iccSize))
                {
#ifdef AD_LOGGER_ENABLE
                    AD_LOG("JxlDecoderGetICCProfileSize failed.");
#endif//AD_LOGGER_ENABLE
                    return NULL;
                }
                // The application currently does not retain the ICC profile.
            }
            else if (status == JXL_DEC_NEED_IMAGE_OUT_BUFFER)
            {
                if (expectedOutputSize == 0)
                {
#ifdef AD_LOGGER_ENABLE
                    AD_LOG("JPEG XL output buffer was requested before valid dimensions were received.");
#endif//AD_LOGGER_ENABLE
                    return NULL;
                }

                size_t bufferSize = 0;
                if (JXL_DEC_SUCCESS != JxlDecoderImageOutBufferSize(
                    decoder.get(), &format, &bufferSize) || bufferSize != expectedOutputSize)
                {
#ifdef AD_LOGGER_ENABLE
                    AD_LOG("JPEG XL decoder returned an invalid output buffer size.");
#endif//AD_LOGGER_ENABLE
                    return NULL;
                }

                try
                {
                    pixels.resize(expectedOutputSize);
                }
                catch (const std::bad_alloc&)
                {
#ifdef AD_LOGGER_ENABLE
                    AD_LOG("Unable to allocate the JPEG XL output buffer.");
#endif//AD_LOGGER_ENABLE
                    return NULL;
                }

                if (JXL_DEC_SUCCESS != JxlDecoderSetImageOutBuffer(
                    decoder.get(), &format, pixels.data(), pixels.size()))
                {
#ifdef AD_LOGGER_ENABLE
                    AD_LOG("JxlDecoderSetImageOutBuffer failed.");
#endif//AD_LOGGER_ENABLE
                    return NULL;
                }
                outputBufferSet = true;
            }
            else if (status == JXL_DEC_FULL_IMAGE)
            {
                // The decoder has produced a full frame; continue until SUCCESS.
            }
            else if (status == JXL_DEC_SUCCESS)
            {
                break;
            }
            else
            {
#ifdef AD_LOGGER_ENABLE
                AD_LOG("Unknown JPEG XL decoder status.");
#endif//AD_LOGGER_ENABLE
                return NULL;
            }
        }

        if (!outputBufferSet || expectedOutputSize == 0 || pixels.size() != expectedOutputSize)
            return NULL;

        const size_t width = static_cast<size_t>(info.xsize);
        const size_t height = static_cast<size_t>(info.ysize);
        TView* pView = new (std::nothrow) TView(
            width, height, width * 4, TView::Rgba32, NULL);
        if (!pView || !pView->data)
        {
            delete pView;
            return NULL;
        }

        memcpy(pView->data, pixels.data(), expectedOutputSize);
        AD_PERFORMANCE_TEST_SET_SIZE(expectedOutputSize)

        TJxl* pJxl = new (std::nothrow) TJxl();
        if (!pJxl)
        {
            delete pView;
            return NULL;
        }

        pJxl->m_pView = pView;
        pJxl->m_format = TImage::Jxl;
        return pJxl;
    }
}
