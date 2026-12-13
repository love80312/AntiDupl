#pragma once

#include <algorithm>
#include <cmath>
#include <cstddef>
#include <cstdint>
#include <limits>

namespace ad
{
    namespace detail
    {
        // Interpolated inverse cumulative histogram used by the blur detector.
        // The 64-bit total prevents overflow when histograms cover large images.
        inline double ComputeHistogramQuantile(
            const std::uint32_t *histogram,
            std::size_t histogramSize,
            double threshold)
        {
            if (histogram == NULL || histogramSize == 0 || !std::isfinite(threshold))
                return 0.0;

            std::uint64_t total = 0;
            for (std::size_t i = 0; i < histogramSize; ++i)
                total += histogram[i];
            if (total == 0)
                return 0.0;

            threshold = std::max(0.0, std::min(1.0, threshold));
            const std::uint64_t bound = static_cast<std::uint64_t>(threshold < 0.5
                ? std::ceil(static_cast<double>(total) * threshold)
                : std::floor(static_cast<double>(total) * threshold));

            std::size_t index = 0;
            std::uint64_t sum = 0;
            for (; index < histogramSize && sum <= bound; ++index)
                sum += histogram[index];
            if (index == 0)
                return 0.0;
            --index;

            const std::uint64_t binCount = histogram[index];
            const std::uint64_t previous = sum - binCount;
            const double last = static_cast<double>(previous) / static_cast<double>(total);
            const double current = static_cast<double>(sum) / static_cast<double>(total);
            const double interval = current - last;
            if (binCount == 0 || interval <= std::numeric_limits<double>::epsilon())
                return static_cast<double>(index);

            const double fraction = std::max(0.0, std::min(1.0, (threshold - last) / interval));
            const double quantile = static_cast<double>(index) + fraction;
            return std::min(static_cast<double>(histogramSize - 1), quantile);
        }

        inline bool HasSufficientBlurEvidence(double range, double minimumRange)
        {
            return std::isfinite(range) && std::isfinite(minimumRange) &&
                minimumRange >= 0.0 && range >= minimumRange;
        }
    }
}
