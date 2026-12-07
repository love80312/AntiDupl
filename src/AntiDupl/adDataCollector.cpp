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

#include "adPerformance.h"
#include "adEngine.h"
#include "adImageData.h"
#include "adOptions.h"
#include "adStatus.h"
#include "adResult.h"
#include "adResultStorage.h"
#include "adDataCollector.h"
#include "adImageUtils.h"
#include "adPixelData.h"
#include "adBlurringDetector.h"

#define XXH_INLINE_ALL
#include <xxhash.h>

namespace ad
{
    namespace
    {
        static const size_t MAX_DECODE_IMAGE_PIXELS = 64u * 1024u * 1024u;
        static const size_t MAX_DECODE_IMAGE_DIMENSION = 32768u;
        static const size_t MAX_DECODE_WORKING_BYTES = 768u * 1024u * 1024u;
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
            if (imageData == NULL || imageData->width == 0 || imageData->height == 0)
                return 544u * 1024u * 1024u; // Unknown dimensions: serialize conservatively.

            const size_t width = static_cast<size_t>(imageData->width);
            const size_t height = static_cast<size_t>(imageData->height);
            if (width > MAX_DECODE_IMAGE_DIMENSION || height > MAX_DECODE_IMAGE_DIMENSION ||
                width > MAX_DECODE_IMAGE_PIXELS / height)
                return 0;

            const size_t pixels = width * height;
            const size_t overhead = 32u * 1024u * 1024u;
            if (pixels > ((std::numeric_limits<size_t>::max)() - overhead) / 8u)
                return 0;
            // Reserve decoded source, grayscale copy, and decoder/intermediate headroom.
            return pixels * 8u + overhead;
        }
    }

    // Агрегация сумм по BLOCKINESS_SIZE-блокам: (max−next)/(max+next)×100.
    static double GetBlockinessSums(const std::vector<unsigned int> & sums)
    {
        std::vector<unsigned int> block(BLOCKINESS_SIZE, 0);
        size_t end = (sums.size() - 1)/block.size()*block.size(); 
        for(size_t i = 0; i < end; ++i)
            block[i%block.size()] += sums[i];
        std::sort(block.rbegin(), block.rend());
        const double denominator = double(block[0]) + double(block[1]);
        // Плоское изображение (суммы нулевые) — нулевой знаменатель: 0 вместо NaN.
        return denominator == 0.0 ? 0.0 : double(block[0] - block[1])/denominator*100.0;
    }

    // Алгоритм идентичен классическому пайплайну (TDataCollector::GetBlockiness):
    // суммы |dY| по строкам и |dX| по столбцам серого растра, агрегация по 8×8-блокам,
    // (max−next)/(max+next)×100 по минимальному из двух направлений.
    double ComputeBlockiness(const TView & gray)
    {
        AD_FUNCTION_PERFORMANCE_TEST

        if(gray.height < BLOCKINESS_SIZE + 1 || gray.width < BLOCKINESS_SIZE + 1)
            return 0;

        std::vector<unsigned int> rowSums(gray.height);
        Simd::GetAbsDyRowSums(gray, &rowSums[0]);
        double verticalBlockiness = GetBlockinessSums(rowSums);

        std::vector<unsigned int> colSums(gray.width);
        Simd::GetAbsDxColSums(gray, &colSums[0]);
        double horizontalBlockiness = GetBlockinessSums(colSums);

        return std::min(verticalBlockiness, horizontalBlockiness);
    }
  
    // XXH3-64 of the image as BGRA rows, the layout most decoders give; the
    // others are converted row by row, so the same pixels hash the same
    // whatever the file format. 0 is kept for "unknown".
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
                SimdBgraToRgba(src, view.width, 1, view.stride, row.data(), rowSize); // swaps red and blue
            else
                SimdRgbToBgra(src, view.width, 1, view.stride, row.data(), rowSize, 0xFF);
            XXH3_64bits_update(state, row.data(), rowSize);
        }
        uint64_t hash = XXH3_64bits_digest(state);
        XXH3_freeState(state);
        return hash == 0 ? 1 : hash;
    }

    // For each source column (row): the output column it starts in, and the
    // share of it that falls there; the rest falls in the next one. A source
    // pixel never spans more than two outputs when the image shrinks.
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

    // Area averaging, a box filter: each output pixel is the mean of the
    // input it covers, a partly covered input pixel weighted by its share.
    // Bilinear samples a few input pixels and aliases, and Simd's
    // SimdResizeMethodArea comes out darker the more it shrinks (about 2
    // levels at 1/16, 10 at 1/60), which makes copies of a picture at
    // different sizes differ. Byte channels, the same format in and out;
    // an input smaller than the output in either direction is enlarged
    // bilinearly.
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

    // The COLOR_IMAGE_SIZE square colour thumbnail, B, G, R bytes, whatever
    // the decoder's channel order, so every format compares alike.
    static void FillColor(const TView & view, TUInt8 * color)
    {
        const size_t n = COLOR_IMAGE_SIZE;
        if (view.format != TView::Bgra32 && view.format != TView::Rgba32 && view.format != TView::Rgb24 &&
            view.format != TView::Bgr24 && view.format != TView::Gray8)
        {
            memset(color, 0, COLOR_DATA_SIZE);
            return;
        }
        TView thumb(n, n, view.format, NULL);
        AreaResize(view, thumb);
        switch (view.format)
        {
        case TView::Bgra32:
            SimdBgraToBgr(thumb.data, n, n, thumb.stride, color, n*3);
            break;
        case TView::Rgba32:
            SimdBgraToRgb(thumb.data, n, n, thumb.stride, color, n*3); // swaps red and blue
            break;
        case TView::Rgb24:
            SimdBgrToRgb(thumb.data, n, n, thumb.stride, color, n*3); // swaps red and blue
            break;
        case TView::Bgr24:
            for (size_t y = 0; y < n; ++y)
                memcpy(color + y*n*3, thumb.data + y*thumb.stride, n*3);
            break;
        default:
            SimdGrayToBgr(thumb.data, n, n, thumb.stride, color, n*3);
            break;
        }
    }

    TDataCollector::TDataCollector(TEngine *pEngine)
        :m_pOptions(pEngine->Options()),
        m_pResult(pEngine->Result()),
        m_pStatus(pEngine->Status())
    {
        for(int size = INITIAL_REDUCED_IMAGE_SIZE; size > m_pOptions->advanced.reducedImageSize; size >>= 1)
			m_pGrayBuffers.push_back(new TView(size, size, size, TView::Gray8, NULL));
    }

    TDataCollector::~TDataCollector() 
    {
        for(size_t i = 0; i < m_pGrayBuffers.size(); ++i)
            delete m_pGrayBuffers[i];
    }
    
	// Собирание информации об изображение из переданной TImageData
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

        if(!pImageData->crc32c)
            SetCrc32c(pImageData);
        if(pImageData->PixelDataFillingNeed(m_pOptions))
            FillPixelData(pImageData);
        if(pImageData->DefectCheckingNeed(m_pOptions))
            CheckOnDefect(pImageData);
        if (m_pStatus != NULL && m_pStatus->Stopped())
            return;
		TDefectType defect = pImageData->GetDefect(m_pOptions);
        if(defect > AD_DEFECT_NONE)
            m_pResult->AddDefectImage(pImageData, defect);
        pImageData->FillOther(m_pOptions);
    }

	// Заполняем переданный TImageData из TImage хранящейся в глобальном хуке pImageData, создание уменьшенного изображения
    void TDataCollector::FillPixelData(TImageData* pImageData)
    {
        AD_FUNCTION_PERFORMANCE_TEST
        // A full-resolution gray copy is created below in addition to the
        // decoded source. Reject dimensions that would make either allocation
        // unreasonable, including extreme one-row panoramas.
        static const size_t MAX_COLLECT_IMAGE_BYTES = 256u * 1024u * 1024u;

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

        pImageData->blockiness = GetBlockiness(gray);
        TBlurringDetector blurringDetector;
        pImageData->blurring = blurringDetector.Detect(gray);
        pImageData->imageExif = image->ImageExif();

        AreaResize(gray, *m_pGrayBuffers.front());
        for (size_t i = 1; i < m_pGrayBuffers.size(); ++i)
            Simd::ReduceGray2x2(*m_pGrayBuffers[i - 1], *m_pGrayBuffers[i]);

        TPixelData& data = *pImageData->data;
        TView reducedView(data.side, data.side, data.side, TView::Gray8, data.main);
        ReduceGray2x2(*m_pGrayBuffers.back(), reducedView);
        data.pixelHash = GetPixelHash(*sourceView);
        FillColor(*sourceView, data.color);
        data.filled = true;
    }

    void TDataCollector::CheckOnDefect(TImageData* pImageData)
    {
        if(pImageData->type == AD_IMAGE_NONE || pImageData->hGlobal == NULL)
        {
            pImageData->height = 0;
            pImageData->width = 0;
            pImageData->type = AD_IMAGE_NONE;
            pImageData->defect = AD_DEFECT_UNKNOWN;
            return;
        }

        if(pImageData->type == AD_IMAGE_JPEG || pImageData->type == AD_IMAGE_JP2)
        {
            unsigned char *data = (unsigned char*)::GlobalLock(pImageData->hGlobal);
            if (data == NULL)
            {
                pImageData->height = 0;
                pImageData->width = 0;
                pImageData->type = AD_IMAGE_NONE;
                pImageData->defect = AD_DEFECT_UNKNOWN;
                return;
            }
            size_t size = pImageData->hGlobalSize;
            bool isJpegEndMarkerAbsent = true;
            for(size_t i = size; i > 1; i--)
            {
                if(data[i - 2] == JPEG_FILE_MARKER && data[i - 1] == JPEG_FILE_MARKER_END)
                {
                    isJpegEndMarkerAbsent = false;
                    break;
                }
            }
            ::GlobalUnlock(pImageData->hGlobal);
            if(isJpegEndMarkerAbsent)
            {
                pImageData->defect = AD_DEFECT_JPEG_END_MARKER_IS_ABSENT;
                return;
            }
        }

        pImageData->defect = AD_DEFECT_NONE;
    }
    
    void TDataCollector::SetCrc32c(TImageData* pImageData)
    {
        AD_FUNCTION_PERFORMANCE_TEST
        if(pImageData->hGlobal)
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
