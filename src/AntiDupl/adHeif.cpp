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

#include "adHeif.h"
#include "adPerformance.h"
#include "adLogger.h"

// Install vcpkg to get libheif see https://github.com/microsoft/vcpkg
#include "libheif\\heif.h"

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

        class THeifLibraryGuard
        {
        public:
            explicit THeifLibraryGuard(bool initialized) : m_initialized(initialized) {}
            ~THeifLibraryGuard()
            {
                if (m_initialized)
                    heif_deinit();
            }

        private:
            bool m_initialized;
            THeifLibraryGuard(const THeifLibraryGuard&) = delete;
            THeifLibraryGuard& operator=(const THeifLibraryGuard&) = delete;
        };
    }

    bool THeif::Supported(HGLOBAL hGlobal)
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

        const heif_filetype_result filetypeCheck = heif_check_filetype(data, dataSize);
        return filetypeCheck == heif_filetype_yes_supported ||
            filetypeCheck == heif_filetype_maybe;
    }

    THeif* THeif::Load(HGLOBAL hGlobal)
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

        heif_error error = heif_init(NULL);
        if (error.code != heif_error_Ok)
        {
#ifdef AD_LOGGER_ENABLE
            if (error.message)
                AD_LOG(error.message);
#endif//AD_LOGGER_ENABLE
            return NULL;
        }
        THeifLibraryGuard libraryGuard(true);

        std::unique_ptr<heif_context, decltype(&heif_context_free)> context(
            heif_context_alloc(), &heif_context_free);
        if (!context)
            return NULL;

        error = heif_context_read_from_memory_without_copy(
            context.get(), data, dataSize, nullptr);
        if (error.code != heif_error_Ok)
        {
#ifdef AD_LOGGER_ENABLE
            if (error.message)
                AD_LOG(error.message);
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        // The application already runs image-collection workers. Keep libheif
        // single-threaded per image to prevent nested oversubscription.
        heif_context_set_max_decoding_threads(context.get(), 1);

        heif_image_handle* rawHandle = NULL;
        error = heif_context_get_primary_image_handle(context.get(), &rawHandle);
        if (error.code != heif_error_Ok || !rawHandle)
        {
#ifdef AD_LOGGER_ENABLE
            if (error.message)
                AD_LOG(error.message);
#endif//AD_LOGGER_ENABLE
            return NULL;
        }
        std::unique_ptr<heif_image_handle, decltype(&heif_image_handle_release)> handle(
            rawHandle, &heif_image_handle_release);

        const int imageWidth = heif_image_handle_get_width(handle.get());
        const int imageHeight = heif_image_handle_get_height(handle.get());
        const bool hasAlpha = heif_image_handle_has_alpha_channel(handle.get()) != 0;
        const size_t bytesPerPixel = hasAlpha ? 4 : 3;
        const size_t maxBytes = static_cast<size_t>(std::numeric_limits<int>::max());
        if (imageWidth <= 0 || imageHeight <= 0 ||
            static_cast<size_t>(imageWidth) > maxBytes / bytesPerPixel ||
            static_cast<size_t>(imageHeight) >
                maxBytes / (static_cast<size_t>(imageWidth) * bytesPerPixel))
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG("HEIF image dimensions exceed the supported output size.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        std::unique_ptr<heif_decoding_options, decltype(&heif_decoding_options_free)> options(
            heif_decoding_options_alloc(), &heif_decoding_options_free);
        if (!options)
            return NULL;
        options->ignore_transformations = 0;

        heif_image* rawImage = NULL;
        error = heif_decode_image(
            handle.get(), &rawImage, heif_colorspace_RGB,
            hasAlpha ? heif_chroma_interleaved_RGBA : heif_chroma_interleaved_RGB,
            options.get());
        if (error.code != heif_error_Ok || !rawImage)
        {
#ifdef AD_LOGGER_ENABLE
            if (error.message)
                AD_LOG(error.message);
#endif//AD_LOGGER_ENABLE
            return NULL;
        }
        std::unique_ptr<heif_image, decltype(&heif_image_release)> image(
            rawImage, &heif_image_release);

        int imageStride = 0;
        const uint8_t* imageData = heif_image_get_plane_readonly(
            image.get(), heif_channel_interleaved, &imageStride);
        const size_t minimumStride = static_cast<size_t>(imageWidth) * bytesPerPixel;
        if (!imageData || imageStride <= 0 ||
            static_cast<size_t>(imageStride) < minimumStride ||
            static_cast<size_t>(imageHeight) > maxBytes / static_cast<size_t>(imageStride))
        {
#ifdef AD_LOGGER_ENABLE
            AD_LOG("HEIF decoder returned an invalid image plane or stride.");
#endif//AD_LOGGER_ENABLE
            return NULL;
        }

        const auto viewFormat = hasAlpha ? TView::Rgba32 : TView::Rgb24;
        TView* pView = new (std::nothrow) TView(
            static_cast<size_t>(imageWidth), static_cast<size_t>(imageHeight),
            static_cast<size_t>(imageStride), viewFormat, NULL);
        if (!pView || !pView->data)
        {
            delete pView;
            return NULL;
        }

        const size_t copySize = static_cast<size_t>(imageHeight) *
            static_cast<size_t>(imageStride);
        memcpy(pView->data, imageData, copySize);
        AD_PERFORMANCE_TEST_SET_SIZE(copySize)

        THeif* pHeif = new (std::nothrow) THeif();
        if (!pHeif)
        {
            delete pView;
            return NULL;
        }

        pHeif->m_pView = pView;
        pHeif->m_format = TImage::Heif;
        return pHeif;
    }
}
