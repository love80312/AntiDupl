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
#ifndef __adPixelData_h__
#define __adPixelData_h__

#include "adConfig.h"

namespace ad
{
    struct TPixelData
    {
        // Initialization order is significant.
        const size_t side;
        const size_t size;
        const size_t full;
        TUInt8* const fast;
        TUInt8* const main;
        TUInt8* const color; // 64x64 BGR thumbnail composited over white.
        TUInt8* const alpha; // 64x64 area-averaged alpha thumbnail.
        bool hasTransparency; // True only when decoded alpha contains transparency.
        bool filled;
        float average;
        float varianceSquare;
        uint64_t sum;
        uint64_t sumSquare;
        uint64_t pixelHash;

        TPixelData(size_t side_);
        TPixelData(const TPixelData& pixelData);
        ~TPixelData();

        void FillFast(int ignoreFrameWidth);
        void FillMoments();
        void Turn(TUInt8 *buffer);
        void Mirror(TUInt8 *buffer);
    };

    typedef TPixelData* TPixelDataPtr;
}

#endif/*__adPixelData_h__*/