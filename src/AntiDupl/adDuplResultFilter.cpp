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
            TEntry entry(pResult);
            if(!pResult->IsTransformGeometricallyPlausible(entry.bestTransform))
                pResult->transform = AD_TRANSFORM_UNCERTAIN;
            m_map.insert(std::make_pair(TKey(pResult), entry));
            return false;
        }

        TEntry& entry = it->second;
        const double bestDifference = entry.result->difference;
        if(pResult->difference < bestDifference)
        {
            // Similarity remains the primary ranking rule: the lowest
            // difference wins, even when its direction later proves
            // geometrically implausible. In that case we report uncertainty
            // instead of silently substituting a worse-scoring angle.
            entry.bestTransform = pResult->transform;
            entry.ambiguous = false;
            entry.result->difference = pResult->difference;
        }
        else if(pResult->difference == bestDifference &&
            pResult->transform != entry.bestTransform)
        {
            const bool candidatePlausible =
                pResult->IsTransformGeometricallyPlausible(pResult->transform);
            const bool bestPlausible =
                entry.result->IsTransformGeometricallyPlausible(entry.bestTransform);

            // Exact score ties can be resolved only when the source geometry
            // supports one candidate and rejects the other. If both remain
            // geometrically possible, the angle is genuinely ambiguous.
            if(candidatePlausible && !bestPlausible)
            {
                entry.bestTransform = pResult->transform;
                entry.ambiguous = false;
            }
            else if(candidatePlausible == bestPlausible && candidatePlausible)
            {
                entry.ambiguous = true;
            }
        }

        if(entry.ambiguous ||
            !entry.result->IsTransformGeometricallyPlausible(entry.bestTransform))
        {
            entry.result->transform = AD_TRANSFORM_UNCERTAIN;
        }
        else
        {
            entry.result->transform = entry.bestTransform;
        }
        return true;
    }
}
