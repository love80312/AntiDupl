#include <algorithm>
#include <array>
#include <cmath>
#include <cstddef>
#include <cstdint>
#include <cstdlib>
#include <iostream>
#include <limits>
#include <random>
#include <stdexcept>
#include <string>
#include <vector>

#include "adCandidateBucket.h"

namespace
{
    constexpr int kFastSide = 4;
    constexpr int kFastCount = kFastSide * kFastSide;
    constexpr double kPixelMax = 255.0;
    constexpr double kC1 = (0.01 * kPixelMax) * (0.01 * kPixelMax);
    constexpr double kC2 = (0.03 * kPixelMax) * (0.03 * kPixelMax);

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    int ClampByte(int value)
    {
        return (std::max)(0, (std::min)(255, value));
    }

    std::array<std::uint8_t, kFastCount> FillFast(
        const std::vector<std::uint8_t>& image, int side)
    {
        Require(side > 0 && side % kFastSide == 0,
            "FillFast requires a positive side divisible by four.");
        Require(image.size() == static_cast<std::size_t>(side) * side,
            "FillFast received an image with an unexpected size.");

        std::array<std::uint8_t, kFastCount> fast{};
        const int step = side / kFastSide;
        const std::uint64_t area = static_cast<std::uint64_t>(step) * step;
        const std::uint64_t roundTerm = area / 2;

        // This intentionally matches TPixelData::FillFast's cell iteration
        // and flattening order (fast_x * 4 + fast_y).
        for (int fastX = 0; fastX < kFastSide; ++fastX)
        {
            for (int fastY = 0; fastY < kFastSide; ++fastY)
            {
                std::uint64_t sum = roundTerm;
                for (int x = fastX * step; x < (fastX + 1) * step; ++x)
                {
                    for (int y = fastY * step; y < (fastY + 1) * step; ++y)
                        sum += image[static_cast<std::size_t>(x) * side + y];
                }
                fast[fastX * kFastSide + fastY] =
                    static_cast<std::uint8_t>(sum / area);
            }
        }
        return fast;
    }

    int GetFastMeanIndex(const std::array<std::uint8_t, kFastCount>& fast)
    {
        return ad::CandidateFastMeanIndex(fast.data());
    }

    int GetSsimMeanRadius(double threshold, int side = 32,
        int ignoreFrameWidth = 0, bool shiftedImage = false)
    {
        return ad::CandidateSsimMeanSearchRadius(
            static_cast<std::size_t>(side), threshold, ignoreFrameWidth, shiftedImage);
    }

    int GetFastCellThreshold(double threshold)
    {
        return ad::CandidateFastCellThreshold(threshold);
    }

    double SsimDifference(const std::vector<std::uint8_t>& first,
        const std::vector<std::uint8_t>& second, int side)
    {
        Require(first.size() == second.size() &&
            first.size() == static_cast<std::size_t>(side) * side,
            "SsimDifference received images with different or invalid sizes.");

        const double area = static_cast<double>(first.size());
        std::uint64_t sum1 = 0, sum2 = 0, square1 = 0, square2 = 0, correlation = 0;
        for (std::size_t i = 0; i < first.size(); ++i)
        {
            const std::uint64_t a = first[i];
            const std::uint64_t b = second[i];
            sum1 += a;
            sum2 += b;
            square1 += a * a;
            square2 += b * b;
            correlation += a * b;
        }

        const double mean1 = static_cast<double>(sum1) / area;
        const double mean2 = static_cast<double>(sum2) / area;
        const double variance1 = (std::max)(0.0,
            static_cast<double>(square1) / area - mean1 * mean1);
        const double variance2 = (std::max)(0.0,
            static_cast<double>(square2) / area - mean2 * mean2);
        const double covariance = static_cast<double>(correlation) / area - mean1 * mean2;
        const double denominator =
            (mean1 * mean1 + mean2 * mean2 + kC1) *
            (variance1 + variance2 + kC2);
        if (denominator <= 0.0)
            return 100.0;

        const double ssim =
            (2.0 * mean1 * mean2 + kC1) *
            (2.0 * covariance + kC2) / denominator;
        return (std::max)(0.0, 100.0 * (1.0 - ssim));
    }

    double ConstantSsimDifference(int first, int second)
    {
        const double a = first;
        const double b = second;
        const double ssim = (2.0 * a * b + kC1) /
            (a * a + b * b + kC1);
        return (std::max)(0.0, 100.0 * (1.0 - ssim));
    }

    void VerifySsimPair(const std::vector<std::uint8_t>& first,
        const std::vector<std::uint8_t>& second, int side,
        const std::array<double, 8>& thresholds,
        std::array<std::uint64_t, 8>& acceptedPairs)
    {
        const double difference = SsimDifference(first, second, side);
        const int firstIndex = GetFastMeanIndex(FillFast(first, side));
        const int secondIndex = GetFastMeanIndex(FillFast(second, side));
        const int bucketDistance = std::abs(firstIndex - secondIndex);

        for (std::size_t i = 0; i < thresholds.size(); ++i)
        {
            if (difference <= thresholds[i] + 1e-10)
            {
                ++acceptedPairs[i];
                const int radius = GetSsimMeanRadius(thresholds[i]);
                Require(bucketDistance <= radius,
                    "SSIM candidate bucket excluded a pair which passed the SSIM metric: "
                    "side=" + std::to_string(side) +
                    ", threshold=" + std::to_string(thresholds[i]) +
                    ", metric=" + std::to_string(difference) +
                    ", bucketDistance=" + std::to_string(bucketDistance) +
                    ", radius=" + std::to_string(radius));
            }
        }
    }

    void VerifyConstantImageBounds(const std::array<double, 8>& thresholds,
        std::array<std::uint64_t, 8>& acceptedPairs)
    {
        for (int first = 0; first <= 255; ++first)
        {
            for (int second = 0; second <= 255; ++second)
            {
                const double difference = ConstantSsimDifference(first, second);
                const int bucketDistance = std::abs(first - second);
                for (std::size_t i = 0; i < thresholds.size(); ++i)
                {
                    if (difference <= thresholds[i] + 1e-10)
                    {
                        ++acceptedPairs[i];
                        const int radius = GetSsimMeanRadius(thresholds[i]);
                        Require(bucketDistance <= radius,
                            "SSIM bucket bound failed exhaustive constant-image check: "
                            "first=" + std::to_string(first) +
                            ", second=" + std::to_string(second) +
                            ", threshold=" + std::to_string(thresholds[i]) +
                            ", bucketDistance=" + std::to_string(bucketDistance) +
                            ", radius=" + std::to_string(radius));
                    }
                }
            }
        }
    }

    void VerifyRandomSsimBounds(const std::array<double, 8>& thresholds,
        std::array<std::uint64_t, 8>& acceptedPairs)
    {
        std::mt19937 random(0xA17D0B1u);
        const std::array<int, 3> sides = { 32, 64, 128 };
        std::uniform_int_distribution<int> pixel(0, 255);
        std::uniform_int_distribution<int> noise(-42, 42);
        std::uniform_int_distribution<int> offset(-24, 24);
        std::uniform_int_distribution<int> mode(0, 3);

        for (const int side : sides)
        {
            const std::size_t count = static_cast<std::size_t>(side) * side;
            for (int trial = 0; trial < 700; ++trial)
            {
                std::vector<std::uint8_t> first(count);
                std::vector<std::uint8_t> second(count);
                const int pattern = mode(random);
                const int globalOffset = offset(random);
                for (std::size_t i = 0; i < count; ++i)
                {
                    const int a = pixel(random);
                    int b = a;
                    switch (pattern)
                    {
                    case 0: b = a; break;
                    case 1: b = ClampByte(a + noise(random)); break;
                    case 2: b = ClampByte(a + globalOffset); break;
                    default:
                    {
                        const int contrast = (a - 128) * 9 / 10 + 128;
                        b = ClampByte(contrast + noise(random) / 3);
                        break;
                    }
                    }
                    first[i] = static_cast<std::uint8_t>(a);
                    second[i] = static_cast<std::uint8_t>(b);
                }
                VerifySsimPair(first, second, side, thresholds, acceptedPairs);
            }
        }
    }

    void VerifyLocalColorBounds()
    {
        std::mt19937 random(0xC0110A5u);
        std::uniform_int_distribution<int> value(0, 255);
        const std::array<double, 8> thresholds =
            { 0.0, 0.5, 1.0, 2.0, 5.0, 10.0, 25.0, 50.0 };

        for (const double threshold : thresholds)
        {
            const int perCellLimit = GetFastCellThreshold(threshold);
            const int localColorRadius = ad::CandidateLocalColorMeanSearchRadius(
                32u, 0, perCellLimit);

            for (int trial = 0; trial < 20000; ++trial)
            {
                std::array<std::uint8_t, kFastCount> first{};
                std::array<std::uint8_t, kFastCount> second{};
                for (int cell = 0; cell < kFastCount; ++cell)
                {
                    const int a = value(random);
                    std::uniform_int_distribution<int> delta(-perCellLimit, perCellLimit);
                    const int b = ClampByte(a + delta(random));
                    first[cell] = static_cast<std::uint8_t>(a);
                    second[cell] = static_cast<std::uint8_t>(b);
                    Require(std::abs(a - b) <= perCellLimit,
                        "Generated LocalColor fixture violated the per-cell gate.");
                }

                const int bucketDistance = std::abs(
                    GetFastMeanIndex(first) - GetFastMeanIndex(second));
                Require(bucketDistance <= localColorRadius,
                    "LocalColor bucket excluded a pair which passed every fast-cell gate.");
            }
        }
    }

    void VerifyHybridIntersectionBounds()
    {
        std::mt19937 random(0x48594252u);
        std::uniform_int_distribution<int> pixel(0, 255);
        std::uniform_int_distribution<int> noise(-18, 18);
        const std::array<double, 8> thresholds =
            { 0.0, 0.5, 1.0, 2.0, 5.0, 10.0, 25.0, 50.0 };
        std::array<std::uint64_t, 8> acceptedPairs{};

        for (std::size_t thresholdIndex = 0; thresholdIndex < thresholds.size(); ++thresholdIndex)
        {
            const double threshold = thresholds[thresholdIndex];
            const int perCellLimit = GetFastCellThreshold(threshold);
            const int hybridRadius = ad::CandidateHybridMeanSearchRadius(
                32u, 0, GetSsimMeanRadius(threshold), perCellLimit);

            for (const int side : { 32, 64, 128 })
            {
                const std::size_t count = static_cast<std::size_t>(side) * side;
                for (int trial = 0; trial < 250; ++trial)
                {
                    std::vector<std::uint8_t> first(count);
                    std::vector<std::uint8_t> second(count);
                    for (std::size_t i = 0; i < count; ++i)
                    {
                        const int a = pixel(random);
                        first[i] = static_cast<std::uint8_t>(a);
                        second[i] = static_cast<std::uint8_t>(
                            (trial % 10 == 0) ? a : ClampByte(a + noise(random)));
                    }

                    if (SsimDifference(first, second, side) > threshold + 1e-10)
                        continue;

                    const auto fastFirst = FillFast(first, side);
                    const auto fastSecond = FillFast(second, side);
                    bool everyFastCellPasses = true;
                    for (int cell = 0; cell < kFastCount; ++cell)
                    {
                        if (std::abs(int(fastFirst[cell]) - int(fastSecond[cell])) > perCellLimit)
                        {
                            everyFastCellPasses = false;
                            break;
                        }
                    }
                    if (!everyFastCellPasses)
                        continue;

                    ++acceptedPairs[thresholdIndex];
                    const int bucketDistance = std::abs(
                        GetFastMeanIndex(fastFirst) - GetFastMeanIndex(fastSecond));
                    Require(bucketDistance <= hybridRadius,
                        "Hybrid intersection bucket excluded a pair which passed both "
                        "the SSIM and fast-cell necessary conditions: threshold=" +
                        std::to_string(threshold) + ", bucketDistance=" +
                        std::to_string(bucketDistance) + ", radius=" +
                        std::to_string(hybridRadius));
                }
            }
            Require(acceptedPairs[thresholdIndex] > 0,
                "Hybrid property suite did not exercise threshold " + std::to_string(threshold));
        }

        for (std::size_t i = 0; i < thresholds.size(); ++i)
            std::cout << "PASS Hybrid threshold " << thresholds[i]
                << ": accepted-pair checks=" << acceptedPairs[i] << '\n';
    }

    void VerifyUnsupportedSsimConfigurationsUseFullScan()
    {
        Require(GetSsimMeanRadius(5.0, 32, 0, true) == 255,
            "Shifted-image SSIM must use the full candidate range.");
        Require(GetSsimMeanRadius(5.0, 32, 1, false) == 255,
            "Ignore-frame SSIM must use the full candidate range.");
        Require(GetSsimMeanRadius(5.0, 30, 0, false) == 255,
            "A non-divisible fast-cell layout must use the full candidate range.");
        Require(GetSsimMeanRadius(100.0, 32, 0, false) == 255,
            "A 100% SSIM threshold must use the full candidate range.");
        Require(ad::CandidateLocalColorMeanSearchRadius(32u, 0, 20) == 22,
            "LocalColor must use its tested fast-cell bound when safe.");
        Require(ad::CandidateLocalColorMeanSearchRadius(30u, 0, 20) == 255,
            "LocalColor must fall back when the fast-cell geometry is unsupported.");
        Require(ad::CandidateLocalColorMeanSearchRadius(32u, 1, 20) == 255,
            "LocalColor must fall back when ignore-frame changes fast-cell geometry.");
        Require(ad::CandidateHybridMeanSearchRadius(32u, 0, 18, 20) == 18,
            "Hybrid must intersect the SSIM and fast-cell necessary bounds.");
        Require(ad::CandidateHybridMeanSearchRadius(32u, 1, 18, 20) == 255,
            "Hybrid must use a full scan when ignore-frame is enabled.");
    }

    void VerifySignedShiftThumbnailScaling()
    {
        Require(ad::CandidateScaleShiftToThumbnail(4, 64u, 32u) == 8,
            "Positive integer translation did not map to the correct thumbnail offset.");
        Require(ad::CandidateScaleShiftToThumbnail(-4, 64u, 32u) == -8,
            "Negative integer translation must not be rounded one thumbnail pixel too far.");
        Require(ad::CandidateScaleShiftToThumbnail(1, 64u, 128u) == 1,
            "Positive half-pixel translation must round away from zero.");
        Require(ad::CandidateScaleShiftToThumbnail(-1, 64u, 128u) == -1,
            "Negative half-pixel translation must round away from zero.");
        Require(ad::CandidateScaleShiftToThumbnail(-1, 64u, 256u) == 0,
            "A negative quarter-pixel translation must round to zero.");
        Require(ad::CandidateScaleShiftToThumbnail(5, 64u, 0u) == 0,
            "Zero source dimension must not cause division by zero.");
        std::cout << "PASS signed alpha-thumbnail shift scaling\n";
    }

    void VerifyFastMeanRotationInvariance()
    {
        std::mt19937 random(0x7A4F0A7u);
        std::uniform_int_distribution<int> value(0, 255);
        for (const int side : { 32, 64, 128 })
        {
            std::vector<std::uint8_t> image(static_cast<std::size_t>(side) * side);
            std::vector<std::uint8_t> rotated(image.size());
            std::vector<std::uint8_t> mirrored(image.size());
            for (std::uint8_t& pixel : image)
                pixel = static_cast<std::uint8_t>(value(random));

            for (int y = 0; y < side; ++y)
            {
                for (int x = 0; x < side; ++x)
                {
                    rotated[static_cast<std::size_t>(side - 1 - x) * side + y] =
                        image[static_cast<std::size_t>(y) * side + x];
                    mirrored[static_cast<std::size_t>(y) * side + (side - 1 - x)] =
                        image[static_cast<std::size_t>(y) * side + x];
                }
            }

            const int originalIndex = GetFastMeanIndex(FillFast(image, side));
            Require(GetFastMeanIndex(FillFast(rotated, side)) == originalIndex,
                "Fast-mean bucket index changed after 90-degree rotation.");
            Require(GetFastMeanIndex(FillFast(mirrored, side)) == originalIndex,
                "Fast-mean bucket index changed after mirroring.");
        }
    }
}

int main()
{
    try
    {
        const std::array<double, 8> thresholds =
            { 0.0, 0.5, 1.0, 2.0, 5.0, 10.0, 25.0, 50.0 };
        std::array<std::uint64_t, 8> acceptedPairs{};

        VerifyConstantImageBounds(thresholds, acceptedPairs);
        VerifyRandomSsimBounds(thresholds, acceptedPairs);
        VerifyLocalColorBounds();
        VerifyHybridIntersectionBounds();
        VerifyUnsupportedSsimConfigurationsUseFullScan();
        VerifyFastMeanRotationInvariance();
        VerifySignedShiftThumbnailScaling();

        for (std::size_t i = 0; i < thresholds.size(); ++i)
        {
            Require(acceptedPairs[i] > 0,
                "The SSIM property suite did not exercise threshold " +
                std::to_string(thresholds[i]));
            std::cout << "PASS SSIM bucket threshold " << thresholds[i]
                << ": accepted-pair checks=" << acceptedPairs[i] << '\n';
        }

        std::cout << "PASS LocalColor fast-cell necessary-condition property\n";
        std::cout << "PASS SSIM unsupported-configuration full-scan fallback\n";
        std::cout << "PASS Hybrid intersection-of-bounds property\n";
        std::cout << "PASS fast-mean index invariance under rotation and mirroring\n";
        std::cout << "ALL CANDIDATE BUCKET PROPERTY TESTS PASSED\n";
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "CANDIDATE BUCKET PROPERTY TEST FAILED: " << exception.what() << '\n';
        return 1;
    }
}
