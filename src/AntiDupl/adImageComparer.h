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
#ifndef __adImageComparer_h__
#define __adImageComparer_h__

#include <list>

#include "adConfig.h"

namespace ad
{
    struct TImageData;
    struct TOptions;
    class TEngine;
    class TResultStorage;
    class TImageDataStorage;
    typedef TImageData* TImageDataPtr;

    class TImageComparer
    {
    protected:
        typedef std::list<TImageDataPtr> TImageDataPtrList;
        struct Set
        {
            TImageDataPtrList valid;
            TImageDataPtrList other;
        };
        typedef std::vector<Set> Sets;
        Sets m_sets;

        TOptions *m_pOptions;
    public:
        TImageComparer(TEngine *pEngine);
        virtual ~TImageComparer();

        void Accept(TImageDataPtr pImageData, bool add);

    protected:
        virtual void Add(TImageDataPtr pImageData) = 0;
        virtual void Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform) = 0;
        virtual bool IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference);
        virtual bool ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference);
        bool PassControls(TImageDataPtr pFirst, TImageDataPtr pSecond);
        // minimumOverlapPercent is a conservative lower bound for the overlap
        // area. The default preserves the established 50-percent search rule;
        // stricter comparers can request a larger overlap before validating a
        // translated candidate with their own structural/color metrics.
        bool FindShift(TImageDataPtr pFirst, TImageDataPtr pSecond, int &dx, int &dy,
            int minimumOverlapPercent = 50);
        void AddToSet(Set &set, TImageDataPtr pImageData);
        void CompareWithSet(const Set &set, TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform);

        // The mean of the sixteen rounded fast cells, in [0,255]. Its
        // rounding error against the reduced-image mean is at most one level.
        static int GetFastMeanIndex(TImageDataPtr pImageData);
        void CompareWithFastMeanBuckets(const Sets &sets, int index, int radius,
            TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform);

        TUInt8* m_pMask;
        int m_fastThreshold;

        // Alpha is compared as a local 4x4-block RMS difference as well as the
        // selected algorithm's own metric. alphaShiftX/Y align the thumbnail
        // when the caller is evaluating a shifted-image candidate.
        double PixelDifference(TImageDataPtr pFirst, TImageDataPtr pSecond,
            double metric, int alphaShiftX = 0, int alphaShiftY = 0);

    private:
        bool IsDuplPairAny(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference);

        TResultStorage *m_pResult;
        TImageData *m_pTransformedImageData;
        TUInt8* m_pBuffer;

        int m_mainThreshold;
        int m_maxDifference;
        size_t m_mainSize;
    };

    class TImageComparer_0D : public TImageComparer
    {
    public:
        TImageComparer_0D(TEngine *pEngine);
    protected:
        virtual void Add(TImageDataPtr pImageData);
        virtual void Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform);
    };

    class TImageComparer_1D : public TImageComparer
    {
        static const int RANGE = 256;
    public:
        TImageComparer_1D(TEngine *pEngine);
    protected:
        virtual void Add(TImageDataPtr pImageData);
        virtual void Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform);
    private:
        int GetIndex(TImageDataPtr pImageData);
        int m_halfCompareRange;
    };

    class TImageComparer_3D : public TImageComparer
    {
        struct TIndex
        {
            int s;
            int x;
            int y;
        };
    public:
        TImageComparer_3D(TEngine *pEngine);
    protected:
        virtual void Add(TImageDataPtr pImageData);
        virtual void Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform);
    private:
        void GetIndex(TImageDataPtr pImageData, TIndex& index);
        int m_maxRange;
        int m_halfCompareRange;
        TIndex m_shift, m_range, m_stride;
    };

    class TImageComparer_SSIM : public TImageComparer
    {
    public:
        TImageComparer_SSIM(TEngine *pEngine);
    protected:
        virtual void Add(TImageDataPtr pImageData);
        virtual void Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform);
        virtual bool IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference);
        virtual bool ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference);

        // Conservative necessary-condition bucket radius. Specialised
        // descendants can tighten it or set it to 255 (full candidate set).
        int m_meanSearchRadius;
    private:
        double C1;
        double C2;
    };

    class TImageComparer_LocalColor : public TImageComparer
    {
    public:
        TImageComparer_LocalColor(TEngine *pEngine);
    protected:
        virtual void Add(TImageDataPtr pImageData);
        virtual void Compare(TImageDataPtr pOriginal, TImageDataPtr pTransformed, adTransformType transform);
        virtual bool IsDuplPair(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference);
        virtual bool ShiftedDifference(TImageDataPtr pFirst, TImageDataPtr pSecond, double *pDifference);
    private:
        size_t m_frameBlocks;
        uint64_t m_blockThreshold;
        int m_fastCellThreshold;
        int m_meanSearchRadius;
    };

    TImageComparer* CreateImageComparer(TEngine *pEngine);
}
#endif//__adImageComparer_h__
