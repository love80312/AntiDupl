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
#include "adFileUtils.h"
#include "adEngine.h"
#include "adImageData.h"
#include "adOptions.h"
#include "adStatus.h"
#include "adImageComparer.h"
#include "adDataCollector.h"
#include "adThreadManagement.h"
#include "adResult.h"
#include "adResultStorage.h"
#include "adPerformance.h"

namespace ad
{
    //-------------------------------------------------------------------------
    TThreadQueue::TThreadQueue(size_t threadId)
        :m_threadId(threadId),
        m_finish(false)
    {
        m_pQueue = new TQueue();
        m_pCS = new TCriticalSection();
    }

    TThreadQueue::~TThreadQueue()
    {
        // TThreadTask is destroyed only after its worker has been joined.
        // Keep this as a final safety net in addition to the manager's explicit drain.
        ReleasePendingGlobalBuffers();
        delete m_pQueue;
        delete m_pCS;
    }

    void TThreadQueue::Push(TImageData *pImageData, size_t threadId)
    {
        TCriticalSection::TLocker locker(m_pCS);
        TData data;
        data.data = pImageData;
        data.threadId = threadId;
        m_pQueue->push(data);
    }

    void TThreadQueue::Finish()
    {
        TCriticalSection::TLocker locker(m_pCS);
        m_finish = true;
    }

    TThreadQueue::TPop TThreadQueue::Pop(TImageData **ppImageData)
    {
        TCriticalSection::TLocker locker(m_pCS);
        if(m_pQueue->empty())
        {
            *ppImageData = NULL;
            if(m_finish)
                return FINISH;
            else 
                return WAITE;
        }
        else
        {
            TData data = m_pQueue->front();
            m_pQueue->pop();
            *ppImageData = data.data;
            if(data.threadId == m_threadId)
                return DO_OWN;
            else
                return DO_OTHER;
        }
    }

    void TThreadQueue::ReleasePendingGlobalBuffers()
    {
        TQueue pending;
        {
            TCriticalSection::TLocker locker(m_pCS);
            pending.swap(*m_pQueue);
        }

        // This runs only after all consumers have stopped. A pointer can occur
        // in multiple compare queues, but FreeGlobal() is idempotent after success.
        while (!pending.empty())
        {
            TImageData *pImageData = pending.front().data;
            pending.pop();
            if (pImageData != NULL)
                pImageData->FreeGlobal();
        }
    }
    //-------------------------------------------------------------------------
    TThreadTask::TThreadTask(TThreadType threadType,  size_t threadId, TEngine *pEngine)
        :TThread::TTask((TThread::TStatus*)pEngine->Status()),
        m_pStatus(pEngine->Status()),
        m_pEngine(pEngine),
        m_threadType(threadType),
        m_sleepInterval(DEAFAULT_THREAD_SLEEP_INTERVAL)
    {
        m_pQueue = new TThreadQueue(threadId);
    }

    TThreadTask::~TThreadTask()
    {
        delete m_pQueue; 
    }

    void TThreadTask::SetSleepInterval(TUInt32 sleepInterval)
    {
        m_sleepInterval = sleepInterval;
    }

    void TThreadTask::Work()
    {
        while(!m_pStatus->Stopped())
        {
            TImageDataPtr pImageData = NULL;

            switch(m_pQueue->Pop(&pImageData))
            {
            case TThreadQueue::DO_OTHER:
                DoOther(pImageData);
                continue;
            case TThreadQueue::DO_OWN:
                DoOwn(pImageData);
                continue;
            case TThreadQueue::WAITE:
                m_pStatus->Wait(m_threadType, m_pQueue->Id()); 
                Sleep(m_sleepInterval);
                continue;
            case TThreadQueue::FINISH:
            default: 
                return;
            }
        }
    }
    //-------------------------------------------------------------------------
    TCompareTask::TCompareTask(size_t threadId, TEngine *pEngine)
        :TThreadTask(AD_THREAD_TYPE_COMPARE, threadId, pEngine)
    {
        m_pImageComparer = CreateImageComparer(pEngine);
    }

    TCompareTask::~TCompareTask()
    {
        delete m_pImageComparer;
    }

    void TCompareTask::DoOwn(TImageData *pImageData)
    {
        m_pImageComparer->Accept(pImageData, true);
        m_pStatus->Process(AD_THREAD_TYPE_COMPARE, Queue()->Id(), pImageData->path.Original().c_str());
    }

    void TCompareTask::DoOther(TImageData *pImageData)
    {
        m_pImageComparer->Accept(pImageData, false);
    }

    //-------------------------------------------------------------------------
    TCollectTask::TCollectTask(size_t threadId, TEngine *pEngine, TCompareManager *pCompareManager)
        :TThreadTask(AD_THREAD_TYPE_COLLECT, threadId, pEngine),
        m_pCompareManager(pCompareManager)
    {
        m_pDataCollector = new TDataCollector(pEngine);
    }

    TCollectTask::~TCollectTask()
    {
        delete m_pDataCollector;
    }

    void TCollectTask::DoOwn(TImageData *pImageData)
    {
        m_pDataCollector->Fill(pImageData);
        m_pCompareManager->Add(pImageData);
        m_pStatus->Process(AD_THREAD_TYPE_COLLECT, Queue()->Id(), pImageData->path.Original().c_str());
    }
    //-------------------------------------------------------------------------
    TThreadManager::TThreadManager(TEngine *pEngine)
        :m_pEngine(pEngine),
        m_pOptions(pEngine->Options()),
        m_pThreads(NULL)
    {
    }

    TThreadManager::~TThreadManager()
    {
        // If a manager is destroyed before its normal Finish() path, request
        // cooperative cancellation and join every worker before its dependencies
        // (tasks, image storage, status and result objects) can be destroyed.
        if (m_pThreads != NULL && m_pEngine != NULL && m_pEngine->Status() != NULL)
            m_pEngine->Status()->Stop();
        Finish();
    }

    void TThreadManager::Finish()
    {
        if (m_pThreads == NULL)
            return;

        // First prevent consumers from waiting for more work.
        for (TThreads::iterator i = m_pThreads->begin(); i != m_pThreads->end(); ++i)
        {
            if (i->task != NULL)
                i->task->Queue()->Finish();
        }

        // Join every worker before touching queued TImageData objects. Compare
        // queues can contain the same pointer in several queues; draining only
        // after all workers have stopped avoids racing an active consumer.
        for (TThreads::iterator i = m_pThreads->begin(); i != m_pThreads->end(); ++i)
        {
            if (i->thread != NULL)
            {
                HANDLE handle = i->thread->Handle();
                if (handle != NULL)
                    WaitForSingleObject(handle, INFINITE);
            }
        }

        // On cancellation, Work() exits as soon as Stopped() becomes true and
        // leaves remaining queue nodes untouched. Release each pending HGLOBAL
        // now, which also returns its reserved input-memory budget.
        for (TThreads::iterator i = m_pThreads->begin(); i != m_pThreads->end(); ++i)
        {
            if (i->task != NULL)
                i->task->Queue()->ReleasePendingGlobalBuffers();
        }

        // All consumers are joined and all queue-owned buffers are released.
        for (TThreads::iterator i = m_pThreads->begin(); i != m_pThreads->end(); ++i)
        {
            delete i->thread;
            i->thread = NULL;
            delete i->task;
            i->task = NULL;
        }

        delete m_pThreads;
        m_pThreads = NULL;
    }

    bool TThreadManager::SetPriority(int priority)
    {
        if (m_pThreads == NULL)
            return false;

        bool result = true;
        for (TThreads::iterator it = m_pThreads->begin(); it != m_pThreads->end(); ++it)
            if (it->thread != NULL)
                result = it->thread->SetPriority(priority) && result;
        return result;
    }

    void TThreadManager::SetSleepInterval(TUInt32 sleepInterval)
    {
        if (m_pThreads == NULL)
            return;
        for (TThreads::iterator it = m_pThreads->begin(); it != m_pThreads->end(); ++it)
            if (it->task != NULL)
                it->task->SetSleepInterval(sleepInterval);
    }

    size_t TThreadManager::GetProcessorCount()
    {
        SYSTEM_INFO systemInfo;
        GetSystemInfo(&systemInfo); 
        return (size_t)systemInfo.dwNumberOfProcessors;
    }
    //-------------------------------------------------------------------------
    TCompareManager::TCompareManager(TEngine *pEngine)
        :TThreadManager(pEngine)
    {
        m_pCS = new TCriticalSection();
    }

    TCompareManager::~TCompareManager()
    {
        delete m_pCS;
    }

    void TCompareManager::Start(size_t imageCount)
    {
        if (m_pEngine->Status()->Stopped())
            return;

        size_t threadCount;
        if (m_pOptions->advanced.compareThreadCount <= 0)
            threadCount = DefaultThreadCount(imageCount);
        else
            threadCount = m_pOptions->advanced.compareThreadCount;

        const size_t processorCount = GetProcessorCount();
        const size_t safeThreadLimit = processorCount == 0 ? 1 : (processorCount < 4 ? processorCount : 4);
        if (threadCount == 0)
            threadCount = 1;
        if (threadCount > safeThreadLimit)
            threadCount = safeThreadLimit;

        try
        {
            m_pThreads = new TThreads(threadCount);
        }
        catch (...)
        {
            m_pEngine->Status()->Stop();
            return;
        }
        for (TThreads::iterator it = m_pThreads->begin(); it != m_pThreads->end(); ++it)
        {
            it->task = NULL;
            it->thread = NULL;
        }

        m_pEngine->Status()->SetThreadCount(AD_THREAD_TYPE_COMPARE, threadCount);
        for (size_t i = 0; i < threadCount; ++i)
        {
            TThread & entry = m_pThreads->at(i);
            try
            {
                entry.task = new TCompareTask(i, m_pEngine);
                entry.thread = new ad::TThread(entry.task);
                if (!entry.thread->Start() || !entry.thread->Valid())
                {
                    m_pEngine->Status()->Stop();
                    Finish();
                    return;
                }
            }
            catch (...)
            {
                m_pEngine->Status()->Stop();
                Finish();
                return;
            }
        }

        m_addCounter = 0;
    }

    void TCompareManager::Add(TImageData *pImageData)
    {
        if (m_pThreads == NULL || m_pThreads->empty() || m_pEngine->Status()->Stopped())
            return;
        if(CanCompare(pImageData))
        {
            TCriticalSection::TLocker locker(m_pCS);
            size_t threadId = m_addCounter%m_pThreads->size();
            for(TThreads::iterator i = m_pThreads->begin(); i != m_pThreads->end(); i++)
                i->task->Queue()->Push(pImageData, threadId);
            m_pEngine->Status()->Assign(AD_THREAD_TYPE_COMPARE, threadId);
            m_addCounter++;
        }
    }

    size_t TCompareManager::DefaultThreadCount(size_t imageCount)
    {
        size_t threadCountMax = GetProcessorCount();
        if(imageCount > (size_t)LARGE_IMAGE_COLLECTION_SIZE_MIN || m_pOptions->compare.transformedImage == TRUE)
            return threadCountMax;
        else
            return Simd::Max((size_t)1, threadCountMax/2);
    }

    bool TCompareManager::CanCompare(TImageData *pImageData) const
    {
		const adCompareOptions & compare = m_pOptions->compare;
        return 
            compare.checkOnEquality == TRUE && pImageData->type > AD_IMAGE_NONE &&
            pImageData->width >= (TUInt32)compare.minimalImageSize && pImageData->width <= (TUInt32)compare.maximalImageSize &&
            pImageData->height >= (TUInt32)compare.minimalImageSize && pImageData->height <= (TUInt32)compare.maximalImageSize;
    }
    //-------------------------------------------------------------------------
    TCollectManager::TCollectManager(TEngine *pEngine, TCompareManager* pCompareManager)
        :TThreadManager(pEngine),
        m_pCompareManager(pCompareManager)
    {
    }

    void TCollectManager::Start()
    {
        if (m_pEngine->Status()->Stopped())
            return;

        size_t threadCount;
        if (m_pOptions->advanced.collectThreadCount <= 0)
            threadCount = DefaultThreadCount();
        else
            threadCount = m_pOptions->advanced.collectThreadCount;

        const size_t processorCount = GetProcessorCount();
        const size_t safeThreadLimit = processorCount == 0 ? 1 : (processorCount < 4 ? processorCount : 4);
        if (threadCount == 0)
            threadCount = 1;
        if (threadCount > safeThreadLimit)
            threadCount = safeThreadLimit;

        try
        {
            m_pThreads = new TThreads(threadCount);
        }
        catch (...)
        {
            m_pEngine->Status()->Stop();
            return;
        }
        for (TThreads::iterator it = m_pThreads->begin(); it != m_pThreads->end(); ++it)
        {
            it->task = NULL;
            it->thread = NULL;
        }

        m_pEngine->Status()->SetThreadCount(AD_THREAD_TYPE_COLLECT, threadCount);
        for (size_t i = 0; i < threadCount; ++i)
        {
            TThread & entry = m_pThreads->at(i);
            try
            {
                entry.task = new TCollectTask(i, m_pEngine, m_pCompareManager);
                entry.thread = new ad::TThread(entry.task);
                if (!entry.thread->Start() || !entry.thread->Valid())
                {
                    m_pEngine->Status()->Stop();
                    Finish();
                    return;
                }
            }
            catch (...)
            {
                m_pEngine->Status()->Stop();
                Finish();
                return;
            }
        }

        m_addCounter = 0;
    }

    void TCollectManager::Add(TImageData *pImageData)
    {
        if (m_pThreads == NULL || m_pThreads->empty() || m_pEngine->Status()->Stopped())
            return;
        if(pImageData->DefectCheckingNeed(m_pOptions) || pImageData->PixelDataFillingNeed(m_pOptions) || pImageData->crc32c == 0)
        {
            // TImageData objects are reused between scans. Never overwrite a
            // previous HGLOBAL before confirming that it has been released.
            if (pImageData->hGlobal != NULL)
            {
                pImageData->FreeGlobal();
                if (pImageData->hGlobal != NULL)
                {
                    m_pEngine->Status()->Stop();
                    return;
                }
            }

            pImageData->hGlobal = LoadFileToMemory(
                pImageData->path.Original().c_str(), &pImageData->hGlobalSize);
            size_t threadId = GetThreadId();
            if (m_pEngine->Status()->Stopped())
            {
                pImageData->FreeGlobal();
                return;
            }

            try
            {
                m_pThreads->at(threadId).task->Queue()->Push(pImageData, threadId);
            }
            catch (...)
            {
                // If queue allocation fails, ownership never reaches a worker.
                // Release the buffer and reserved input-memory budget here.
                pImageData->FreeGlobal();
                m_pEngine->Status()->Stop();
                return;
            }
            m_pEngine->Status()->Assign(AD_THREAD_TYPE_COLLECT, threadId);
        }
        else
        {
			TDefectType defect = pImageData->GetDefect(m_pOptions);
			if(defect > AD_DEFECT_NONE)
				m_pEngine->Result()->AddDefectImage(pImageData, defect);
            pImageData->FillOther(m_pOptions);
            m_pCompareManager->Add(pImageData);
        }
    }

    size_t TCollectManager::DefaultThreadCount()
    {
        size_t threadCountMax = GetProcessorCount();
#ifdef AD_TURBO_JPEG_ENABLE
        return Simd::Max((size_t)1, threadCountMax / 2);
#else
        return Simd::Min(Simd::Max((size_t)2, threadCountMax - 1), threadCountMax);
#endif
    }
    
    size_t TCollectManager::GetThreadId() const
    {
        AD_FUNCTION_PERFORMANCE_TEST
        size_t threadId = 0;
        while(!m_pEngine->Status()->Stopped())
        {
            size_t sizeMin = COLLECT_THREAD_QUEUE_SIZE_MAX;
            for(TThreads::iterator it = m_pThreads->begin(); it != m_pThreads->end(); it++)
            {
                if(it->task->Queue()->Size() < sizeMin)
                {
                    sizeMin = it->task->Queue()->Size();
                    threadId = it->task->Queue()->Id();
                }
            }
            if(sizeMin < COLLECT_THREAD_QUEUE_SIZE_MAX)
                break;
            m_pEngine->Status()->Wait(AD_THREAD_TYPE_MAIN, 0); 
            ::Sleep(DEAFAULT_THREAD_SLEEP_INTERVAL);
        }
        return threadId;
    }
    //-------------------------------------------------------------------------
}
