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
#include "adIO.h"
#include "adPixelData.h"

namespace ad
{
    TPixelData::TPixelData(size_t side_)
        :side(side_),
        size(Simd::Square(side_)),
        full(Simd::Square(side_) + FAST_DATA_SIZE),
        fast(static_cast<TUInt8*>(SimdAllocate(full, SimdAlignment()))),
        main(fast + FAST_DATA_SIZE),
        color(static_cast<TUInt8*>(SimdAllocate(COLOR_DATA_SIZE, SimdAlignment()))),
        alpha(static_cast<TUInt8*>(SimdAllocate(COLOR_ALPHA_DATA_SIZE, SimdAlignment()))),
        hasTransparency(false),
        filled(false),
        average(0),
        varianceSquare(0),
        sum(0),
        sumSquare(0),
        pixelHash(0)
    {
        if (alpha != NULL)
            memset(alpha, 0xFF, COLOR_ALPHA_DATA_SIZE);
    }

    TPixelData::TPixelData(const TPixelData& pixelData)
        :side(pixelData.side),
        size(Simd::Square(pixelData.side)),
        full(Simd::Square(pixelData.side) + FAST_DATA_SIZE),
        fast(static_cast<TUInt8*>(SimdAllocate(full, SimdAlignment()))),
        main(fast + FAST_DATA_SIZE),
        color(static_cast<TUInt8*>(SimdAllocate(COLOR_DATA_SIZE, SimdAlignment()))),
        alpha(static_cast<TUInt8*>(SimdAllocate(COLOR_ALPHA_DATA_SIZE, SimdAlignment()))),
        hasTransparency(pixelData.hasTransparency),
        filled(false),
        average(pixelData.average),
        varianceSquare(pixelData.varianceSquare),
        sum(pixelData.sum),
        sumSquare(pixelData.sumSquare),
        pixelHash(pixelData.pixelHash)
    {
        if (alpha != NULL)
            memset(alpha, 0xFF, COLOR_ALPHA_DATA_SIZE);
        if(pixelData.filled)
        {
            memcpy(fast, pixelData.fast, full);
            memcpy(color, pixelData.color, COLOR_DATA_SIZE);
            memcpy(alpha, pixelData.alpha, COLOR_ALPHA_DATA_SIZE);
            filled = true;
        }
    }

    TPixelData::~TPixelData()
    {
        SimdFree((void*)fast);
        SimdFree((void*)color);
        SimdFree((void*)alpha);
    }

    // Rotate a square interleaved image 90 degrees counter-clockwise in place.
    // This is equivalent to the former out-of-place mapping:
    // destination(n - 1 - x, y) = source(y, x).
    // Rotating the small colour/alpha thumbnails in place avoids allocating
    // and copying a temporary vector for each transform candidate.
    static void RotateSquareCounterClockwise(TUInt8 *data, size_t side, size_t channels)
    {
        for (size_t y = 0; y < side; ++y)
        {
            for (size_t x = y + 1; x < side; ++x)
            {
                const size_t first = (y * side + x) * channels;
                const size_t second = (x * side + y) * channels;
                for (size_t channel = 0; channel < channels; ++channel)
                    std::swap(data[first + channel], data[second + channel]);
            }
        }

        for (size_t y = 0; y < side / 2; ++y)
        {
            const size_t oppositeY = side - 1 - y;
            for (size_t x = 0; x < side; ++x)
            {
                const size_t first = (y * side + x) * channels;
                const size_t second = (oppositeY * side + x) * channels;
                for (size_t channel = 0; channel < channels; ++channel)
                    std::swap(data[first + channel], data[second + channel]);
            }
        }
    }

    // Mirror a square interleaved image horizontally in place. Each pixel's
    // channels are swapped together, preserving the original BGR ordering.
    static void MirrorSquareHorizontally(TUInt8 *data, size_t side, size_t channels)
    {
        for (size_t y = 0; y < side; ++y)
        {
            for (size_t x = 0; x < side / 2; ++x)
            {
                const size_t first = (y * side + x) * channels;
                const size_t second = (y * side + (side - 1 - x)) * channels;
                for (size_t channel = 0; channel < channels; ++channel)
                    std::swap(data[first + channel], data[second + channel]);
            }
        }
    }

    void TPixelData::FillMoments()
    {
        sum = 0;
        sumSquare = 0;
        SimdValueSum(main, side, side, side, &sum);
        SimdSquareSum(main, side, side, side, &sumSquare);
        const double mean = double(sum) / size;
        average = float(mean);
        varianceSquare = float(double(sumSquare) / size - mean * mean);
    }

    void TPixelData::FillFast(int ignoreFrameWidth)
    {
        size_t step = (side - 2*ignoreFrameWidth)/FAST_IMAGE_SIZE;
        size_t area = Simd::Square(step);
        size_t roundTerm = area/2;

        for(int fast_x = 0; fast_x < FAST_IMAGE_SIZE; fast_x++)
        {
            for(int fast_y = 0; fast_y < FAST_IMAGE_SIZE; fast_y++)
            {
                size_t sum = roundTerm;
                for(size_t x = ignoreFrameWidth + fast_x*step, x_end = x + step; x < x_end; x++)
                {
                    for(size_t y = ignoreFrameWidth + fast_y*step, y_end = y + step; y < y_end; y++)
                    {
                        sum += main[x*side + y];
                    }
                }
                fast[fast_x*FAST_IMAGE_SIZE + fast_y] = TUInt8(sum/area);
            }
        }
    }

    void TPixelData::Turn(TUInt8* buffer)
    {
        bool inner = false;
        if(buffer == NULL)
        {
            buffer = (TUInt8*)SimdAllocate(full, SimdAlignment());
            inner = true;
        }

        TUInt8* pMain = main;
        TUInt8* pBufferMain = buffer + FAST_DATA_SIZE;
        for(size_t new_x = 0; new_x < side; new_x++)
        {
            for(ptrdiff_t new_y = side - 1; new_y >= 0; new_y--)
            {
                pBufferMain[side*new_y + new_x] = *pMain++;
            }
        }

        TUInt8* pFast = fast;
        TUInt8* pBufferFast = buffer;
        for(int new_x = 0; new_x < FAST_IMAGE_SIZE; new_x++)
        {
            for(int new_y = FAST_IMAGE_SIZE - 1; new_y >= 0; new_y--)
            {
                pBufferFast[FAST_IMAGE_SIZE*new_y + new_x] = *pFast++;
            }
        }

        memcpy(fast, buffer, full);
        RotateSquareCounterClockwise(color, COLOR_IMAGE_SIZE, 3);
        if (hasTransparency)
            RotateSquareCounterClockwise(alpha, COLOR_IMAGE_SIZE, 1);
        pixelHash = 0;

        if(inner)
            SimdFree(buffer);
    }

    void TPixelData::Mirror(TUInt8* buffer)
    {
        bool inner = false;
        if(buffer == NULL)
        {
            buffer = (TUInt8*)SimdAllocate(full, SimdAlignment());
            inner = true;
        }

        TUInt8* pMain = main;
        TUInt8* pBufferMain = buffer + FAST_DATA_SIZE;
        for(size_t new_y = 0; new_y < side; new_y++)
        {
            for(ptrdiff_t new_x = side - 1; new_x >= 0; new_x--)
            {
                pBufferMain[side*new_y + new_x] = *pMain++;
            }
        }

        TUInt8* pFast= fast;
        TUInt8* pBufferFast = buffer;
        for(int new_y = 0; new_y < FAST_IMAGE_SIZE; new_y++)
        {
            for(int new_x = FAST_IMAGE_SIZE - 1; new_x >= 0; new_x--)
            {
                pBufferFast[FAST_IMAGE_SIZE*new_y + new_x] = *pFast++;
            }
        }

        memcpy(fast, buffer, full);
        MirrorSquareHorizontally(color, COLOR_IMAGE_SIZE, 3);
        if (hasTransparency)
            MirrorSquareHorizontally(alpha, COLOR_IMAGE_SIZE, 1);
        pixelHash = 0;

        if(inner)
            SimdFree(buffer);
    }
}
