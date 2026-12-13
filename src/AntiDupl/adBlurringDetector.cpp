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
#include "adPerformance.h"
#include "adBlurringDetector.h"
#include "adBlurHistogramMetrics.h"
#include "adBlockinessMetrics.h"
#include "AntiDupl.h"
#include "adEngine.h"
#include "adImage.h"
#include "adOptions.h"
#include "adDataCollector.h"

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <limits>
#include <memory>
#include <vector>

namespace ad
{
    const double AD_BLURRING_DETECTOR_EDGE_CROP = 0.1;
    const double AD_BLURRING_DETECTOR_QUANTILE = 0.001;
    const size_t AD_BLURRING_DETECTOR_LEVEL_COUNT_MAX = 16;
    const size_t AD_BLURRING_DETECTOR_SIZE_MIN = 64;
    const size_t AD_BLURRING_DETECTOR_AREA_MIN = 256;
    const double AD_BLURRING_DETECTOR_RANGE_THRESOLD = 64.0;
    const double AD_BLURRING_DETECTOR_RANGE_MIN = 16.0;

    TBlurringDetector::TBlurringDetector()
    {
    }

    TBlurringDetector::~TBlurringDetector()
    {
    }

    double TBlurringDetector::DetectSingle(const TView & candidate) const
    {
        if (candidate.data == NULL || candidate.width < AD_BLURRING_DETECTOR_SIZE_MIN ||
            candidate.height < AD_BLURRING_DETECTOR_SIZE_MIN)
            return 0.0;

        TLevels levels;
        InitLevels(candidate, levels);
        if (levels.size() < 2)
            return 0.0;

        EstimateAbsSecondDerivativeHistograms(levels);
        const double range = Range(levels);
        // A low dynamic range does not provide enough edge evidence to infer
        // blur. Returning the coarsest pyramid scale here used to turn flat or
        // low-contrast images into the strongest possible blur warning.
        if (!detail::HasSufficientBlurEvidence(range, AD_BLURRING_DETECTOR_RANGE_MIN))
            return 0.0;

        const double threshold = Threshold(range);
        if (!std::isfinite(threshold) || threshold <= 0.0)
            return 0.0;

        return Radius(levels, range, threshold);
    }

    double TBlurringDetector::Detect(const TView & view) const
    {
        AD_FUNCTION_PERFORMANCE_TEST

        // Keep the established full-image estimate as the primary signal.
        // A centre-region pass is only used as a conservative supplement:
        // this catches a sharply localised blurred patch without treating the
        // intentionally soft background around a sharp central subject as a
        // whole-image blur. The source view is referenced, not copied.
        const auto detectSingle = [this](const TView & candidate) -> double
        {
            if (candidate.data == NULL || candidate.width < AD_BLURRING_DETECTOR_SIZE_MIN ||
                candidate.height < AD_BLURRING_DETECTOR_SIZE_MIN)
                return 0.0;

            TLevels levels;
            InitLevels(candidate, levels);
            if (levels.size() < 2)
                return 0.0;

            EstimateAbsSecondDerivativeHistograms(levels);
            const double range = Range(levels);
            // A low dynamic range does not provide enough edge evidence to infer
            // blur. Returning the coarsest pyramid scale here used to turn flat or
            // low-contrast images into the strongest possible blur warning.
            if (!detail::HasSufficientBlurEvidence(range, AD_BLURRING_DETECTOR_RANGE_MIN))
                return 0.0;

            const double threshold = Threshold(range);
            if (!std::isfinite(threshold) || threshold <= 0.0)
                return 0.0;

            return Radius(levels, range, threshold);
        };

        const double wholeImageRadius = detectSingle(view);

        // A central 50% window is large enough to retain texture statistics and
        // avoids the image border, where intentional depth-of-field blur is
        // commonly found. It is evaluated only when it remains at least 64x64.
        if (view.data != NULL && view.width >= AD_BLURRING_DETECTOR_SIZE_MIN * 2 &&
            view.height >= AD_BLURRING_DETECTOR_SIZE_MIN * 2)
        {
            const TView center = view.Region(
                static_cast<ptrdiff_t>(view.width / 4),
                static_cast<ptrdiff_t>(view.height / 4),
                static_cast<ptrdiff_t>((view.width * 3 + 3) / 4),
                static_cast<ptrdiff_t>((view.height * 3 + 3) / 4));

            const double centerRadius = detectSingle(center);

            // A local result must be materially stronger than the whole-image
            // estimate. This prevents small content-dependent score changes
            // from replacing the established global result.
            if (centerRadius > wholeImageRadius + 1.0 &&
                centerRadius > wholeImageRadius * 1.5)
                return centerRadius;
        }

        return wholeImageRadius;
    }

    double TBlurringDetector::DetectSpatialCandidate(
        const TView & view, double * pStrongestTile, double * pMedianTile) const
    {
        AD_FUNCTION_PERFORMANCE_TEST

        if (pStrongestTile != NULL)
            *pStrongestTile = 0.0;
        if (pMedianTile != NULL)
            *pMedianTile = 0.0;

        // Nine non-overlapping regions cover the full frame. Each region must
        // still be large enough to build a useful multi-scale histogram.
        // This is a calibration-only path: nine serial detector evaluations can
        // cost materially more CPU than the production whole+centre estimate.
        if (view.data == NULL || view.width < AD_BLURRING_DETECTOR_SIZE_MIN * 3 ||
            view.height < AD_BLURRING_DETECTOR_SIZE_MIN * 3)
            return 0.0;

        double scores[9] = {};
        size_t count = 0;
        for (size_t row = 0; row < 3; ++row)
        {
            const size_t y0 = row * view.height / 3;
            const size_t y1 = (row + 1) * view.height / 3;
            for (size_t column = 0; column < 3; ++column)
            {
                const size_t x0 = column * view.width / 3;
                const size_t x1 = (column + 1) * view.width / 3;
                const TView region = view.Region(
                    static_cast<ptrdiff_t>(x0), static_cast<ptrdiff_t>(y0),
                    static_cast<ptrdiff_t>(x1), static_cast<ptrdiff_t>(y1));
                scores[count++] = DetectSingle(region);
            }
        }

        std::sort(scores, scores + count);
        const double medianRadius = scores[count / 2];
        const double strongestLocalRadius = scores[count - 1];
        if (pStrongestTile != NULL)
            *pStrongestTile = strongestLocalRadius;
        if (pMedianTile != NULL)
            *pMedianTile = medianRadius;

        // A single unusual tile must be clearly more blurred than the typical
        // tile. This rejects broad soft backgrounds more conservatively than
        // simply taking the maximum regional score.
        if (strongestLocalRadius > medianRadius + 1.0 &&
            strongestLocalRadius > medianRadius * 1.5)
            return strongestLocalRadius;
        return 0.0;
    }

    void TBlurringDetector::InitLevels(const TView & view, TLevels & levels) const
    {
        TView cropped = view.Region(
            static_cast<ptrdiff_t>(std::floor(AD_BLURRING_DETECTOR_EDGE_CROP * view.width)),
            static_cast<ptrdiff_t>(std::floor(AD_BLURRING_DETECTOR_EDGE_CROP * view.height)),
            static_cast<ptrdiff_t>(std::ceil((1.0 - AD_BLURRING_DETECTOR_EDGE_CROP) * view.width)),
            static_cast<ptrdiff_t>(std::ceil((1.0 - AD_BLURRING_DETECTOR_EDGE_CROP) * view.height)));

        TPoint size = cropped.Size();
        levels.reserve(AD_BLURRING_DETECTOR_LEVEL_COUNT_MAX);
        for (size_t i = 0; i < AD_BLURRING_DETECTOR_LEVEL_COUNT_MAX; ++i)
        {
            levels.push_back(TLevel());
            levels[i].scale = 1 << i;
            if (i == 0)
                levels[i].view = cropped;
            else
                levels[i].view.Recreate(size, TView::Gray8);

            size = TPoint((size.x + 1) >> 1, (size.y + 1) >> 1);
            if (size.x < 3 || size.y < 3 || size.x * size.y < AD_BLURRING_DETECTOR_AREA_MIN)
                break;
        }
    }

    void TBlurringDetector::EstimateAbsSecondDerivativeHistograms(TLevels & levels) const
    {
        for (size_t i = 0; i < levels.size(); ++i)
        {
            if (i > 0)
                Simd::ReduceGray2x2(levels[i - 1].view, levels[i].view);
            Simd::AbsSecondDerivativeHistogram(levels[i].view, 1, 1, levels[i].histogram);
            levels[i].quantile = Quantile(levels[i].histogram, 1.0 - AD_BLURRING_DETECTOR_QUANTILE);
        }
    }

    // Keep the established interpolation formula in a small, directly tested helper.
    double TBlurringDetector::Quantile(const TUInt32 * histogram, double threshold) const
    {
        return detail::ComputeHistogramQuantile(histogram, HISTOGRAM_SIZE, threshold);
    }

    double TBlurringDetector::Range(const TLevels & levels) const
    {
        if (levels.size() < 2)
            return 0.0;

        const size_t index = levels.size() / 3;
        TView view = levels[index].view;
        if (view.data == NULL || view.width == 0 || view.height == 0)
            return 0.0;

        TUInt32 histogram[HISTOGRAM_SIZE] = {};
        Simd::Histogram(view, histogram);
        const double high = Quantile(histogram, 1.0 - AD_BLURRING_DETECTOR_QUANTILE);
        const double low = Quantile(histogram, AD_BLURRING_DETECTOR_QUANTILE);
        return std::max(0.0, high - low);
    }

    double TBlurringDetector::Threshold(double range) const
    {
        if (!detail::HasSufficientBlurEvidence(range, AD_BLURRING_DETECTOR_RANGE_MIN))
            return 0.0;

        const double ratio = AD_BLURRING_DETECTOR_RANGE_THRESOLD / range;
        const double exponent = range < AD_BLURRING_DETECTOR_RANGE_THRESOLD ? -0.125 : 0.125;
        const double threshold = range * std::pow(ratio, exponent) / 6.0;
        return std::isfinite(threshold) && threshold > 0.0 ? threshold : 0.0;
    }

    double TBlurringDetector::Radius(const TLevels & levels, double range, double threshold) const
    {
        if (levels.size() < 2 || !std::isfinite(range) ||
            !std::isfinite(threshold) || range < AD_BLURRING_DETECTOR_RANGE_MIN || threshold <= 0.0)
            return 0.0;

        const size_t noLevel = levels.size();
        size_t firstMinimum = noLevel;
        for (size_t i = 0; i + 1 < levels.size(); ++i)
        {
            if (levels[i].quantile < levels[i + 1].quantile)
            {
                firstMinimum = i;
                break;
            }
        }

        if (firstMinimum == noLevel)
            return 0.0;

        double radius = 0.0;
        size_t transition = noLevel;
        for (size_t i = firstMinimum; i < levels.size(); ++i)
        {
            if (levels[i].quantile < threshold)
                transition = i;
            if (levels[i].quantile > threshold)
                break;
        }

        if (transition != noLevel)
        {
            if (transition + 1 < levels.size())
            {
                const double before = levels[transition].quantile;
                const double after = levels[transition + 1].quantile;
                const double delta = after - before;
                if (std::fabs(delta) > std::numeric_limits<double>::epsilon())
                {
                    radius = static_cast<double>(levels[transition].scale) * (after - threshold) +
                        static_cast<double>(levels[transition + 1].scale) * (threshold - before);
                    radius /= delta;
                }
                else
                {
                    radius = static_cast<double>(levels[transition].scale);
                }
            }
        }
        else if (levels[firstMinimum].quantile < threshold)
        {
            if (firstMinimum == 0)
            {
                const double firstQuantile = levels[0].quantile;
                radius = firstQuantile > std::numeric_limits<double>::epsilon()
                    ? threshold / firstQuantile : 0.0;
            }
            else if (firstMinimum + 1 < levels.size())
            {
                const double y0 = levels[firstMinimum - 1].quantile;
                const double y1 = levels[firstMinimum].quantile;
                const double y2 = levels[firstMinimum + 1].quantile;
                const double denominator = y2 + y0 - 2.0 * y1;
                if (std::fabs(denominator) > std::numeric_limits<double>::epsilon())
                {
                    const double x = -(y2 - y0) / denominator / 2.0;
                    if (x > 0.0)
                        radius = levels[firstMinimum].scale * (1.0 - x) + levels[firstMinimum + 1].scale * x;
                    else
                        radius = levels[firstMinimum].scale * (1.0 + x) - levels[firstMinimum - 1].scale * x;
                }
                else
                {
                    radius = static_cast<double>(levels[firstMinimum].scale);
                }
            }
        }
        else
        {
            // Preserve the original detector's below-threshold fallback. The
            // denominator is guarded because flat histograms have no evidence.
            const double firstQuantile = levels[0].quantile;
            radius = firstQuantile > std::numeric_limits<double>::epsilon()
                ? threshold / firstQuantile : 0.0;
        }

        if (!std::isfinite(radius))
            return 0.0;
        return std::max(0.0, std::min(static_cast<double>(levels.back().scale), radius));
    }
}


// Test-only diagnostic export. It decodes the original image and measures
// experimental spatial blur / adjacent-phase blockiness candidates. It does
// not participate in TDataCollector or normal duplicate-search decisions.
extern "C" __declspec(dllexport) adError __cdecl adLoadImageQualityDiagnosticsW(
    adEngineHandle handle,
    const adCharW * fileName,
    double * pSpatialBlur,
    double * pSpatialBlurStrongestTile,
    double * pSpatialBlurMedianTile,
    double * pPhase4HorizontalBoundary,
    double * pPhase4VerticalBoundary,
    double * pPhase8HorizontalBoundary,
    double * pPhase8VerticalBoundary,
    double * pPhase16HorizontalBoundary,
    double * pPhase16VerticalBoundary)
{
    if (handle == NULL || fileName == NULL || pSpatialBlur == NULL ||
        pSpatialBlurStrongestTile == NULL || pSpatialBlurMedianTile == NULL ||
        pPhase4HorizontalBoundary == NULL || pPhase4VerticalBoundary == NULL ||
        pPhase8HorizontalBoundary == NULL || pPhase8VerticalBoundary == NULL ||
        pPhase16HorizontalBoundary == NULL || pPhase16VerticalBoundary == NULL)
        return AD_ERROR_INVALID_POINTER;

    *pSpatialBlur = 0.0;
    *pSpatialBlurStrongestTile = 0.0;
    *pSpatialBlurMedianTile = 0.0;
    *pPhase4HorizontalBoundary = 0.0;
    *pPhase4VerticalBoundary = 0.0;
    *pPhase8HorizontalBoundary = 0.0;
    *pPhase8VerticalBoundary = 0.0;
    *pPhase16HorizontalBoundary = 0.0;
    *pPhase16VerticalBoundary = 0.0;

    ad::TEngine * engine = static_cast<ad::TEngine*>(handle);

    // Acquire the same process-wide decode working-set reservation used by
    // TDataCollector before TImage::Load reads or decodes the image. Dimensions
    // are unknown at this API boundary, so use the collector's conservative
    // unknown-dimensions estimate and keep it reserved through all diagnostics.
    const size_t decodeReservationBytes =
        ad::AcquireDiagnosticDecodeMemoryReservation(engine->Status());
    if (decodeReservationBytes == 0)
        return AD_ERROR_CANT_LOAD_IMAGE;

    struct TDiagnosticDecodeReservationGuard
    {
        size_t bytes;
        explicit TDiagnosticDecodeReservationGuard(size_t value) : bytes(value) {}
        ~TDiagnosticDecodeReservationGuard()
        {
            ad::ReleaseDiagnosticDecodeMemoryReservation(bytes);
        }
        TDiagnosticDecodeReservationGuard(const TDiagnosticDecodeReservationGuard&) = delete;
        TDiagnosticDecodeReservationGuard& operator=(const TDiagnosticDecodeReservationGuard&) = delete;
    } decodeReservationGuard(decodeReservationBytes);
    (void)decodeReservationGuard;

    std::unique_ptr<ad::TImage> image(ad::TImage::Load(fileName, engine->Options()));
    if (!image || image->View() == NULL)
        return AD_ERROR_CANT_LOAD_IMAGE;

    const ad::TView * source = image->View();
    const size_t maximumDimension = 32768u;
    const size_t maximumPixels = 64u * 1024u * 1024u;
    const size_t maximumSourceBytes = 256u * 1024u * 1024u;
    if (source->data == NULL || source->width == 0 || source->height == 0 ||
        source->stride == 0 || source->width > maximumDimension || source->height > maximumDimension ||
        source->width > maximumPixels / source->height)
        return AD_ERROR_INVALID_BITMAP;

    const size_t sourceStride = static_cast<size_t>(source->stride);
    if (source->height > maximumSourceBytes / sourceStride)
        return AD_ERROR_INVALID_BITMAP;

    ad::TView gray(source->width, source->height, ad::TView::Gray8, NULL);
    if (gray.data == NULL || gray.stride == 0)
        return AD_ERROR_UNKNOWN;

    if (source->format == ad::TView::Format::Rgb24)
        Simd::RgbToGray(*source, gray);
    else if (source->format == ad::TView::Format::Rgba32)
        Simd::RgbaToGray(*source, gray);
    else
        Simd::BgraToGray(*source, gray);

    // Match the production collector's transparent-pixel treatment. Hidden
    // RGB under alpha=0 must not become artificial edge or texture evidence.
    const bool hasAlphaChannel = source->format == ad::TView::Format::Bgra32 ||
        source->format == ad::TView::Format::Rgba32;
    bool hasTransparency = false;
    if (hasAlphaChannel)
    {
        for (size_t y = 0; y < source->height && !hasTransparency; ++y)
        {
            const ad::TUInt8 * row = source->data + y * source->stride;
            for (size_t x = 0; x < source->width; ++x)
            {
                if (row[x * 4 + 3] < 255u)
                {
                    hasTransparency = true;
                    break;
                }
            }
        }
    }
    if (hasTransparency)
    {
        for (size_t y = 0; y < source->height; ++y)
        {
            const ad::TUInt8 * src = source->data + y * source->stride;
            ad::TUInt8 * dst = gray.data + y * gray.stride;
            for (size_t x = 0; x < source->width; ++x)
            {
                const unsigned int alpha = src[x * 4 + 3];
                dst[x] = static_cast<ad::TUInt8>((static_cast<unsigned int>(dst[x]) * alpha +
                    255u * (255u - alpha) + 127u) / 255u);
            }
        }
    }

    ad::TBlurringDetector blurDetector;
    *pSpatialBlur = blurDetector.DetectSpatialCandidate(
        gray, pSpatialBlurStrongestTile, pSpatialBlurMedianTile);

    if (gray.width < 33 || gray.height < 33)
        return AD_OK;

    std::vector<unsigned int> rowSums(gray.height);
    std::vector<unsigned int> columnSums(gray.width);
    Simd::GetAbsDyRowSums(gray, rowSums.data());
    Simd::GetAbsDxColSums(gray, columnSums.data());

    // GetAbsDyRowSums measures horizontal boundary energy; GetAbsDxColSums
    // measures vertical boundary energy. Export both so one-axis controls are
    // visible; the caller can derive the conservative min used for comparison.
    *pPhase4HorizontalBoundary =
        ad::detail::ComputeAdjacentPhaseBlockinessScore(rowSums, 4);
    *pPhase4VerticalBoundary =
        ad::detail::ComputeAdjacentPhaseBlockinessScore(columnSums, 4);
    *pPhase8HorizontalBoundary =
        ad::detail::ComputeAdjacentPhaseBlockinessScore(rowSums, 8);
    *pPhase8VerticalBoundary =
        ad::detail::ComputeAdjacentPhaseBlockinessScore(columnSums, 8);
    *pPhase16HorizontalBoundary =
        ad::detail::ComputeAdjacentPhaseBlockinessScore(rowSums, 16);
    *pPhase16VerticalBoundary =
        ad::detail::ComputeAdjacentPhaseBlockinessScore(columnSums, 16);
    return AD_OK;
}
