#ifndef __adCandidateBucket_h__
#define __adCandidateBucket_h__

#include <algorithm>
#include <cmath>
#include <climits>
#include <cstddef>

namespace ad
{
    // The fast image is a 4x4 grid of rounded cell means. The production
    // comparer and the property tests share these exact helpers so a test
    // cannot silently validate a duplicate implementation of the formula.
    static const int CANDIDATE_FAST_SIDE = 4;
    static const int CANDIDATE_FAST_COUNT = CANDIDATE_FAST_SIDE * CANDIDATE_FAST_SIDE;
    static const int CANDIDATE_FULL_RADIUS = 255;
    static const double CANDIDATE_PIXEL_MAX = 255.0;
    static const double CANDIDATE_SSIM_C1 =
        (0.01 * CANDIDATE_PIXEL_MAX) * (0.01 * CANDIDATE_PIXEL_MAX);

    inline int CandidateFastMeanIndex(const unsigned char *fast)
    {
        int sum = 8;
        for (int i = 0; i < CANDIDATE_FAST_COUNT; ++i)
            sum += fast[i];
        return sum >> 4;
    }

    inline int CandidateScaleShiftToThumbnail(int shift,
        std::size_t thumbnailSide, std::size_t imageSide)
    {
        if (imageSide == 0)
            return 0;
        const long long numerator = static_cast<long long>(shift) *
            static_cast<long long>(thumbnailSide);
        const long long denominator = static_cast<long long>(imageSide);
        if (numerator >= 0)
            return static_cast<int>((numerator + denominator / 2) / denominator);
        return -static_cast<int>((-numerator + denominator / 2) / denominator);
    }

    inline int CandidateSsimMeanSearchRadius(std::size_t side,
        double thresholdDifference, int ignoreFrameWidth, bool shiftedImage)
    {
        const double q = (std::max)(0.0,
            (std::min)(1.0, thresholdDifference / 100.0));
        if (side % CANDIDATE_FAST_SIDE != 0 || ignoreFrameWidth > 0 ||
            shiftedImage || q >= 1.0)
            return CANDIDATE_FULL_RADIUS;

        // SSIM = luminance * contrast-structure, with contrast-structure <= 1.
        // Therefore a passing pair has a luminance term >= 1-q, which bounds
        // the absolute difference of image means. Two extra integer levels
        // cover rounded fast cells and the fast-mean bucket's rounding.
        const double bound = std::sqrt(q *
            (2.0 * CANDIDATE_PIXEL_MAX * CANDIDATE_PIXEL_MAX + CANDIDATE_SSIM_C1));
        return (std::min)(CANDIDATE_FULL_RADIUS,
            static_cast<int>(std::ceil(bound)) + 2);
    }

    inline int CandidateFastCellThreshold(double thresholdDifference)
    {
        const double rawThreshold = thresholdDifference * CANDIDATE_PIXEL_MAX / 100.0;
        return static_cast<int>(std::ceil(1.158 * rawThreshold)) + 3;
    }

    inline int CandidateLocalColorMeanSearchRadius(std::size_t side,
        int ignoreFrameWidth, int fastCellThreshold)
    {
        if (side % CANDIDATE_FAST_SIDE == 0 && ignoreFrameWidth == 0 &&
            fastCellThreshold < 253)
            return (std::min)(CANDIDATE_FULL_RADIUS, fastCellThreshold + 2);
        return CANDIDATE_FULL_RADIUS;
    }

    inline int CandidateHybridMeanSearchRadius(std::size_t side,
        int ignoreFrameWidth, int ssimRadius, int fastCellThreshold)
    {
        if (side % CANDIDATE_FAST_SIDE == 0 && ignoreFrameWidth == 0)
            return (std::min)(ssimRadius, fastCellThreshold + 2);
        return CANDIDATE_FULL_RADIUS;
    }
}

#endif // __adCandidateBucket_h__
