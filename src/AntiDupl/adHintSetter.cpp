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
#include <cmath>

#include "adHintSetter.h"
#include "adOptions.h"
#include "adResult.h"
#include "adException.h"

namespace ad
{
    namespace
    {
        bool IsQualityMetricKnown(double value)
        {
            // TImageInfo initializes optional quality metrics to -1. Treat that
            // sentinel (and any non-finite value) as unavailable, never as a
            // better-than-zero quality score.
            return std::isfinite(value) && value >= 0.0;
        }

        TUInt64 ImageArea(const TImageInfo *image)
        {
            return TUInt64(image->width) * TUInt64(image->height);
        }

        void SuggestKeepFirst(TResult *result, bool canRename,
            bool firstInDeletePath, bool secondInDeletePath)
        {
            if(secondInDeletePath || !firstInDeletePath)
                result->hint = AD_HINT_DELETE_SECOND;
            else
                result->hint = canRename ? AD_HINT_RENAME_FIRST_TO_SECOND : AD_HINT_NONE;
        }

        void SuggestKeepSecond(TResult *result, bool canRename,
            bool firstInDeletePath, bool secondInDeletePath)
        {
            if(!secondInDeletePath || firstInDeletePath)
                result->hint = AD_HINT_DELETE_FIRST;
            else
                result->hint = canRename ? AD_HINT_RENAME_SECOND_TO_FIRST : AD_HINT_NONE;
        }

        void SuggestByPathAndTime(TResult *result, bool firstInDeletePath,
            bool secondInDeletePath)
        {
            if(secondInDeletePath && !firstInDeletePath)
                result->hint = AD_HINT_DELETE_SECOND;
            else if(!secondInDeletePath && firstInDeletePath)
                result->hint = AD_HINT_DELETE_FIRST;
            else if(result->first->time > result->second->time)
                result->hint = AD_HINT_DELETE_FIRST;
            else
                result->hint = AD_HINT_DELETE_SECOND;
        }
    }

    THintSetter::THintSetter(TOptions *pOptions)
        : m_pOptions(pOptions)
    {
    }

    void THintSetter::Execute(TResult *, bool) const
    {
        throw TException(adError::AD_ERROR_UNKNOWN);
    }

    //-------------------------------------------------------------------------
    THintSetter_Algorithm::THintSetter_Algorithm(TOptions *pOptions)
        : THintSetter(pOptions)
        , m_autoDeleteThresholdDifference(0.0)
        , m_blockinessThreshold(0)
    {
        if(m_pOptions != NULL)
        {
            m_autoDeleteThresholdDifference = std::min(double(AUTO_DELETE_DIFFERENCE_MAX),
                double(m_pOptions->compare.thresholdDifference) / AUTO_DELETE_DIFFERENCE_FACTOR);
            m_blockinessThreshold = m_pOptions->defect.blockinessThreshold;
        }
    }

    void THintSetter_Algorithm::Execute(TResult *pResult, bool canRename) const
    {
        if(pResult == NULL)
            return;

        if(m_pOptions == NULL || pResult->type == AD_RESULT_NONE ||
            pResult->transform != AD_TRANSFORM_TURN_0)
        {
            pResult->hint = AD_HINT_NONE;
            return;
        }

        if(pResult->type == AD_RESULT_DEFECT_IMAGE)
        {
            pResult->hint = pResult->first != NULL ? AD_HINT_DELETE_FIRST : AD_HINT_NONE;
            return;
        }

        if(pResult->type != AD_RESULT_DUPL_IMAGE_PAIR ||
            pResult->first == NULL || pResult->second == NULL)
        {
            pResult->hint = AD_HINT_NONE;
            return;
        }

        const TImageInfo *first = pResult->first;
        const TImageInfo *second = pResult->second;

        const bool isFirstInDeletePath =
            m_pOptions->deletePaths.IsHasPath(first->path) != AD_IS_NOT_EXIST ||
            m_pOptions->deletePaths.IsHasSubPath(first->path) != AD_IS_NOT_EXIST;
        const bool isSecondInDeletePath =
            m_pOptions->deletePaths.IsHasPath(second->path) != AD_IS_NOT_EXIST ||
            m_pOptions->deletePaths.IsHasSubPath(second->path) != AD_IS_NOT_EXIST;

        // A zero difference is the existing exact-match path. Preserve its
        // established priorities: file size, delete-path preference, then
        // last-write time. This does not depend on optional quality metrics.
        if(pResult->difference == 0.0)
        {
            if(first->size > second->size)
                SuggestKeepFirst(pResult, canRename, isFirstInDeletePath, isSecondInDeletePath);
            else if(first->size < second->size)
                SuggestKeepSecond(pResult, canRename, isFirstInDeletePath, isSecondInDeletePath);
            else
                SuggestByPathAndTime(pResult, isFirstInDeletePath, isSecondInDeletePath);
            return;
        }

        if(!(pResult->difference < m_autoDeleteThresholdDifference) || first->type != second->type)
        {
            pResult->hint = AD_HINT_NONE;
            return;
        }

        const TUInt64 firstArea = ImageArea(first);
        const TUInt64 secondArea = ImageArea(second);
        const bool sameFileSize = first->size == second->size;
        const bool sameArea = firstArea == secondArea;

        // Only evaluate metrics that the current options request and that are
        // applicable to this decoded image format. This also prevents old
        // cached values from affecting a run after a metric was disabled.
        const bool checkBlockiness = m_pOptions->defect.checkOnBlockiness == TRUE &&
            (m_pOptions->defect.checkOnBlockinessOnlyNotJpeg != TRUE || first->type != AD_IMAGE_JPEG);
        const bool checkBlurring = m_pOptions->defect.checkOnBlurring == TRUE;

        const bool firstBlockinessKnown = IsQualityMetricKnown(first->blockiness);
        const bool secondBlockinessKnown = IsQualityMetricKnown(second->blockiness);
        const bool firstBlurringKnown = IsQualityMetricKnown(first->blurring);
        const bool secondBlurringKnown = IsQualityMetricKnown(second->blurring);

        // When a metric is enabled, both values must be available. An absent
        // metric on one side is not evidence that the other image is better.
        if((checkBlockiness && (!firstBlockinessKnown || !secondBlockinessKnown)) ||
            (checkBlurring && (!firstBlurringKnown || !secondBlurringKnown)))
        {
            pResult->hint = AD_HINT_NONE;
            return;
        }

        // Same size and resolution: compare every enabled metric. A trade-off
        // (one image wins on blockiness but loses on blurring) is ambiguous and
        // must not produce an automatic hint.
        if(sameFileSize && sameArea)
        {
            bool firstMetricBetter = false;
            bool secondMetricBetter = false;
            bool metricsWithinThreshold = true;

            if(checkBlockiness)
            {
                firstMetricBetter = firstMetricBetter || first->blockiness < second->blockiness;
                secondMetricBetter = secondMetricBetter || second->blockiness < first->blockiness;
                metricsWithinThreshold = metricsWithinThreshold &&
                    first->blockiness < m_blockinessThreshold &&
                    second->blockiness < m_blockinessThreshold;
            }
            if(checkBlurring)
            {
                firstMetricBetter = firstMetricBetter || first->blurring < second->blurring;
                secondMetricBetter = secondMetricBetter || second->blurring < first->blurring;
                metricsWithinThreshold = metricsWithinThreshold &&
                    first->blurring < m_pOptions->defect.blurringThreshold &&
                    second->blurring < m_pOptions->defect.blurringThreshold;
            }

            if(firstMetricBetter && secondMetricBetter)
            {
                pResult->hint = AD_HINT_NONE;
                return;
            }
            if(firstMetricBetter)
            {
                SuggestKeepFirst(pResult, canRename, isFirstInDeletePath, isSecondInDeletePath);
                return;
            }
            if(secondMetricBetter)
            {
                SuggestKeepSecond(pResult, canRename, isFirstInDeletePath, isSecondInDeletePath);
                return;
            }
            if(metricsWithinThreshold)
            {
                // No enabled metric distinguishes the files (or both are
                // below their configured quality thresholds). Preserve the
                // existing delete-path / timestamp tie-break policy.
                SuggestByPathAndTime(pResult, isFirstInDeletePath, isSecondInDeletePath);
                return;
            }

            pResult->hint = AD_HINT_NONE;
            return;
        }

        // For unequal file size / resolution, apply Pareto dominance across
        // all enabled metrics. If one image wins one metric but loses another,
        // neither image dominates and the strategy leaves the choice to the
        // user. With metrics disabled, the established size + area policy is
        // unchanged. Area is calculated in 64 bits to avoid overflow.
        const bool firstBlockinessNoWorse = !checkBlockiness ||
            first->blockiness <= second->blockiness;
        const bool secondBlockinessNoWorse = !checkBlockiness ||
            second->blockiness <= first->blockiness;
        const bool firstBlurringNoWorse = !checkBlurring ||
            first->blurring <= second->blurring;
        const bool secondBlurringNoWorse = !checkBlurring ||
            second->blurring <= first->blurring;

        const bool firstAtLeastAsGood = first->size >= second->size &&
            firstArea >= secondArea && firstBlockinessNoWorse && firstBlurringNoWorse;
        const bool secondAtLeastAsGood = first->size <= second->size &&
            firstArea <= secondArea && secondBlockinessNoWorse && secondBlurringNoWorse;

        if(firstAtLeastAsGood && !secondAtLeastAsGood)
            SuggestKeepFirst(pResult, canRename, isFirstInDeletePath, isSecondInDeletePath);
        else if(secondAtLeastAsGood && !firstAtLeastAsGood)
            SuggestKeepSecond(pResult, canRename, isFirstInDeletePath, isSecondInDeletePath);
        else
            pResult->hint = AD_HINT_NONE;
    }
}
