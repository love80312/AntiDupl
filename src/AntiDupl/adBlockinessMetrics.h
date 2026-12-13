#pragma once

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <vector>

namespace ad
{
    namespace detail
    {
        // Measures the prominence of the strongest two 8-pixel phase bins.
        // The input edge sums are 32-bit, but up to 32768 lines can contribute
        // to a phase, so the accumulators must be 64-bit.
        inline double ComputeBlockinessPhaseScore(
            const std::vector<std::uint32_t> & sums,
            std::size_t phaseCount)
        {
            if (sums.empty() || phaseCount < 2)
                return 0.0;

            std::vector<std::uint64_t> phaseSums(phaseCount, 0);
            const std::size_t end = (sums.size() - 1) / phaseCount * phaseCount;
            for (std::size_t i = 0; i < end; ++i)
                phaseSums[i % phaseCount] += static_cast<std::uint64_t>(sums[i]);

            std::sort(phaseSums.rbegin(), phaseSums.rend());
            const double denominator = static_cast<double>(phaseSums[0]) +
                static_cast<double>(phaseSums[1]);
            if (denominator <= 0.0)
                return 0.0;

            return static_cast<double>(phaseSums[0] - phaseSums[1]) / denominator * 100.0;
        }
    }
}
