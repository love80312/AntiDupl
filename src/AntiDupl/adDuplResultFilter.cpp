/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar.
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
#include "adDuplResultFilter.h"

namespace ad
{
    TDuplResultFilter::TKey::TKey(TResult* pResult)
        :first(pResult->first),
        second(pResult->second)
    {
        if(first > second)
            std::swap(first, second);
    }

    bool TDuplResultFilter::TKey::operator < (const TKey& key) const
    {
        if(first < key.first)
            return true;
        if(first > key.first)
            return false;
        return second < key.second;
    }

    void TDuplResultFilter::Clear()
    {
        m_map.clear();
    }

    bool TDuplResultFilter::AlreadyHas(TResult *pResult)
    {
        TMap::iterator it = m_map.find(TKey(pResult));
        if(it == m_map.end())
        {
            const TTransformType initialTransform = pResult->transform;
            TEntry entry(pResult);
            if(!pResult->IsTransformGeometricallyPlausible(initialTransform))
                pResult->transform = AD_TRANSFORM_UNCERTAIN;
            m_map.insert(std::make_pair(TKey(pResult), entry));
            return false;
        }

        TEntry& entry = it->second;
        const int candidateTransform = static_cast<int>(pResult->transform);
        if(candidateTransform >= AD_TRANSFORM_TURN_0 &&
            candidateTransform < AD_TRANSFORM_SIZE &&
            pResult->difference < entry.transformDifferences[candidateTransform])
        {
            entry.transformDifferences[candidateTransform] = pResult->difference;
        }

        // Keep the true minimum score for the pair, independently of which
        // direction can ultimately be reported with confidence.
        double bestDifference = (std::numeric_limits<double>::max)();
        for(int transform = AD_TRANSFORM_TURN_0;
            transform < AD_TRANSFORM_SIZE; ++transform)
        {
            if(entry.transformDifferences[transform] < bestDifference)
            {
                bestDifference = entry.transformDifferences[transform];
            }
        }
        if(bestDifference == (std::numeric_limits<double>::max)())
        {
            entry.result->transform = AD_TRANSFORM_UNCERTAIN;
            return true;
        }
        entry.result->difference = bestDifference;

        // PixelDifference can return zero for source-pixel-hash equality but
        // the minimum non-identical-pixel floor for a rotated copy whose source
        // hash is intentionally invalidated. Treat that known floor as score
        // resolution, not evidence that one orientation is better. Inspect all
        // near-best transforms together so the decision is independent of the
        // order in which the eight variants are tested.
        int plausibleCandidateCount = 0;
        TTransformType resolvedTransform = AD_TRANSFORM_UNCERTAIN;
        for(int transform = AD_TRANSFORM_TURN_0;
            transform < AD_TRANSFORM_SIZE; ++transform)
        {
            if(entry.transformDifferences[transform] <=
                bestDifference + TRANSFORM_DIFFERENCE_TIE_TOLERANCE)
            {
                const TTransformType candidate = static_cast<TTransformType>(transform);
                if(entry.result->IsTransformGeometricallyPlausible(candidate))
                {
                    ++plausibleCandidateCount;
                    resolvedTransform = candidate;
                }
            }
        }

        if(plausibleCandidateCount != 1)
        {
            entry.result->transform = AD_TRANSFORM_UNCERTAIN;
        }
        else
        {
            entry.result->transform = resolvedTransform;
        }
        return true;
    }
}
