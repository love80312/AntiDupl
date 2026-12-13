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
#include <math.h>
#include <cmath>
#include <climits>
#include <cstdlib>

#include "adEngine.h"
#include "adImageData.h"
#include "adOptions.h"
#include "adStatus.h"
#include "adResult.h"
#include "adResultStorage.h"
#include "adImageComparer.h"
#include "adImageDataStorage.h"
#include "adCandidateBucket.h"

namespace ad
{
    const unsigned char FRAME_MASK_INDEX = 0xFF;

    TImageComparer::TImageComparer(TEngine *pEngine)
        :m_pOptions(pEngine->Options()),
        m_pResult(pEngine->Result()),
        m_pTransformedImageData(NULL),
        m_pBuffer(NULL),
        m_pMask(NULL)
    {
        double thresholdPerPixel = Simd::Square(m_pOptions->compare.thresholdDifference * PIXEL_MAX_DIFFERENCE) /
            Simd::Square(double(DENOMINATOR));
        m_fastThreshold = int(ceil(FAST_DATA_SIZE * thresholdPerPixel));
        m_mainSize = Simd::Square(m_pOptions->advanced.reducedImageSize);

        if(m_pOptions->advanced.ignoreFrameWidth > 0)
        {
            int ignoreFrameWidth = m_pOptions->GetIgnoreWidthFrame();
            size_t effectiveMainSize = Simd::Square(m_pOptions->advanced.reducedImageSize - 2 * ignoreFrameWidth);
            m_mainThreshold = int(ceil(effectiveMainSize * thresholdPerPixel));
            m_maxDifference = int(Simd::Square(PIXEL_MAX_DIFFERENCE) * effectiveMainSize);
            m_pMask = (TUInt8*)SimdAllocate(m_mainSize, SimdAlignment());
            memset(m_pMask, 0, m_mainSize);
            for(int row = ignoreFrameWidth; row < m_pOptions->advanced.reducedImageSize - ignoreFrameWidth; ++row)
            {
                for(int col = ignoreFrameWidth; col < m_pOptions->advanced.reducedImageSize - ignoreFrameWidth; ++col)
                {
                    m_pMask[row * m_pOptions->advanced.reducedImageSize + col] = FRAME_MASK_INDEX;
                }
            }
        }
        else
        {
            m_mainThreshold = int(ceil(m_mainSize * thresholdPerPixel));
            m_maxDifference = int(Simd::Square(PIXEL_MAX_DIFFERENCE) * m_mainSize);
        }

        if(m_pOptions->compare.transformedImage == TRUE)
        {
            m_pTransformedImageData = new TImageData(m_pOptions->advanced.reducedImageSize);
            m_pBuffer = (TUInt8*)SimdAllocate(m_mainSize + FAST_DATA_SIZE, SimdAlignment());
        }
    }

    TImageComparer::~TImageComparer()
    {
        if(m_pOptions->advanced.ignoreFrameWidth > 0)
            SimdFree(m_pMask);

        if(m_pOptions->compare.transformedImage == TRUE)
        {
            delete m_pTransformedImageData;
            SimdFree(m_pBuffer);
        }
    }

    void TImageComparer::Accept(TImageDataPtr pImageData, bool add)
    {
        Compare(pImageData, pImageData, AD_TRANSFORM_TURN_0);
        if(m_pOptions->compare.transformedImage == TRUE)
        {
            *m_pTransformedImageData = *pImageData;
            for(int i_transform = AD_TRANSFORM_TURN_90; i_transform < AD_TRANSFORM_SIZE; i_transform++)
            {
                m_pTransformedImageData->Turn(m_pBuffer);
                if(i_transform == AD_TRANSFORM_MIRROR_TURN_0)
                    m_pTransformedImageData->Mirror(m_pBuffer);
                Compare(pImageData, m_pTransformedImageData, (adTransformType)i_transform);
            }
        }
        if(add)
            Add(pImageData);
    }

    void TImageComparer::CompareWithSet(const Set &set, TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        double difference;
        if(!pTransformed->valid)
        {
            for(TImageDataPtrList::const_iterator i = set.valid.begin(); i != set.valid.end(); ++i)
            {
                if(IsDuplPairAny(pTransformed, *i, &difference))
                    m_pResult->AddDuplImagePair(pOriginal, *i, difference, transform);
            }
        }
        for(TImageDataPtrList::const_iterator i = set.other.begin(); i != set.other.end(); ++i)
        {
            if(IsDuplPairAny(pTransformed, *i, &difference))
                m_pResult->AddDuplImagePair(pOriginal, *i, difference, transform);
        }
    }

    void TImageComparer::AddToSet(Set &set, TImageDataPtr pImageData)
    {
        if(pImageData->valid)
            set.valid.push_back(pImageData);
        else
            set.other.push_back(pImageData);
    }

    int TImageComparer::GetFastMeanIndex(TImageDataPtr pImageData)
    {
        return CandidateFastMeanIndex(pImageData->data->fast);
    }

    void TImageComparer::CompareWithFastMeanBuckets(const Sets &sets, int index, int radius,
        TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        const int first = std::max(0, index - radius);
        const int last = std::min(255, index + radius);
        for(int i = first; i <= last; ++i)
            CompareWithSet(sets[i], pOriginal, pTransformed, transform);
    }

    bool TImageComparer::IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        if(m_pOptions->compare.typeControl == TRUE && pFirst->type != pSecond->type)
            return false;

        if(m_pOptions->compare.sizeControl == TRUE &&
            (pFirst->height != pSecond->height || pFirst->width != pSecond->width))
            return false;

        if(m_pOptions->compare.ratioControl == TRUE &&
            Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
            return false;

        if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
            return false;

        if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
            return false;

        uint64_t fastDifference = 0;
        SimdSquaredDifferenceSum(pFirst->data->fast, FAST_DATA_SIZE, pSecond->data->fast, FAST_DATA_SIZE,
            FAST_DATA_SIZE, 1, &fastDifference);
        if(fastDifference > m_fastThreshold)
            return false;

        uint64_t mainDifference = 0;
        if(m_pOptions->advanced.ignoreFrameWidth > 0)
        {
            SimdSquaredDifferenceSumMasked(pFirst->data->main, m_mainSize, pSecond->data->main, m_mainSize,
                m_pMask, m_mainSize, FRAME_MASK_INDEX, m_mainSize, 1, &mainDifference);
        }
        else
        {
            SimdSquaredDifferenceSum(pFirst->data->main, m_mainSize, pSecond->data->main, m_mainSize,
                m_mainSize, 1, &mainDifference);
        }
        if(mainDifference > m_mainThreshold)
            return false;

        double difference = PixelDifference(pFirst, pSecond, sqrt(double(mainDifference) / m_maxDifference) * 100);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;
        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    bool TImageComparer::PassControls(TImageDataPtr pFirst, TImageDataPtr pSecond)
    {
        if(m_pOptions->compare.typeControl == TRUE && pFirst->type != pSecond->type)
            return false;
        if(m_pOptions->compare.sizeControl == TRUE &&
            (pFirst->height != pSecond->height || pFirst->width != pSecond->width))
            return false;
        if(m_pOptions->compare.ratioControl == TRUE &&
            Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
            return false;
        if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
            return false;
        if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
            return false;
        return true;
    }

    static int AbsInt(int value)
    {
        return value < 0 ? -value : value;
    }

    static uint64_t ShiftedSquaredDifference(const TUInt8 *pFirst, const TUInt8 *pSecond, size_t side,
        int dx, int dy, int x0, int y0, int width, int height)
    {
        uint64_t sum = 0, row = 0;
        for(int y = y0; y < y0 + height; ++y)
        {
            SimdSquaredDifferenceSum(pFirst + y * side + x0, side,
                pSecond + (y + dy) * side + x0 + dx, side, width, 1, &row);
            sum += row;
        }
        return sum;
    }

    bool TImageComparer::FindShift(TImageDataPtr pFirst, TImageDataPtr pSecond,
        int &dx, int &dy, int minimumOverlapPercent)
    {
        const size_t side = m_pOptions->advanced.reducedImageSize;
        const int maxShift = int(side) / 2;
        const int overlapPercent = std::max(50, std::min(100, minimumOverlapPercent));
        // The stricter Hybrid window is narrower, so a half-size coarse step
        // preserves the search cost while allowing small crop offsets to be
        // refined to single reduced-image pixels. Other comparers keep the
        // established stride unchanged.
        const int stride = overlapPercent > 50 ?
            std::max(1, int(side) / 16) : std::max(2, int(side) / 8);
        const uint64_t mainThreshold = uint64_t(SHIFT_COARSE_FACTOR) * m_mainThreshold;
        const uint64_t totalArea = uint64_t(side) * uint64_t(side);
        // Retain the original floor division for the default 50-percent path.
        // The stricter Hybrid path rounds up so it cannot slip below its limit.
        const uint64_t minArea = overlapPercent == 50 ? totalArea / 2 :
            (totalArea * uint64_t(overlapPercent) + 99u) / 100u;

        int bestDx = 0, bestDy = 0;
        uint64_t bestMain = uint64_t(-1);
        for(int pass = 0; pass < 2; ++pass)
        {
            const int centerDx = pass == 0 ? 0 : bestDx;
            const int centerDy = pass == 0 ? 0 : bestDy;
            const int border = pass == 0 ? maxShift : stride;
            const int step = pass == 0 ? stride : 1;
            uint64_t passBest = bestMain;
            int passDx = bestDx, passDy = bestDy;
            for(int sy = centerDy - border; sy <= centerDy + border; sy += step)
            {
                for(int sx = centerDx - border; sx <= centerDx + border; sx += step)
                {
                    if(sx == 0 && sy == 0)
                        continue;
                    if(AbsInt(sx) > maxShift || AbsInt(sy) > maxShift)
                        continue;
                    int x0 = std::max(0, -sx);
                    int y0 = std::max(0, -sy);
                    int width = int(side) - AbsInt(sx);
                    int height = int(side) - AbsInt(sy);
                    if(uint64_t(width) * uint64_t(height) < minArea)
                        continue;
                    uint64_t difference = ShiftedSquaredDifference(
                        pFirst->data->main, pSecond->data->main, side, sx, sy, x0, y0, width, height);
                    if(difference * size_t(side) * size_t(side) > mainThreshold * size_t(width) * size_t(height))
                        continue;
                    if(difference < passBest)
                    {
                        passBest = difference;
                        passDx = sx;
                        passDy = sy;
                    }
                }
            }
            if(passBest == uint64_t(-1))
                return false;
            bestMain = passBest;
            bestDx = passDx;
            bestDy = passDy;
        }

        dx = bestDx;
        dy = bestDy;
        return true;
    }

    bool TImageComparer::ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        int dx, dy;
        if(!FindShift(pFirst, pSecond, dx, dy))
            return false;

        const size_t side = m_pOptions->advanced.reducedImageSize;
        int frame = m_pOptions->GetIgnoreWidthFrame();
        int x0 = std::max(frame, frame - dx);
        int y0 = std::max(frame, frame - dy);
        int x1 = std::min(int(side) - frame, int(side) - frame - dx);
        int y1 = std::min(int(side) - frame, int(side) - frame - dy);
        int width = x1 - x0, height = y1 - y0;
        if(width <= 0 || height <= 0)
            return false;

        uint64_t sum = 0, row = 0;
        for(int y = y0; y < y0 + height; ++y)
        {
            SimdSquaredDifferenceSum(pFirst->data->main + y * side + x0, side,
                pSecond->data->main + (y + dy) * side + x0 + dx, side, width, 1, &row);
            sum += row;
        }

        const int alphaDx = CandidateScaleShiftToThumbnail(dx, COLOR_IMAGE_SIZE, side);
        const int alphaDy = CandidateScaleShiftToThumbnail(dy, COLOR_IMAGE_SIZE, side);
        double difference = PixelDifference(pFirst, pSecond,
            sqrt(double(sum) / (Simd::Square(PIXEL_MAX_DIFFERENCE) * double(width) * double(height))) * 100,
            alphaDx, alphaDy);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;
        *pDifference = difference;
        return true;
    }

    bool TImageComparer::IsDuplPairAny(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        if(m_pOptions->compare.compareSameFileName == TRUE &&
            !TPath::EqualByNameWithExtension(pFirst->path, pSecond->path))
            return false;

        bool matched = IsDuplPair(pFirst, pSecond, pDifference);
        if(m_pOptions->compare.shiftedImage == TRUE &&
            m_pOptions->compare.checkOnEquality == TRUE &&
            PassControls(pFirst, pSecond))
        {
            double shiftedDifference;
            if(ShiftedDifference(pFirst, pSecond, &shiftedDifference))
            {
                if(pFirst->crc32c != pSecond->crc32c)
                    shiftedDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
                if(!matched || shiftedDifference < *pDifference)
                {
                    *pDifference = shiftedDifference;
                    matched = true;
                }
            }
        }
        return matched;
    }

    // The alpha metric is computed over aligned 4x4 thumbnail blocks. For
    // shifted comparisons, only complete blocks inside the overlap are used;
    // edge fragments are deliberately excluded to avoid treating translation
    // padding as transparency changes.
    static double CalculateAlphaDifference(TImageDataPtr pFirst, TImageDataPtr pSecond,
        TOptions *options, int shiftX, int shiftY)
    {
        // Opaque pairs have no alpha-shape difference to measure. This guard
        // avoids scanning all 64x64 alpha samples for the overwhelmingly common
        // opaque-image case, while retaining the full metric when either image
        // contains meaningful transparency.
        if (!pFirst->data->hasTransparency && !pSecond->data->hasTransparency)
            return 0.0;

        const size_t n = COLOR_IMAGE_SIZE;
        const size_t block = COLOR_BLOCK_SIZE;
        const size_t blockCount = n / block;
        const int framePixels = int(std::ceil(n * options->advanced.ignoreFrameWidth / double(DENOMINATOR)));
        const int frameBlocks = (framePixels + int(block) - 1) / int(block);
        if (frameBlocks < 0 || size_t(frameBlocks) * 2 >= blockCount)
            return 100.0;
        const int overlapLeft = std::max(framePixels, framePixels - shiftX);
        const int overlapTop = std::max(framePixels, framePixels - shiftY);
        const int overlapRight = std::min(int(n) - framePixels, int(n) - framePixels - shiftX);
        const int overlapBottom = std::min(int(n) - framePixels, int(n) - framePixels - shiftY);
        if(overlapRight <= overlapLeft || overlapBottom <= overlapTop)
            return 100.0;

        uint64_t worst = 0;
        bool comparedBlock = false;
        const TUInt8 *a = pFirst->data->alpha;
        const TUInt8 *b = pSecond->data->alpha;
        for(size_t by = frameBlocks; by < blockCount - frameBlocks; ++by)
        {
            const int y0 = int(by * block);
            const int y1 = y0 + int(block);
            if(y0 < overlapTop || y1 > overlapBottom)
                continue;
            for(size_t bx = frameBlocks; bx < blockCount - frameBlocks; ++bx)
            {
                const int x0 = int(bx * block);
                const int x1 = x0 + int(block);
                if(x0 < overlapLeft || x1 > overlapRight)
                    continue;

                uint64_t sum = 0;
                for(int y = y0; y < y1; ++y)
                {
                    for(int x = x0; x < x1; ++x)
                    {
                        const int d = int(a[size_t(y) * n + size_t(x)]) -
                            int(b[size_t(y + shiftY) * n + size_t(x + shiftX)]);
                        sum += uint64_t(d * d);
                    }
                }
                worst = std::max(worst, sum);
                comparedBlock = true;
            }
        }
        if (!comparedBlock)
            return 100.0;
        return sqrt(double(worst) / double(block * block)) * DENOMINATOR / PIXEL_MAX_DIFFERENCE;
    }

    double TImageComparer::PixelDifference(TImageDataPtr pFirst, TImageDataPtr pSecond,
        double metric, int alphaShiftX, int alphaShiftY)
    {
        if(pFirst->data->pixelHash != 0 && pFirst->data->pixelHash == pSecond->data->pixelHash &&
            pFirst->width == pSecond->width && pFirst->height == pSecond->height)
            return 0;
        const double alphaDifference = CalculateAlphaDifference(
            pFirst, pSecond, m_pOptions, alphaShiftX, alphaShiftY);
        return std::max(std::max(metric, alphaDifference), MIN_DIFFERENCE_OF_DIFFERENT_PIXELS);
    }

    TImageComparer_0D::TImageComparer_0D(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        m_sets.resize(1);
    }

    void TImageComparer_0D::Add(TImageDataPtr pImageData)
    {
        AddToSet(m_sets[0], pImageData);
    }

    void TImageComparer_0D::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        CompareWithSet(m_sets[0], pOriginal, pTransformed, transform);
    }

    TImageComparer_1D::TImageComparer_1D(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        m_sets.resize(RANGE);
        m_halfCompareRange = (int)ceil(0.5 + double(RANGE) * m_pOptions->compare.thresholdDifference / DENOMINATOR);
    }

    void TImageComparer_1D::Add(TImageDataPtr pImageData)
    {
        AddToSet(m_sets[GetIndex(pImageData)], pImageData);
    }

    void TImageComparer_1D::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        int index = GetIndex(pTransformed);
        for(int i = std::max(0, index - m_halfCompareRange), end = std::min(index + m_halfCompareRange, RANGE); i < end; ++i)
            CompareWithSet(m_sets[i], pOriginal, pTransformed, transform);
    }

    int TImageComparer_1D::GetIndex(TImageDataPtr pImageData)
    {
        return GetFastMeanIndex(pImageData);
    }

    TImageComparer_3D::TImageComparer_3D(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        const int MAX_RANGES[] = {48, 48, 48, 48, 48, 48, 40, 32, 28, 24, 24};
        m_maxRange = MAX_RANGES[TUInt32(m_pOptions->compare.thresholdDifference) / D3_MAX_RANGES_STEP];

        m_shift.s = 0;
        m_shift.x = m_maxRange >> 2;
        m_shift.y = m_maxRange >> 2;

        m_range.s = m_maxRange;
        m_range.x = m_maxRange >> 1;
        m_range.y = m_maxRange >> 1;

        m_stride.s = m_range.x * m_range.y;
        m_stride.x = m_range.y;
        m_stride.y = 1;

        m_sets.resize(m_range.s * m_range.x * m_range.y);
        m_halfCompareRange = (int)ceil(0.5 + double(m_maxRange) * m_pOptions->compare.thresholdDifference / DENOMINATOR);
    }

    void TImageComparer_3D::Add(TImageDataPtr pImageData)
    {
        TIndex i;
        GetIndex(pImageData, i);
        AddToSet(m_sets[i.s * m_stride.s + i.x * m_stride.x + i.y * m_stride.y], pImageData);
    }

    void TImageComparer_3D::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        TIndex i, lo, hi;
        GetIndex(pTransformed, i);

        lo.s = std::max(0, i.s - m_halfCompareRange) * m_stride.s;
        lo.x = std::max(0, i.x - m_halfCompareRange) * m_stride.x;
        lo.y = std::max(0, i.y - m_halfCompareRange) * m_stride.y;

        hi.s = std::min(m_range.s, i.s + m_halfCompareRange) * m_stride.s;
        hi.x = std::min(m_range.x, i.x + m_halfCompareRange) * m_stride.x;
        hi.y = std::min(m_range.y, i.y + m_halfCompareRange) * m_stride.y;

        for(int s = lo.s; s < hi.s; s += m_stride.s)
        {
            for(int x = lo.x; x < hi.x; x += m_stride.x)
            {
                for(int y = lo.y; y < hi.y; y += m_stride.y)
                    CompareWithSet(m_sets[s + x + y], pOriginal, pTransformed, transform);
            }
        }
    }

    void TImageComparer_3D::GetIndex(TImageDataPtr pImageData, TIndex& index)
    {
        unsigned char *p = pImageData->data->fast;
        int s[2][2];
        s[0][0] = p[0x0] + p[0x1] + p[0x4] + p[0x5];
        s[0][1] = p[0x2] + p[0x3] + p[0x6] + p[0x7];
        s[1][0] = p[0x8] + p[0x9] + p[0xC] + p[0xD];
        s[1][1] = p[0xA] + p[0xB] + p[0xE] + p[0xF];

        index.s = (s[0][0] + s[0][1] + s[1][0] + s[1][1]) * m_maxRange >> 12;
        index.x = (s[0][0] - s[0][1] + s[1][0] - s[1][1] + 0x7FF) * m_maxRange >> 12;
        index.y = (s[0][0] + s[0][1] - s[1][0] - s[1][1] + 0x7FF) * m_maxRange >> 12;

        index.s = std::max(0, std::min(m_range.s - 1, index.s - m_shift.s));
        index.x = std::max(0, std::min(m_range.x - 1, index.x - m_shift.x));
        index.y = std::max(0, std::min(m_range.y - 1, index.y - m_shift.y));
    }

    TImageComparer_SSIM::TImageComparer_SSIM(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        C1 = pow(0.01 * PIXEL_MAX_DIFFERENCE, 2);
        C2 = pow(0.03 * PIXEL_MAX_DIFFERENCE, 2);

        const size_t side = m_pOptions->advanced.reducedImageSize;
        m_meanSearchRadius = CandidateSsimMeanSearchRadius(side,
            m_pOptions->compare.thresholdDifference,
            m_pOptions->advanced.ignoreFrameWidth,
            m_pOptions->compare.shiftedImage == TRUE);
        m_sets.resize(256);
    }

    void TImageComparer_SSIM::Add(TImageDataPtr pImageData)
    {
        AddToSet(m_sets[GetFastMeanIndex(pImageData)], pImageData);
    }

    void TImageComparer_SSIM::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        CompareWithFastMeanBuckets(m_sets, GetFastMeanIndex(pTransformed), m_meanSearchRadius,
            pOriginal, pTransformed, transform);
    }

    bool TImageComparer_SSIM::IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        if(m_pOptions->compare.typeControl == TRUE && pFirst->type != pSecond->type)
            return false;
        if(m_pOptions->compare.sizeControl == TRUE &&
            (pFirst->height != pSecond->height || pFirst->width != pSecond->width))
            return false;
        if(m_pOptions->compare.ratioControl == TRUE &&
            Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
            return false;
        if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
            return false;
        if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
            return false;

        const size_t side = pFirst->data->side;
        double difference;
        const int frame = m_pOptions->GetIgnoreWidthFrame();
        if (frame <= 0)
        {
            // Preserve the existing whole-image SSIM calculation exactly when
            // no frame is excluded.
            uint64_t correlationSum = 0;
            SimdCorrelationSum(pFirst->data->main, side, pSecond->data->main,
                side, side, side, &correlationSum);

            if(correlationSum == pFirst->data->sumSquare && correlationSum == pSecond->data->sumSquare)
                difference = 0;
            else
            {
                const double n = double(pFirst->data->size);
                const double average1 = double(pFirst->data->sum) / n;
                const double average2 = double(pSecond->data->sum) / n;
                const double variance1 = double(pFirst->data->sumSquare) / n - average1 * average1;
                const double variance2 = double(pSecond->data->sumSquare) / n - average2 * average2;
                const double covariance = double(correlationSum) / n - average1 * average2;
                const double ssim = (2 * average1 * average2 + C1) * (2 * covariance + C2) /
                    ((average1 * average1 + average2 * average2 + C1) * (variance1 + variance2 + C2));
                difference = 100 * (1 - ssim);
                if(difference < 0)
                    difference = 0;
            }
        }
        else
        {
            // Ignore-frame mode must exclude the same border from the SSIM
            // statistics as the other pixel comparers. This is especially
            // important for alpha-composited thumbnails: transparent pixels
            // that become white in the excluded border must not change SSIM.
            if (size_t(frame) * 2 >= side)
                return false;

            const size_t begin = static_cast<size_t>(frame);
            const size_t innerSide = side - begin * 2;
            uint64_t sum1 = 0, sum2 = 0, squareSum1 = 0, squareSum2 = 0;
            uint64_t correlationSum = 0, row = 0;
            for (size_t y = begin; y < side - begin; ++y)
            {
                const TUInt8 *row1 = pFirst->data->main + y * side + begin;
                const TUInt8 *row2 = pSecond->data->main + y * side + begin;
                SimdValueSum(row1, side, innerSide, 1, &row); sum1 += row;
                SimdValueSum(row2, side, innerSide, 1, &row); sum2 += row;
                SimdSquareSum(row1, side, innerSide, 1, &row); squareSum1 += row;
                SimdSquareSum(row2, side, innerSide, 1, &row); squareSum2 += row;
                SimdCorrelationSum(row1, side, row2, side, innerSide, 1, &row);
                correlationSum += row;
            }

            const double n = double(innerSide) * double(innerSide);
            const double average1 = double(sum1) / n;
            const double average2 = double(sum2) / n;
            const double variance1 = (std::max)(0.0, double(squareSum1) / n - average1 * average1);
            const double variance2 = (std::max)(0.0, double(squareSum2) / n - average2 * average2);
            const double covariance = double(correlationSum) / n - average1 * average2;
            const double ssim = (2 * average1 * average2 + C1) * (2 * covariance + C2) /
                ((average1 * average1 + average2 * average2 + C1) * (variance1 + variance2 + C2));
            difference = 100 * (1 - ssim);
            if (difference < 0)
                difference = 0;
        }
        difference = PixelDifference(pFirst, pSecond, difference);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;

        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    bool TImageComparer_SSIM::ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        int dx, dy;
        if(!FindShift(pFirst, pSecond, dx, dy))
            return false;

        const size_t side = m_pOptions->advanced.reducedImageSize;
        int frame = m_pOptions->GetIgnoreWidthFrame();
        int x0 = std::max(frame, frame - dx);
        int y0 = std::max(frame, frame - dy);
        int x1 = std::min(int(side) - frame, int(side) - frame - dx);
        int y1 = std::min(int(side) - frame, int(side) - frame - dy);
        int width = x1 - x0, height = y1 - y0;
        if(width <= 0 || height <= 0)
            return false;
        float area = float(width * height);

        uint64_t sum1 = 0, sum2 = 0, squareSum1 = 0, squareSum2 = 0, correlationSum = 0, row = 0;
        for(int y = y0; y < y1; ++y)
        {
            const TUInt8 *pRow1 = pFirst->data->main + y * side + x0;
            const TUInt8 *pRow2 = pSecond->data->main + (y + dy) * side + x0 + dx;
            SimdValueSum(pRow1, side, width, 1, &row); sum1 += row;
            SimdValueSum(pRow2, side, width, 1, &row); sum2 += row;
            SimdSquareSum(pRow1, side, width, 1, &row); squareSum1 += row;
            SimdSquareSum(pRow2, side, width, 1, &row); squareSum2 += row;
            SimdCorrelationSum(pRow1, side, pRow2, side, width, 1, &row); correlationSum += row;
        }

        float average1 = float(sum1) / area;
        float average2 = float(sum2) / area;
        float varianceSquare1 = fabs(float(squareSum1) / area - average1 * average1);
        float varianceSquare2 = fabs(float(squareSum2) / area - average2 * average2);
        float sigmaOfBoth = float(correlationSum) / area - average1 * average2;

        double res = (2 * average1 * average2 + C1) * (2 * sigmaOfBoth + C2) /
            ((average1 * average1 + average2 * average2 + C1) * (varianceSquare1 + varianceSquare2 + C2));
        if(res > 2 || res < -2)
            return false;

        double difference = 100 - double(res) * 100;
        if(difference < 0)
            difference = 0;
        const int alphaDx = CandidateScaleShiftToThumbnail(dx, COLOR_IMAGE_SIZE, side);
        const int alphaDy = CandidateScaleShiftToThumbnail(dy, COLOR_IMAGE_SIZE, side);
        difference = PixelDifference(pFirst, pSecond, difference, alphaDx, alphaDy);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;

        *pDifference = difference;
        return true;
    }

    TImageComparer_LocalColor::TImageComparer_LocalColor(TEngine *pEngine)
        :TImageComparer(pEngine)
    {
        const double threshold = m_pOptions->compare.thresholdDifference * double(PIXEL_MAX_DIFFERENCE) / DENOMINATOR;
        m_blockThreshold = uint64_t(floor(COLOR_BLOCK_SIZE * COLOR_BLOCK_SIZE * 3 * threshold * threshold));
        m_fastCellThreshold = m_pOptions->advanced.ignoreFrameWidth > 0 ? INT_MAX :
            CandidateFastCellThreshold(m_pOptions->compare.thresholdDifference);
        const size_t framePixels = (size_t)ceil(COLOR_IMAGE_SIZE * m_pOptions->advanced.ignoreFrameWidth / double(DENOMINATOR));
        m_frameBlocks = (framePixels + COLOR_BLOCK_SIZE - 1) / COLOR_BLOCK_SIZE;
        m_meanSearchRadius = CandidateLocalColorMeanSearchRadius(
            m_pOptions->advanced.reducedImageSize,
            m_pOptions->advanced.ignoreFrameWidth, m_fastCellThreshold);
        m_sets.resize(256);
    }

    void TImageComparer_LocalColor::Add(TImageDataPtr pImageData)
    {
        AddToSet(m_sets[GetFastMeanIndex(pImageData)], pImageData);
    }

    void TImageComparer_LocalColor::Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform)
    {
        CompareWithFastMeanBuckets(m_sets, GetFastMeanIndex(pTransformed), m_meanSearchRadius,
            pOriginal, pTransformed, transform);
    }

    bool TImageComparer_LocalColor::ShiftedDifference(TImageDataPtr, TImageDataPtr, double *)
    {
        return false;
    }

    bool TImageComparer_LocalColor::IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
    {
        if(m_pOptions->compare.typeControl == TRUE && pFirst->type != pSecond->type)
            return false;
        if(m_pOptions->compare.sizeControl == TRUE &&
            (pFirst->height != pSecond->height || pFirst->width != pSecond->width))
            return false;
        if(m_pOptions->compare.ratioControl == TRUE &&
            Simd::Square(pFirst->ratio - pSecond->ratio) > Simd::Square(RATIO_THRESHOLD_DIFFERENCE))
            return false;
        if(m_pOptions->compare.compareInsideOneFolder == FALSE && TPath::EqualByDirectory(pFirst->path, pSecond->path))
            return false;
        if(m_pOptions->compare.compareInsideOneSearchPath == FALSE && pFirst->index == pSecond->index)
            return false;

        for(size_t i = 0; i < FAST_DATA_SIZE; ++i)
        {
            if(abs(int(pFirst->data->fast[i]) - int(pSecond->data->fast[i])) > m_fastCellThreshold)
                return false;
        }

        const size_t blocks = COLOR_IMAGE_SIZE / COLOR_BLOCK_SIZE;
        const size_t stride = COLOR_IMAGE_SIZE * 3;
        const size_t blockWidth = COLOR_BLOCK_SIZE * 3;
        uint64_t worst = 0;
        for(size_t by = m_frameBlocks; by < blocks - m_frameBlocks; ++by)
        {
            for(size_t bx = m_frameBlocks; bx < blocks - m_frameBlocks; ++bx)
            {
                uint64_t sum = 0;
                for(size_t y = by * COLOR_BLOCK_SIZE; y < (by + 1) * COLOR_BLOCK_SIZE; ++y)
                {
                    const TUInt8 *a = pFirst->data->color + y * stride + bx * blockWidth;
                    const TUInt8 *b = pSecond->data->color + y * stride + bx * blockWidth;
                    for(size_t i = 0; i < blockWidth; ++i)
                    {
                        const int d = int(a[i]) - int(b[i]);
                        sum += uint64_t(d * d);
                    }
                }
                if(sum > m_blockThreshold)
                    return false;
                worst = std::max(worst, sum);
            }
        }

        const double rms = sqrt(double(worst) / (COLOR_BLOCK_SIZE * COLOR_BLOCK_SIZE * 3));
        double difference = PixelDifference(pFirst, pSecond, rms * DENOMINATOR / PIXEL_MAX_DIFFERENCE);
        if(difference > m_pOptions->compare.thresholdDifference)
            return false;

        *pDifference = difference;
        if(pFirst->crc32c != pSecond->crc32c)
            *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
        return true;
    }

    static double CalculateSsimRegionDifference(TImageDataPtr pFirst, TImageDataPtr pSecond,
        int x0, int y0, int width, int height, int secondOffsetX = 0, int secondOffsetY = 0)
    {
        if(width <= 0 || height <= 0)
            return 100.0;

        const size_t stride = pFirst->data->side;
        const double area = double(width) * height;
        uint64_t sum1 = 0, sum2 = 0, squareSum1 = 0, squareSum2 = 0, correlationSum = 0, row = 0;
        for(int y = y0; y < y0 + height; ++y)
        {
            const TUInt8 *pRow1 = pFirst->data->main + size_t(y) * stride + x0;
            const TUInt8 *pRow2 = pSecond->data->main + size_t(y + secondOffsetY) * stride + x0 + secondOffsetX;
            SimdValueSum(pRow1, stride, width, 1, &row); sum1 += row;
            SimdValueSum(pRow2, stride, width, 1, &row); sum2 += row;
            SimdSquareSum(pRow1, stride, width, 1, &row); squareSum1 += row;
            SimdSquareSum(pRow2, stride, width, 1, &row); squareSum2 += row;
            SimdCorrelationSum(pRow1, stride, pRow2, stride, width, 1, &row); correlationSum += row;
        }

        if(correlationSum == squareSum1 && correlationSum == squareSum2)
            return 0.0;

        const double average1 = double(sum1) / area;
        const double average2 = double(sum2) / area;
        const double variance1 = std::max(0.0, double(squareSum1) / area - average1 * average1);
        const double variance2 = std::max(0.0, double(squareSum2) / area - average2 * average2);
        const double covariance = double(correlationSum) / area - average1 * average2;
        const double c1 = pow(0.01 * PIXEL_MAX_DIFFERENCE, 2);
        const double c2 = pow(0.03 * PIXEL_MAX_DIFFERENCE, 2);
        const double denominator = (average1 * average1 + average2 * average2 + c1) *
            (variance1 + variance2 + c2);
        if(denominator <= 0.0)
            return 100.0;

        const double ssim = (2 * average1 * average2 + c1) * (2 * covariance + c2) / denominator;
        return std::max(0.0, 100.0 * (1.0 - ssim));
    }

    static double CalculateBlockSsimDifference(TImageDataPtr pFirst, TImageDataPtr pSecond,
        int x0, int y0, int width, int height, int secondOffsetX = 0, int secondOffsetY = 0)
    {
        double weightedDifference = 0.0;
        double totalArea = 0.0;
        double worstDifference = 0.0;
        for(int by = 0; by < 4; ++by)
        {
            const int top = y0 + height * by / 4;
            const int bottom = y0 + height * (by + 1) / 4;
            for(int bx = 0; bx < 4; ++bx)
            {
                const int left = x0 + width * bx / 4;
                const int right = x0 + width * (bx + 1) / 4;
                const int blockWidth = right - left;
                const int blockHeight = bottom - top;
                if(blockWidth <= 0 || blockHeight <= 0)
                    continue;
                const double blockArea = double(blockWidth) * blockHeight;
                const double difference = CalculateSsimRegionDifference(
                    pFirst, pSecond, left, top, blockWidth, blockHeight, secondOffsetX, secondOffsetY);
                weightedDifference += difference * blockArea;
                totalArea += blockArea;
                worstDifference = std::max(worstDifference, difference);
            }
        }
        if(totalArea <= 0.0)
            return 100.0;
        return 0.8 * (weightedDifference / totalArea) + 0.2 * worstDifference;
    }

    class TImageComparer_BlockSSIM : public TImageComparer_SSIM
    {
    public:
        TImageComparer_BlockSSIM(TEngine *pEngine) : TImageComparer_SSIM(pEngine)
        {
            // Block SSIM permits a large luminance change inside one small
            // region; a global-mean bucket is not a necessary condition.
            m_meanSearchRadius = 255;
        }

    protected:
        virtual bool IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
        {
            if(!PassControls(pFirst, pSecond))
                return false;
            const int side = int(pFirst->data->side);
            const int frame = m_pOptions->GetIgnoreWidthFrame();
            if (frame > 0 && size_t(frame) * 2 >= size_t(side))
                return false;
            const int innerSide = frame > 0 ? side - frame * 2 : side;
            double difference = CalculateBlockSsimDifference(
                pFirst, pSecond, frame, frame, innerSide, innerSide);
            difference = PixelDifference(pFirst, pSecond, difference);
            if(difference > m_pOptions->compare.thresholdDifference)
                return false;
            *pDifference = difference;
            if(pFirst->crc32c != pSecond->crc32c)
                *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
            return true;
        }

        virtual bool ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
        {
            int dx, dy;
            if(!FindShift(pFirst, pSecond, dx, dy))
                return false;
            const int side = int(m_pOptions->advanced.reducedImageSize);
            const int frame = m_pOptions->GetIgnoreWidthFrame();
            const int x0 = std::max(frame, frame - dx);
            const int y0 = std::max(frame, frame - dy);
            const int x1 = std::min(side - frame, side - frame - dx);
            const int y1 = std::min(side - frame, side - frame - dy);
            const int width = x1 - x0;
            const int height = y1 - y0;
            if(width <= 0 || height <= 0)
                return false;
            double difference = CalculateBlockSsimDifference(pFirst, pSecond, x0, y0, width, height, dx, dy);
            const int alphaDx = CandidateScaleShiftToThumbnail(dx, COLOR_IMAGE_SIZE, side);
            const int alphaDy = CandidateScaleShiftToThumbnail(dy, COLOR_IMAGE_SIZE, side);
            difference = PixelDifference(pFirst, pSecond, difference, alphaDx, alphaDy);
            if(difference > m_pOptions->compare.thresholdDifference)
                return false;
            *pDifference = difference;
            return true;
        }
    };

    class TImageComparer_Hybrid : public TImageComparer_SSIM
    {
    public:
        TImageComparer_Hybrid(TEngine *pEngine) : TImageComparer_SSIM(pEngine)
        {
            const double threshold = m_pOptions->compare.thresholdDifference *
                double(PIXEL_MAX_DIFFERENCE) / DENOMINATOR;
            m_blockThreshold = uint64_t(floor(COLOR_BLOCK_SIZE * COLOR_BLOCK_SIZE * 3 * threshold * threshold));
            m_fastCellThreshold = m_pOptions->advanced.ignoreFrameWidth > 0 ? INT_MAX :
                CandidateFastCellThreshold(m_pOptions->compare.thresholdDifference);
            const size_t framePixels = (size_t)ceil(COLOR_IMAGE_SIZE *
                m_pOptions->advanced.ignoreFrameWidth / double(DENOMINATOR));
            m_frameBlocks = (framePixels + COLOR_BLOCK_SIZE - 1) / COLOR_BLOCK_SIZE;

            // Keep the production radius tied to the tested shared helper.
            m_meanSearchRadius = CandidateHybridMeanSearchRadius(
                m_pOptions->advanced.reducedImageSize,
                m_pOptions->advanced.ignoreFrameWidth,
                m_meanSearchRadius, m_fastCellThreshold);
        }

    protected:
        virtual bool IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
        {
            if(!PassControls(pFirst, pSecond))
                return false;

            const int side = int(pFirst->data->side);
            const int frame = m_pOptions->GetIgnoreWidthFrame();
            if (frame < 0 || size_t(frame) * 2 >= size_t(side))
                return false;
            const int innerSide = frame > 0 ? side - frame * 2 : side;
            double grayDifference = PixelDifference(pFirst, pSecond,
                CalculateSsimRegionDifference(pFirst, pSecond,
                    frame, frame, innerSide, innerSide));
            if(grayDifference > m_pOptions->compare.thresholdDifference)
                return false;

            for(size_t i = 0; i < FAST_DATA_SIZE; ++i)
            {
                if(abs(int(pFirst->data->fast[i]) - int(pSecond->data->fast[i])) > m_fastCellThreshold)
                    return false;
            }

            const size_t blocks = COLOR_IMAGE_SIZE / COLOR_BLOCK_SIZE;
            const size_t stride = COLOR_IMAGE_SIZE * 3;
            const size_t blockWidth = COLOR_BLOCK_SIZE * 3;
            uint64_t worst = 0;
            for(size_t by = m_frameBlocks; by < blocks - m_frameBlocks; ++by)
            {
                for(size_t bx = m_frameBlocks; bx < blocks - m_frameBlocks; ++bx)
                {
                    uint64_t sum = 0;
                    for(size_t y = by * COLOR_BLOCK_SIZE; y < (by + 1) * COLOR_BLOCK_SIZE; ++y)
                    {
                        const TUInt8 *a = pFirst->data->color + y * stride + bx * blockWidth;
                        const TUInt8 *b = pSecond->data->color + y * stride + bx * blockWidth;
                        for(size_t i = 0; i < blockWidth; ++i)
                        {
                            const int d = int(a[i]) - int(b[i]);
                            sum += uint64_t(d * d);
                        }
                    }
                    if(sum > m_blockThreshold)
                        return false;
                    worst = std::max(worst, sum);
                }
            }

            const double rms = sqrt(double(worst) / (COLOR_BLOCK_SIZE * COLOR_BLOCK_SIZE * 3));
            const double colorDifference = PixelDifference(pFirst, pSecond,
                rms * DENOMINATOR / PIXEL_MAX_DIFFERENCE);
            const double difference = std::max(grayDifference, colorDifference);
            if(difference > m_pOptions->compare.thresholdDifference)
                return false;
            *pDifference = difference;
            if(pFirst->crc32c != pSecond->crc32c)
                *pDifference += ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;
            return true;
        }

        virtual bool ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference)
        {
            int dx, dy;
            // Hybrid is deliberately stricter than the legacy shifted SSIM
            // path. Require at least 80 percent image overlap before the
            // candidate can be considered; the grayscale search is only a
            // locator, never the final acceptance metric.
            if(!FindShift(pFirst, pSecond, dx, dy, 80))
                return false;

            const int side = int(m_pOptions->advanced.reducedImageSize);
            const int frame = m_pOptions->GetIgnoreWidthFrame();
            if(frame < 0 || size_t(frame) * 2 >= size_t(side))
                return false;
            const int x0 = std::max(frame, frame - dx);
            const int y0 = std::max(frame, frame - dy);
            const int x1 = std::min(side - frame, side - frame - dx);
            const int y1 = std::min(side - frame, side - frame - dy);
            const int width = x1 - x0;
            const int height = y1 - y0;
            if(width <= 0 || height <= 0)
                return false;

            // Re-evaluate structure over the aligned overlap, not the full
            // thumbnail. This result is still provisional until every
            // surviving color block and the aligned alpha plane are checked.
            const double grayDifference = CalculateSsimRegionDifference(
                pFirst, pSecond, x0, y0, width, height, dx, dy);
            if(grayDifference > m_pOptions->compare.thresholdDifference)
                return false;

            const int colorDx = CandidateScaleShiftToThumbnail(
                dx, COLOR_IMAGE_SIZE, m_pOptions->advanced.reducedImageSize);
            const int colorDy = CandidateScaleShiftToThumbnail(
                dy, COLOR_IMAGE_SIZE, m_pOptions->advanced.reducedImageSize);
            const int colorSide = int(COLOR_IMAGE_SIZE);
            const int block = int(COLOR_BLOCK_SIZE);
            const int framePixels = int(std::ceil(COLOR_IMAGE_SIZE *
                m_pOptions->advanced.ignoreFrameWidth / double(DENOMINATOR)));
            if(framePixels < 0 || framePixels * 2 >= colorSide)
                return false;
            const int overlapLeft = std::max(framePixels, framePixels - colorDx);
            const int overlapTop = std::max(framePixels, framePixels - colorDy);
            const int overlapRight = std::min(colorSide - framePixels, colorSide - framePixels - colorDx);
            const int overlapBottom = std::min(colorSide - framePixels, colorSide - framePixels - colorDy);
            if(overlapRight <= overlapLeft || overlapBottom <= overlapTop)
                return false;

            // Tile the entire common region, including partial blocks along
            // the overlap boundary. Omitting those edge pixels could hide a
            // narrow content change exactly where a crop begins.
            const size_t colorStride = COLOR_IMAGE_SIZE * 3;
            const int blockPixelCount = block * block;
            uint64_t worstColorBlock = 0;
            size_t comparedBlocks = 0;

            for(int y = overlapTop; y < overlapBottom; y += block)
            {
                const int currentHeight = std::min(block, overlapBottom - y);
                const int secondY = y + colorDy;
                for(int x = overlapLeft; x < overlapRight; x += block)
                {
                    const int currentWidth = std::min(block, overlapRight - x);
                    const int secondX = x + colorDx;
                    const int currentPixels = currentWidth * currentHeight;
                    const uint64_t blockThreshold =
                        (m_blockThreshold * uint64_t(currentPixels) + uint64_t(blockPixelCount - 1)) /
                        uint64_t(blockPixelCount);
                    uint64_t sum = 0;
                    for(int row = 0; row < currentHeight; ++row)
                    {
                        const TUInt8 *firstRow = pFirst->data->color +
                            size_t(y + row) * colorStride + size_t(x) * 3;
                        const TUInt8 *secondRow = pSecond->data->color +
                            size_t(secondY + row) * colorStride + size_t(secondX) * 3;
                        for(int channel = 0; channel < currentWidth * 3; ++channel)
                        {
                            const int delta = int(firstRow[channel]) - int(secondRow[channel]);
                            sum += uint64_t(delta * delta);
                        }
                    }
                    if(sum > blockThreshold)
                        return false;
                    worstColorBlock = std::max(worstColorBlock, sum * uint64_t(blockPixelCount) /
                        uint64_t(currentPixels));
                    ++comparedBlocks;
                }
            }

            if(comparedBlocks == 0)
                return false;

            const double colorRms = sqrt(double(worstColorBlock) /
                double(COLOR_BLOCK_SIZE * COLOR_BLOCK_SIZE * 3));
            const double colorDifference = colorRms * DENOMINATOR / PIXEL_MAX_DIFFERENCE;
            const double metricDifference = std::max(grayDifference, colorDifference);

            // PixelDifference performs the existing aligned-alpha comparison
            // as well. RGB under fully transparent pixels remains excluded by
            // the decoded color plane, while alpha-shape changes still reject.
            const double difference = PixelDifference(
                pFirst, pSecond, metricDifference, colorDx, colorDy);
            if(difference > m_pOptions->compare.thresholdDifference)
                return false;

            *pDifference = difference;
            return true;
        }
    private:
        size_t m_frameBlocks;
        uint64_t m_blockThreshold;
        int m_fastCellThreshold;
    };

    TImageComparer* CreateImageComparer(TEngine *pEngine)
    {
        if(pEngine->Options()->compare.algorithmComparing == AD_COMPARING_SQUARED_SUM)
        {
            adStatistic statistic;
            pEngine->Status()->Export(&statistic);
            if(statistic.searchedImageNumber < D0_SEARCHED_FILE_NUMBER_MAX)
                return new TImageComparer_0D(pEngine);
            else if(statistic.searchedImageNumber < D1_SEARCHED_FILE_NUMBER_MAX ||
                pEngine->Options()->compare.thresholdDifference > D3_THRESHOLD_DIFFERENCE_MAX)
                return new TImageComparer_1D(pEngine);
            else
                return new TImageComparer_3D(pEngine);
        }
        else if(pEngine->Options()->compare.algorithmComparing == AD_COMPARING_LOCAL_COLOR)
            return new TImageComparer_LocalColor(pEngine);
        else if(pEngine->Options()->compare.algorithmComparing == AD_COMPARING_BLOCK_SSIM)
            return new TImageComparer_BlockSSIM(pEngine);
        else if(pEngine->Options()->compare.algorithmComparing == AD_COMPARING_HYBRID)
            return new TImageComparer_Hybrid(pEngine);
        else
            return new TImageComparer_SSIM(pEngine);
    }
}
