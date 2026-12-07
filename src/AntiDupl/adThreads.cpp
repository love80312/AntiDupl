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
#include <process.h>

#include "adThreads.h"

namespace ad
{
    //-------------------------------------------------------------------------
    unsigned __stdcall TThread::Task(void *pThis)
    {
        TThread *pThread = (TThread*)pThis;
        if (pThread == NULL)
            return 1;

        try
        {
            switch (pThread->m_type)
            {
            case TASK:
                if (pThread->m_pTask != NULL)
                    pThread->m_pTask->Work();
                break;
            case FUNCTION:
                if (pThread->m_pFunction != NULL)
                    pThread->m_pFunction(pThread->m_pData);
                break;
            case METHOD:
                if (pThread->m_pObject != NULL && pThread->m_pMethod != NULL)
                    (pThread->m_pObject->*pThread->m_pMethod)();
                break;
            }
        }
        catch (...)
        {
            if (pThread->m_type == TASK && pThread->m_pTask != NULL && pThread->m_pTask->Status() != NULL)
                pThread->m_pTask->Status()->Stop();
            return 1;
        }

        return 0;
    }

    void TThread::CreateThread()
    {
        m_id = 0;
        // Called only by Start(), after the TThread object's constructor has returned.
        m_handle = (HANDLE)_beginthreadex(NULL, 0, TThread::Task, this, 0, &m_id);
        if (m_handle == NULL)
            m_id = 0;
    }

    TThread::TThread(TTask *pTask)
        : m_id(0),
          m_handle(NULL),
          m_type(TASK),
          m_pTask(pTask),
          m_pFunction(NULL),
          m_pData(NULL),
          m_pObject(NULL),
          m_pMethod(NULL)
    {
        // The owner starts the worker explicitly after storing this object.
    }

    TThread::TThread(void (*pFunction)(void*), void *pData)
        : m_id(0),
          m_handle(NULL),
          m_type(FUNCTION),
          m_pTask(NULL),
          m_pFunction(pFunction),
          m_pData(pData),
          m_pObject(NULL),
          m_pMethod(NULL)
    {
        // The caller starts the worker explicitly after construction.
    }

    TThread::~TThread()
    {
        if (m_handle != NULL)
        {
            if (Active())
                Terminate(1, INFINITE);

            // A thread must finish before its TThread object or task data can be destroyed.
            // Waiting is deliberately preferred over force-termination APIs, which can
            // leave locks held and heap/CRT state corrupted.
            WaitForSingleObject(m_handle, INFINITE);
            CloseHandle(m_handle);
            m_handle = NULL;
        }
    }

    bool TThread::Start()
    {
        if (m_handle != NULL)
            return true;

        CreateThread();
        return m_handle != NULL;
    }

    bool TThread::Resume()
    {
        return Start();
    }

    bool TThread::Suspend()
    {
        // Suspending a worker can prevent it from observing the cooperative
        // stop request and make safe destruction wait forever.
        return false;
    }

    bool TThread::Terminate(unsigned int exitCode, unsigned int waitTime)
    {
        (void)exitCode; // Retained for source compatibility; cooperative shutdown preserves the thread's exit path.
        if (m_handle == NULL)
            return false;

        if (m_type == TASK && m_pTask != NULL && m_pTask->Status() != NULL)
            m_pTask->Status()->Stop();

        DWORD waitResult = WaitForSingleObject(m_handle, (DWORD)waitTime);
        return waitResult == WAIT_OBJECT_0;
    }

    bool TThread::Active() const
    {
        if (m_handle == NULL)
            return false;

        DWORD exitCode = 0;
        if (!GetExitCodeThread(m_handle, &exitCode))
            return false;
        return exitCode == STILL_ACTIVE;
    }

    bool TThread::SetPriority(int priority)
    {
        return m_handle != NULL && SetThreadPriority(m_handle, priority) != FALSE;
    }

    void TThread::Exit(unsigned int exitCode)
    {
        _endthreadex(exitCode);
    }

    unsigned int TThread::CurrentId()
    {
        return ::GetCurrentThreadId();
    }
    //-------------------------------------------------------------------------
}
