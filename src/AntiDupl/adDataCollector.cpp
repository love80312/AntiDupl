/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar, 2013-2018 Borisov Dmitry.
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
#include <windows.h>
#include <algorithm>
#include <vector>
#include <memory>
#include <atomic>
#include <limits>
#include <cmath>
#include <cstdint>
#include <cstring>

#include "adPerformance.h"
#include "adEngine.h"
#include "adImageData.h"
#include "adOptions.h"
#include "adStatus.h"
#include "adResult.h"
#include "adResultStorage.h"
#include "adDataCollector.h"
#include "adImage.h"
#include "adImageUtils.h"
#include "adPixelData.h"
#include "adBlurringDetector.h"
#include "adImageContainerValidation.h"
#include "adBlockinessMetrics.h"

#define XXH_INLINE_ALL
#include <xxhash.h>

namespace ad
{
    namespace
    {
        static const size_t MAX_DECODE_IMAGE_PIXELS = 64u * 1024u * 1024u;
        static const size_t MAX_DECODE_IMAGE_DIMENSION = 32768u;
        static const size_t MAX_DECODE_WORKING_BYTES = 768u * 1024u * 1024u;
        static const size_t MAX_COLLECT_IMAGE_BYTES = 256u * 1024u * 1024u;
        static const size_t MAX_DECODE_HEADROOM_BYTES = 64u * 1024u * 1024u;
        static std::atomic<size_t> g_reservedDecodeBytes(0);

        static size_t DecodeWorkingSetBudget()
        {
            static const size_t budget = []() -> size_t
            {
                MEMORYSTATUSEX memoryStatus = {};
                memoryStatus.dwLength = sizeof(memoryStatus);
                if (GlobalMemoryStatusEx(&memoryStatus) && memoryStatus.ullTotalPhys > 0)
                {
                    const unsigned long long byPhysicalMemory = memoryStatus.ullTotalPhys / 4ULL;
                    const unsigned long long minimum = 256ULL * 1024ULL * 1024ULL;
                    const unsigned long long capped = (std::min)(
                        static_cast<unsigned long long>(MAX_DECODE_WORKING_BYTES),
                        (std::max)(minimum, byPhysicalMemory));
                    return static_cast<size_t>(capped);
                }
                return 512u * 1024u * 1024u;
            }();
            return budget;
        }

        static bool ReserveDecodeBytes(size_t bytes, TStatus *status)
        {
            const size_t budget = DecodeWorkingSetBudget();
            if (status == NULL || bytes == 0 || bytes > budget)
                return false;

            size_t current = g_reservedDecodeBytes.load(std::memory_order_relaxed);
            while (!status->Stopped())
            {
                if (current <= budget - bytes)
                {
                    if (g_reservedDecodeBytes.compare_exchange_weak(
                        current, current + bytes,
                        std::memory_order_acq_rel, std::memory_order_relaxed))
                        return true;
                }
                else
                {
                    ::Sleep(10);
                    current = g_reservedDecodeBytes.load(std::memory_order_relaxed);
                }
            }
            return false;
        }

        static void ReleaseDecodeBytes(size_t bytes)
        {
            if (bytes != 0)
                g_reservedDecodeBytes.fetch_sub(bytes, std::memory_order_acq_rel);
        }

        class TDecodeMemoryReservation
        {
            size_t m_bytes;
        public:
            TDecodeMemoryReservation() : m_bytes(0) {}
            ~TDecodeMemoryReservation() { ReleaseDecodeBytes(m_bytes); }
            bool Acquire(size_t bytes, TStatus *status)
            {
                if (!ReserveDecodeBytes(bytes, status))
                    return false;
                m_bytes = bytes;
                return true;
            }
        };

        static size_t EstimateDecodeBytes(const TImageData *imageData)
        {
            const size_t maximumAccepted =
                MAX_COLLECT_IMAGE_BYTES + MAX_DECODE_IMAGE_PIXELS + MAX_DECODE_HEADROOM_BYTES;

            if (imageData == NULL || imageData->width == 0 || imageData->height == 0)
                return maximumAccepted;

            const size_t width = static_cast<size_t>(imageData->width);
            const size_t height = static_cast<size_t>(imageData->height);
            if (width > MAX_DECODE_IMAGE_DIMENSION || height > MAX_DECODE_IMAGE_DIMENSION ||
                width > MAX_DECODE_IMAGE_PIXELS / height)
                return 0;

            const size_t pixels = width * height;
            const size_t overhead = 32u * 1024u * 1024u;
            if (pixels > ((std::numeric_limits<size_t>::max)() - overhead) / 8u)
                return 0;
            return (std::min)(pixels * 8u + overhead, maximumAccepted);
        }

        class TGlobalUnlockGuard
        {
        public:
            explicit TGlobalUnlockGuard(HGLOBAL handle) : m_handle(handle) {}
            ~TGlobalUnlockGuard()
            {
                if (m_handle != NULL)
                    ::GlobalUnlock(m_handle);
            }
        private:
            HGLOBAL m_handle;
            TGlobalUnlockGuard(const TGlobalUnlockGuard&) = delete;
            TGlobalUnlockGuard& operator=(const TGlobalUnlockGuard&) = delete;
        };


    }

    // The diagnostic image loader shares the production collector's global
    // decode working-set reservation. A null image record intentionally uses
    // the same conservative estimate as files whose dimensions are unknown
    // before decoding. The caller releases the returned byte reservation after
    // all diagnostic image and grayscale buffers have been destroyed.
    size_t AcquireDiagnosticDecodeMemoryReservation(TStatus * status)
    {
        const size_t bytes = EstimateDecodeBytes(NULL);
        return bytes != 0 && ReserveDecodeBytes(bytes, status) ? bytes : 0;
    }

    void ReleaseDiagnosticDecodeMemoryReservation(size_t bytes)
    {
        ReleaseDecodeBytes(bytes);
    }

    static double GetBlockinessSums(const std::vector<unsigned int> & sums)
    {
        return detail::ComputeBlockinessPhaseScore(sums, BLOCKINESS_SIZE);
    }

    double ComputeBlockiness(const TView & gray)
    {
        AD_FUNCTION_PERFORMANCE_TEST

        if (gray.data == NULL || gray.height < BLOCKINESS_SIZE + 1 || gray.width < BLOCKINESS_SIZE + 1)
            return 0.0;

        std::vector<unsigned int> rowSums(gray.height);
        Simd::GetAbsDyRowSums(gray, rowSums.data());
        const double verticalBlockiness = GetBlockinessSums(rowSums);

        std::vector<unsigned int> colSums(gray.width);
        Simd::GetAbsDxColSums(gray, colSums.data());
        const double horizontalBlockiness = GetBlockinessSums(colSums);

        // Keep the two-direction requirement: changing this to max() without a
        // calibrated natural-texture negative set would flag line art, text and
        // grids more often. This change is numeric-safety only; thresholds and
        // the established conservative decision rule remain unchanged.
        return std::min(verticalBlockiness, horizontalBlockiness);
    }

    static uint64_t GetPixelHash(const TView & view)
    {
        if (view.format != TView::Bgra32 && view.format != TView::Rgba32 && view.format != TView::Rgb24)
            return 0;
        XXH3_state_t * state = XXH3_createState();
        if (state == NULL)
            return 0;
        XXH3_64bits_reset(state);
        const size_t rowSize = view.width * 4;
        std::vector<TUInt8> row(rowSize);
        for (size_t y = 0; y < view.height; ++y)
        {
            const TUInt8 * src = view.data + y * view.stride;
            if (view.format == TView::Bgra32)
            {
                XXH3_64bits_update(state, src, rowSize);
                continue;
            }
            if (view.format == TView::Rgba32)
                SimdBgraToRgba(src, view.width, 1, view.stride, row.data(), rowSize);
            else
                SimdRgbToBgra(src, view.width, 1, view.stride, row.data(), rowSize, 0xFF);
            XXH3_64bits_update(state, row.data(), rowSize);
        }
        uint64_t hash = XXH3_64bits_digest(state);
        XXH3_freeState(state);
        return hash == 0 ? 1 : hash;
    }

    static void AreaShares(size_t srcSize, size_t dstSize, std::vector<size_t> & index, std::vector<double> & share)
    {
        const double scale = double(srcSize) / dstSize;
        index.resize(srcSize);
        share.resize(srcSize);
        for (size_t i = 0; i < srcSize; ++i)
        {
            const size_t j = std::min(size_t(i / scale), dstSize - 1);
            index[i] = j;
            share[i] = std::max(0.0, std::min(1.0, (j + 1) * scale - i));
        }
    }

    static void AreaResize(const TView & src, TView & dst)
    {
        if (src.width < dst.width || src.height < dst.height)
        {
            Simd::Resize(src, dst, SimdResizeMethodBilinear);
            return;
        }
        const size_t channels = src.ChannelCount();
        const size_t rowSize = dst.width * channels;
        std::vector<size_t> col, row;
        std::vector<double> colShare, rowShare;
        AreaShares(src.width, dst.width, col, colShare);
        AreaShares(src.height, dst.height, row, rowShare);
        std::vector<uint32_t> whole(rowSize);
        std::vector<double> parts(rowSize), sums(rowSize * dst.height, 0.0);
        for (size_t y = 0; y < src.height; ++y)
        {
            std::fill(whole.begin(), whole.end(), 0);
            std::fill(parts.begin(), parts.end(), 0.0);
            const TUInt8 * p = src.data + y * src.stride;
            for (size_t x = 0; x < src.width; ++x, p += channels)
            {
                const size_t j = col[x] * channels;
                if (colShare[x] >= 1.0)
                {
                    for (size_t c = 0; c < channels; ++c)
                        whole[j + c] += p[c];
                }
                else
                {
                    for (size_t c = 0; c < channels; ++c)
                    {
                        parts[j + c] += p[c] * colShare[x];
                        if (j + channels < rowSize)
                            parts[j + channels + c] += p[c] * (1.0 - colShare[x]);
                    }
                }
            }
            double * first = sums.data() + row[y] * rowSize;
            double * next = row[y] + 1 < dst.height ? first + rowSize : NULL;
            for (size_t i = 0; i < rowSize; ++i)
            {
                const double v = whole[i] + parts[i];
                first[i] += v * rowShare[y];
                if (next && rowShare[y] < 1.0)
                    next[i] += v * (1.0 - rowShare[y]);
            }
        }
        const double area = double(src.width) / dst.width * double(src.height) / dst.height;
        for (size_t y = 0; y < dst.height; ++y)
        {
            TUInt8 * q = dst.data + y * dst.stride;
            for (size_t i = 0; i < rowSize; ++i)
                q[i] = TUInt8(std::min(255.0, sums[y * rowSize + i] / area + 0.5));
        }
    }

    // Composite each source pixel over white before reducing it. This avoids
    // allowing RGB values hidden under fully transparent pixels to affect the
    // colour thumbnail. Work is bounded to the 64x64 output; no full-size
    // intermediate bitmap is allocated.
    static void FillColorAlphaToWhite(const TView & view, TUInt8 * color, bool hasTransparency)
    {
        const size_t n = COLOR_IMAGE_SIZE;
        const bool rgba = view.format == TView::Rgba32;
        const size_t blueIndex = rgba ? 2 : 0;
        const size_t greenIndex = 1;
        const size_t redIndex = rgba ? 0 : 2;

        if (view.width < n || view.height < n)
        {
            for (size_t oy = 0; oy < n; ++oy)
            {
                const double fy = (oy + 0.5) * double(view.height) / n - 0.5;
                const int y0i = static_cast<int>(std::floor(fy));
                const int y1i = y0i + 1;
                const double wy = fy - y0i;
                const size_t y0 = static_cast<size_t>(std::max(0, std::min(int(view.height) - 1, y0i)));
                const size_t y1 = static_cast<size_t>(std::max(0, std::min(int(view.height) - 1, y1i)));
                for (size_t ox = 0; ox < n; ++ox)
                {
                    const double fx = (ox + 0.5) * double(view.width) / n - 0.5;
                    const int x0i = static_cast<int>(std::floor(fx));
                    const int x1i = x0i + 1;
                    const double wx = fx - x0i;
                    const size_t x0 = static_cast<size_t>(std::max(0, std::min(int(view.width) - 1, x0i)));
                    const size_t x1 = static_cast<size_t>(std::max(0, std::min(int(view.width) - 1, x1i)));
                    const size_t sourceIndices[4] = { y0 * view.stride + x0 * 4, y0 * view.stride + x1 * 4,
                        y1 * view.stride + x0 * 4, y1 * view.stride + x1 * 4 };
                    const double weights[4] = { (1.0 - wx) * (1.0 - wy), wx * (1.0 - wy),
                        (1.0 - wx) * wy, wx * wy };
                    double sums[3] = { 0.0, 0.0, 0.0 };
                    for (size_t k = 0; k < 4; ++k)
                    {
                        const TUInt8 *p = view.data + sourceIndices[k];
                        const unsigned int a = hasTransparency ? p[3] : 255u;
                        sums[0] += ((static_cast<unsigned int>(p[blueIndex]) * a + 255u * (255u - a) + 127u) / 255u) * weights[k];
                        sums[1] += ((static_cast<unsigned int>(p[greenIndex]) * a + 255u * (255u - a) + 127u) / 255u) * weights[k];
                        sums[2] += ((static_cast<unsigned int>(p[redIndex]) * a + 255u * (255u - a) + 127u) / 255u) * weights[k];
                    }
                    const size_t out = (oy * n + ox) * 3;
                    for (size_t c = 0; c < 3; ++c)
                        color[out + c] = TUInt8(std::max(0.0, std::min(255.0, sums[c] + 0.5)));
                }
            }
            return;
        }

        const double scaleX = double(view.width) / n;
        const double scaleY = double(view.height) / n;
        for (size_t oy = 0; oy < n; ++oy)
        {
            const double sy0 = oy * scaleY;
            const double sy1 = (oy + 1) * scaleY;
            const size_t y0 = static_cast<size_t>(std::floor(sy0));
            const size_t y1 = (std::min)(view.height, static_cast<size_t>(std::ceil(sy1)));
            for (size_t ox = 0; ox < n; ++ox)
            {
                const double sx0 = ox * scaleX;
                const double sx1 = (ox + 1) * scaleX;
                const size_t x0 = static_cast<size_t>(std::floor(sx0));
                const size_t x1 = (std::min)(view.width, static_cast<size_t>(std::ceil(sx1)));
                double sums[3] = { 0.0, 0.0, 0.0 };
                double totalWeight = 0.0;
                for (size_t y = y0; y < y1; ++y)
                {
                    const double wy = (std::min)(sy1, double(y + 1)) - (std::max)(sy0, double(y));
                    const TUInt8 *row = view.data + y * view.stride;
                    for (size_t x = x0; x < x1; ++x)
                    {
                        const double wx = (std::min)(sx1, double(x + 1)) - (std::max)(sx0, double(x));
                        const double weight = wx * wy;
                        const TUInt8 *p = row + x * 4;
                        const unsigned int a = hasTransparency ? p[3] : 255u;
                        sums[0] += ((static_cast<unsigned int>(p[blueIndex]) * a + 255u * (255u - a) + 127u) / 255u) * weight;
                        sums[1] += ((static_cast<unsigned int>(p[greenIndex]) * a + 255u * (255u - a) + 127u) / 255u) * weight;
                        sums[2] += ((static_cast<unsigned int>(p[redIndex]) * a + 255u * (255u - a) + 127u) / 255u) * weight;
                        totalWeight += weight;
                    }
                }
                const size_t out = (oy * n + ox) * 3;
                for (size_t c = 0; c < 3; ++c)
                    color[out + c] = totalWeight > 0.0 ?
                        TUInt8(std::min(255.0, sums[c] / totalWeight + 0.5)) : 255;
            }
        }
    }

    static void FillColor(const TView & view, TUInt8 * color, bool hasTransparency)
    {
        const size_t n = COLOR_IMAGE_SIZE;
        if (view.format != TView::Bgra32 && view.format != TView::Rgba32 && view.format != TView::Rgb24 &&
            view.format != TView::Bgr24 && view.format != TView::Gray8)
        {
            memset(color, 0, COLOR_DATA_SIZE);
            return;
        }
        if (view.format == TView::Bgra32 || view.format == TView::Rgba32)
        {
            if (hasTransparency)
            {
                FillColorAlphaToWhite(view, color, true);
                return;
            }

            TView thumb(n, n, view.format, NULL);
            AreaResize(view, thumb);
            const bool rgba = view.format == TView::Rgba32;
            const size_t blueIndex = rgba ? 2 : 0;
            const size_t redIndex = rgba ? 0 : 2;
            for (size_t y = 0; y < n; ++y)
            {
                const TUInt8 *row = thumb.data + y * thumb.stride;
                for (size_t x = 0; x < n; ++x)
                {
                    const TUInt8 *pixel = row + x * 4;
                    const size_t output = (y * n + x) * 3;
                    color[output] = pixel[blueIndex];
                    color[output + 1] = pixel[1];
                    color[output + 2] = pixel[redIndex];
                }
            }
            return;
        }
        TView thumb(n, n, view.format, NULL);
        AreaResize(view, thumb);
        switch (view.format)
        {
        case TView::Rgb24:
            SimdBgrToRgb(thumb.data, n, n, thumb.stride, color, n * 3);
            break;
        case TView::Bgr24:
            for (size_t y = 0; y < n; ++y)
                memcpy(color + y * n * 3, thumb.data + y * thumb.stride, n * 3);
            break;
        default:
            SimdGrayToBgr(thumb.data, n, n, thumb.stride, color, n * 3);
            break;
        }
    }

    static TUInt16 ReadBmpUInt16(const TUInt8 *data)
    {
        return TUInt16(TUInt16(data[0]) | TUInt16(TUInt16(data[1]) << 8));
    }

    static TUInt32 ReadBmpUInt32(const TUInt8 *data)
    {
        return TUInt32(data[0]) | (TUInt32(data[1]) << 8) |
            (TUInt32(data[2]) << 16) | (TUInt32(data[3]) << 24);
    }

    static bool BmpHasMeaningfulAlphaMask(HGLOBAL hGlobal, size_t dataSize)
    {
        if (hGlobal == NULL || dataSize < 14u + 40u)
            return true;

        const TUInt8 *bytes = static_cast<const TUInt8*>(::GlobalLock(hGlobal));
        if (bytes == NULL)
            return true;

        bool hasMeaningfulAlpha = true;
        if (bytes[0] == 'B' && bytes[1] == 'M')
        {
            const size_t dibOffset = 14u;
            const TUInt32 dibSize = ReadBmpUInt32(bytes + dibOffset);
            if (dibSize >= 40u && dibSize <= dataSize - dibOffset)
            {
                const TUInt16 bitsPerPixel = ReadBmpUInt16(bytes + dibOffset + 14u);
                if (bitsPerPixel != 32u)
                {
                    hasMeaningfulAlpha = false;
                }
                else
                {
                    const TUInt32 compression = ReadBmpUInt32(bytes + dibOffset + 16u);
                    const TUInt32 pixelOffset = ReadBmpUInt32(bytes + 10u);
                    if (dibSize >= 56u)
                    {
                        hasMeaningfulAlpha = ReadBmpUInt32(bytes + dibOffset + 52u) != 0;
                    }
                    else if ((dibSize == 40u || dibSize == 52u) && compression == 6u)
                    {
                        const size_t alphaMaskOffset = dibOffset + dibSize;
                        const size_t alphaMaskEnd = alphaMaskOffset + sizeof(TUInt32);
                        if (dataSize >= alphaMaskEnd && pixelOffset >= alphaMaskEnd)
                            hasMeaningfulAlpha = ReadBmpUInt32(bytes + alphaMaskOffset) != 0;
                        else
                            hasMeaningfulAlpha = true;
                    }
                    else if (compression == 0u || compression == 3u)
                    {
                        hasMeaningfulAlpha = false;
                    }
                }
            }
        }
        ::GlobalUnlock(hGlobal);
        return hasMeaningfulAlpha;
    }

    static bool FillAlpha(const TView & view, TUInt8 * alpha, bool hasAlphaChannel)
    {
        const size_t n = COLOR_IMAGE_SIZE;
        if (!hasAlphaChannel || (view.format != TView::Bgra32 && view.format != TView::Rgba32))
        {
            memset(alpha, 0xFF, COLOR_ALPHA_DATA_SIZE);
            return false;
        }

        TUInt8 minimumAlpha = 255;
        const double scaleX = double(view.width) / n;
        const double scaleY = double(view.height) / n;
        for (size_t oy = 0; oy < n; ++oy)
        {
            const double sy0 = oy * scaleY;
            const double sy1 = (oy + 1) * scaleY;
            const size_t y0 = static_cast<size_t>(std::floor(sy0));
            const size_t y1 = (std::min)(view.height, static_cast<size_t>(std::ceil(sy1)));
            for (size_t ox = 0; ox < n; ++ox)
            {
                const double sx0 = ox * scaleX;
                const double sx1 = (ox + 1) * scaleX;
                const size_t x0 = static_cast<size_t>(std::floor(sx0));
                const size_t x1 = (std::min)(view.width, static_cast<size_t>(std::ceil(sx1)));
                double sum = 0.0;
                double totalWeight = 0.0;
                for (size_t y = y0; y < y1; ++y)
                {
                    const double wy = (std::min)(sy1, double(y + 1)) - (std::max)(sy0, double(y));
                    const TUInt8 *row = view.data + y * view.stride;
                    for (size_t x = x0; x < x1; ++x)
                    {
                        const double wx = (std::min)(sx1, double(x + 1)) - (std::max)(sx0, double(x));
                        const double weight = wx * wy;
                        const TUInt8 value = row[x * 4 + 3];
                        minimumAlpha = (std::min)(minimumAlpha, value);
                        sum += value * weight;
                        totalWeight += weight;
                    }
                }
                alpha[oy * n + ox] = totalWeight > 0.0 ?
                    TUInt8(std::min(255.0, sum / totalWeight + 0.5)) : 255;
            }
        }
        return minimumAlpha < 255;
    }

    static void CompositeGrayToWhite(const TView & source, TView & gray, bool hasTransparency)
    {
        if (!hasTransparency || (source.format != TView::Bgra32 && source.format != TView::Rgba32))
            return;
        for (size_t y = 0; y < source.height; ++y)
        {
            const TUInt8 *src = source.data + y * source.stride;
            TUInt8 *dst = gray.data + y * gray.stride;
            for (size_t x = 0; x < source.width; ++x)
            {
                const unsigned int a = src[x * 4 + 3];
                dst[x] = TUInt8((static_cast<unsigned int>(dst[x]) * a + 255u * (255u - a) + 127u) / 255u);
            }
        }
    }

    TDataCollector::TDataCollector(TEngine *pEngine)
        :m_pOptions(pEngine->Options()),
        m_pResult(pEngine->Result()),
        m_pStatus(pEngine->Status())
    {
        for (int size = INITIAL_REDUCED_IMAGE_SIZE; size > m_pOptions->advanced.reducedImageSize; size >>= 1)
            m_pGrayBuffers.push_back(new TView(size, size, size, TView::Gray8, NULL));
    }

    TDataCollector::~TDataCollector()
    {
        for (size_t i = 0; i < m_pGrayBuffers.size(); ++i)
            delete m_pGrayBuffers[i];
    }

    void TDataCollector::Fill(TImageData* pImageData)
    {
        AD_FUNCTION_PERFORMANCE_TEST
        if (pImageData == NULL)
            return;

        struct TGlobalMemoryGuard
        {
            TImageData *imageData;
            explicit TGlobalMemoryGuard(TImageData *value) : imageData(value) {}
            ~TGlobalMemoryGuard() { if (imageData != NULL) imageData->FreeGlobal(); }
        } globalMemoryGuard(pImageData);
        (void)globalMemoryGuard;

        if (m_pStatus != NULL && m_pStatus->Stopped())
            return;

        if (!pImageData->crc32c)
            SetCrc32c(pImageData);
        if (pImageData->PixelDataFillingNeed(m_pOptions))
            FillPixelData(pImageData);
        if (pImageData->DefectCheckingNeed(m_pOptions))
            CheckOnDefect(pImageData);
        if (m_pStatus != NULL && m_pStatus->Stopped())
            return;
        TDefectType defect = pImageData->GetDefect(m_pOptions);
        if (defect > AD_DEFECT_NONE)
            m_pResult->AddDefectImage(pImageData, defect);
        pImageData->FillOther(m_pOptions);
    }

    void TDataCollector::FillPixelData(TImageData* pImageData)
    {
        AD_FUNCTION_PERFORMANCE_TEST

        if (pImageData->data == NULL || pImageData->hGlobal == NULL || m_pGrayBuffers.empty())
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        const size_t decodeReservationBytes = EstimateDecodeBytes(pImageData);
        TDecodeMemoryReservation decodeReservation;
        if (decodeReservationBytes == 0 || !decodeReservation.Acquire(decodeReservationBytes, m_pStatus))
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        std::unique_ptr<TImage> image(TImage::Load(pImageData->hGlobal, m_pOptions));
        if (!image)
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        TView* sourceView = image->View();
        if (sourceView == NULL || sourceView->data == NULL ||
            sourceView->width == 0 || sourceView->height == 0 ||
            sourceView->stride == 0 ||
            sourceView->width > MAX_DECODE_IMAGE_DIMENSION ||
            sourceView->height > MAX_DECODE_IMAGE_DIMENSION ||
            sourceView->width > MAX_DECODE_IMAGE_PIXELS / sourceView->height)
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        const size_t sourceStride = static_cast<size_t>(sourceView->stride);
        if (sourceStride == 0 || sourceView->height > MAX_COLLECT_IMAGE_BYTES / sourceStride)
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        pImageData->height = static_cast<TUInt32>(sourceView->height);
        pImageData->width = static_cast<TUInt32>(sourceView->width);
        pImageData->type = static_cast<TImageType>(image->Format());

        TPixelData& data = *pImageData->data;
        bool hasAlphaChannel = sourceView->format == TView::Bgra32 || sourceView->format == TView::Rgba32;
        if (hasAlphaChannel && image->Format() == TImage::Bmp)
            hasAlphaChannel = BmpHasMeaningfulAlphaMask(pImageData->hGlobal, pImageData->hGlobalSize);
        data.hasTransparency = FillAlpha(*sourceView, data.alpha, hasAlphaChannel);

        TView gray(sourceView->width, sourceView->height, TView::Gray8, NULL);
        if (gray.data == NULL || gray.stride == 0)
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        if (sourceView->format == TView::Format::Rgb24)
            Simd::RgbToGray(*sourceView, gray);
        else if (sourceView->format == TView::Format::Rgba32)
            Simd::RgbaToGray(*sourceView, gray);
        else
            Simd::BgraToGray(*sourceView, gray);

        CompositeGrayToWhite(*sourceView, gray, data.hasTransparency);

        // These metrics are optional diagnostics. Keep the grayscale image for
        // duplicate comparison, but avoid full-resolution metric passes when
        // their respective checks are disabled. The decoded format is used
        // here (rather than the filename extension) to preserve correctness for
        // files whose extension does not match their actual image format.
        const adDefectOptions & defectOptions = m_pOptions->defect;
        if (defectOptions.checkOnBlockiness == TRUE &&
            (defectOptions.checkOnBlockinessOnlyNotJpeg != TRUE || pImageData->type != AD_IMAGE_JPEG))
        {
            pImageData->blockiness = GetBlockiness(gray);
        }
        if (defectOptions.checkOnBlurring == TRUE)
        {
            TBlurringDetector blurringDetector;
            pImageData->blurring = blurringDetector.Detect(gray);
        }
        pImageData->imageExif = image->ImageExif();

        AreaResize(gray, *m_pGrayBuffers.front());
        for (size_t i = 1; i < m_pGrayBuffers.size(); ++i)
            Simd::ReduceGray2x2(*m_pGrayBuffers[i - 1], *m_pGrayBuffers[i]);

        TView reducedView(data.side, data.side, data.side, TView::Gray8, data.main);
        ReduceGray2x2(*m_pGrayBuffers.back(), reducedView);
        data.pixelHash = GetPixelHash(*sourceView);
        FillColor(*sourceView, data.color, data.hasTransparency);
        data.filled = true;
    }

    void TDataCollector::CheckOnDefect(TImageData* pImageData)
    {
        if (pImageData->type == AD_IMAGE_NONE || pImageData->hGlobal == NULL)
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        if (pImageData->type != AD_IMAGE_JPEG && pImageData->type != AD_IMAGE_PNG &&
            pImageData->type != AD_IMAGE_WEBP)
        {
            pImageData->defect = AD_DEFECT_NONE;
            return;
        }
        if (pImageData->hGlobalSize == 0)
        {
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        size_t dataSize = pImageData->hGlobalSize;
        if (pImageData->size > 0 && pImageData->size < static_cast<TUInt64>(dataSize))
            dataSize = static_cast<size_t>(pImageData->size);

        const TUInt8 *data = static_cast<const TUInt8*>(::GlobalLock(pImageData->hGlobal));
        if (data == NULL)
        {
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }
        TGlobalUnlockGuard unlockGuard(pImageData->hGlobal);
        (void)unlockGuard;

        if (pImageData->type == AD_IMAGE_JPEG)
        {
            const detail::JpegContainerStatus status = detail::ValidateJpegContainer(data, dataSize);
            if (status == detail::JPEG_CONTAINER_MISSING_EOI)
            {
                pImageData->defect = AD_DEFECT_JPEG_END_MARKER_IS_ABSENT;
                return;
            }
            if (status == detail::JPEG_CONTAINER_INVALID)
            {
                pImageData->defect = AD_DEFECT_UNKNOWN;
                return;
            }
        }
        else if (pImageData->type == AD_IMAGE_PNG)
        {
            if (!detail::ValidatePngContainer(data, dataSize))
            {
                pImageData->defect = AD_DEFECT_UNKNOWN;
                return;
            }
        }
        else if (pImageData->type == AD_IMAGE_WEBP)
        {
            if (!detail::ValidateWebpContainer(data, dataSize))
            {
                pImageData->defect = AD_DEFECT_UNKNOWN;
                return;
            }
        }

        pImageData->defect = AD_DEFECT_NONE;
    }

    void TDataCollector::SetCrc32c(TImageData* pImageData)
    {
        AD_FUNCTION_PERFORMANCE_TEST
        if (pImageData->hGlobal)
        {
            void *data = ::GlobalLock(pImageData->hGlobal);
            if (data != NULL)
            {
                size_t size = pImageData->hGlobalSize;
                pImageData->crc32c = size > 0 ? SimdCrc32c(data, size) : -1;
                ::GlobalUnlock(pImageData->hGlobal);
            }
            else
            {
                pImageData->crc32c = -1;
            }
        }
        else
        {
            pImageData->crc32c = -1;
        }
    }

    double TDataCollector::GetBlockiness(const TView & gray)
    {
        return ComputeBlockiness(gray);
    }

    double TDataCollector::GetBlockiness(const std::vector<unsigned int> & sums)
    {
        return GetBlockinessSums(sums);
    }
}
