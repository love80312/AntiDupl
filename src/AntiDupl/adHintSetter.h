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
#ifndef __adHintSetter_h__
#define __adHintSetter_h__

#include "adConfig.h"

namespace ad
{
    struct TOptions;
    struct TResult;

    // Base class for result hint strategies.
    class THintSetter
    {
    protected:
        TOptions *m_pOptions;

    public:
        explicit THintSetter(TOptions *pOptions);
        virtual void Execute(TResult *pResult, bool canRename) const;
    };

    // Rule-based hint strategy. Instances are intentionally scoped to one
    // hint-refresh operation so option-derived thresholds cannot become stale
    // and no process-wide singleton can retain an obsolete TOptions pointer.
    class THintSetter_Algorithm : public THintSetter
    {
    private:
        double m_autoDeleteThresholdDifference;
        adInt32 m_blockinessThreshold;

    public:
        explicit THintSetter_Algorithm(TOptions *pOptions);
        virtual void Execute(TResult *pResult, bool canRename) const;
    };
}

#endif/*__adHintSetter_h__*/
