#pragma once

#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <vector>

namespace ad
{
    namespace detail
    {
        // Production metric: prominence of the strongest two 8-pixel phase bins.
        // Keep this calculation unchanged; it is used by normal image search.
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

        // Experimental metric only: combine each phase with its neighbour before
        // measuring the most exceptional pair against the median pair. This
        // responds to periodic boundary bands that split energy over adjacent
        // phases. It is intentionally separate from ComputeBlockinessPhaseScore
        // because structured pixel art can also produce a very high score.
        inline double ComputeAdjacentPhaseBlockinessScore(
            const std::vector<std::uint32_t> & sums,
            std::size_t phaseCount)
        {
            if (sums.empty() || phaseCount < 4 || phaseCount > sums.size() / 2)
                return 0.0;

            std::vector<std::uint64_t> phaseSums(phaseCount, 0);
            for (std::size_t i = 0; i < sums.size(); ++i)
                phaseSums[i % phaseCount] += static_cast<std::uint64_t>(sums[i]);

            std::vector<std::uint64_t> adjacentPairs(phaseCount, 0);
            for (std::size_t i = 0; i < phaseCount; ++i)
                adjacentPairs[i] = phaseSums[i] + phaseSums[(i + 1) % phaseCount];

            std::sort(adjacentPairs.begin(), adjacentPairs.end());
            const std::uint64_t median = adjacentPairs[phaseCount / 2];
            const std::uint64_t strongest = adjacentPairs.back();
            const double denominator = static_cast<double>(strongest) +
                static_cast<double>(median);
            if (denominator <= 0.0)
                return 0.0;

            return static_cast<double>(strongest - median) / denominator * 100.0;
        }
    }
}
