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
#ifndef __adThreads_h__
#define __adThreads_h__

#include <atomic>
#include "adConfig.h"

namespace ad
{
    class TThread
    {
    public:
        class TStatus
        {
        protected:
            std::atomic<bool> m_stopped;
        public:
            TStatus() : m_stopped(false) {}

            virtual void Reset() { m_stopped.store(false, std::memory_order_release); }
            virtual void Stop() { m_stopped.store(true, std::memory_order_release); }
            bool Stopped() const { return m_stopped.load(std::memory_order_acquire); }
        };

        class TTask
        {
            TStatus *m_pStatus;
        public:
            TTask(TStatus *pStatus) : m_pStatus(pStatus) {}
            virtual ~TTask() {}

            TStatus* Status() const { return m_pStatus; }
            virtual void Work() = 0;
        };

    private:
        static unsigned __stdcall Task(void *pThis);
        void CreateThread();

        unsigned int m_id;
        HANDLE m_handle;

        enum TType
        {
            TASK,
            FUNCTION,
            METHOD
        } m_type;

        TTask *m_pTask;
        void (*m_pFunction)(void*);
        void *m_pData;

        class TStubObject {};
        TStubObject *m_pObject;
        void (TStubObject::*m_pMethod)();

    public:
        // Construction only initializes state. Call Start() after the object is fully constructed.
        TThread(TTask *pTask);
        TThread(void (*pFunction)(void*), void *pData);

        template <class T>
        TThread(T *pObject, void(T::*pMethod)())
            : m_id(0),
              m_handle(NULL),
              m_type(METHOD),
              m_pTask(NULL),
              m_pFunction(NULL),
              m_pData(NULL),
              m_pObject((TStubObject*)pObject),
              m_pMethod(*((void (TStubObject::**)())&pMethod))
        {
            // Do not launch a thread from a constructor: the worker could observe
            // this object before its lifetime has fully begun.
        }

        ~TThread();

        // Starts the thread once; safe to call again after a successful start.
        bool Start();
        // Compatibility alias for Start() for older call sites.
        bool Resume();
        // Suspending a worker is disabled because it prevents cooperative shutdown.
        bool Suspend();
        // Requests cooperative shutdown. A timeout returns false; the thread is never forcibly killed.
        bool Terminate(unsigned int exitCode = 1, unsigned int waitTime = 100);

        HANDLE Handle() const { return m_handle; }
        unsigned int Id() const { return m_id; }

        bool Active() const;
        bool Valid() const { return m_handle != NULL; }
        bool SetPriority(int priority);

        static void Exit(unsigned int exitCode);
        static unsigned int CurrentId();
    };

    class TCriticalSection
    {
        CRITICAL_SECTION m_CS;
    public:
        class TLocker
        {
            TCriticalSection *m_pCS;
        public:
            TLocker(TCriticalSection *pCS) : m_pCS(pCS) { m_pCS->Enter(); }
            ~TLocker() { m_pCS->Leave(); }
        };

        TCriticalSection() { InitializeCriticalSection(&m_CS); }
        ~TCriticalSection() { DeleteCriticalSection(&m_CS); }

        void Enter() { EnterCriticalSection(&m_CS); }
        void Leave() { LeaveCriticalSection(&m_CS); }
    };
}

#endif//__adThreads_h__
