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
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;

using AntiDupl.NET.Core;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Thread-safe, size-bounded LRU cache for decoded thumbnails.
    /// The cache owns its bitmaps; Get returns a caller-owned copy.
    /// </summary>
    public sealed class ThumbnailStorage : IDisposable
    {
        private const long MaxCacheBytes = 128L * 1024L * 1024L;

        private sealed class CacheEntry
        {
            public Bitmap Bitmap;
            public long Bytes;
            public LinkedListNode<ulong> Node;
        }

        private readonly CoreLib m_core;
        private readonly Options m_options;
        private readonly object m_sync = new object();
        private readonly Dictionary<ulong, CacheEntry> m_storage = new Dictionary<ulong, CacheEntry>();
        private readonly LinkedList<ulong> m_lru = new LinkedList<ulong>();
        private long m_cachedBytes;
        private bool m_disposed;

        public ThumbnailStorage(CoreLib core, Options options)
        {
            m_core = core;
            m_options = options;
        }

        public void Clear()
        {
            lock (m_sync)
            {
                ClearLocked();
            }
        }

        public bool Exists(CoreImageInfo imageInfo)
        {
            Size size = GetThumbnailSize(imageInfo);
            if (size.Width <= 0 || size.Height <= 0)
                return false;

            lock (m_sync)
            {
                CacheEntry entry;
                if (m_disposed || !m_storage.TryGetValue(imageInfo.id, out entry))
                    return false;

                if (entry.Bitmap == null || entry.Bitmap.Width != size.Width || entry.Bitmap.Height != size.Height)
                {
                    RemoveLocked(imageInfo.id, entry);
                    return false;
                }

                TouchLocked(entry);
                return true;
            }
        }

        /// <summary>
        /// Returns an independently-owned bitmap. The caller must dispose it.
        /// </summary>
        public Bitmap Get(CoreImageInfo imageInfo)
        {
            Size size = GetThumbnailSize(imageInfo);
            if (size.Width <= 0 || size.Height <= 0 || m_core == null || imageInfo == null)
                return null;

            lock (m_sync)
            {
                if (m_disposed)
                    return null;

                CacheEntry cached;
                if (m_storage.TryGetValue(imageInfo.id, out cached))
                {
                    if (cached.Bitmap != null && cached.Bitmap.Width == size.Width && cached.Bitmap.Height == size.Height)
                    {
                        TouchLocked(cached);
                        return CloneBitmap(cached.Bitmap);
                    }
                    RemoveLocked(imageInfo.id, cached);
                }
            }

            Bitmap loaded = LoadBitmap(imageInfo, size);
            if (loaded == null)
                return null;

            lock (m_sync)
            {
                if (m_disposed)
                {
                    loaded.Dispose();
                    return null;
                }

                CacheEntry cached;
                if (m_storage.TryGetValue(imageInfo.id, out cached))
                {
                    if (cached.Bitmap != null && cached.Bitmap.Width == size.Width && cached.Bitmap.Height == size.Height)
                    {
                        loaded.Dispose();
                        TouchLocked(cached);
                        return CloneBitmap(cached.Bitmap);
                    }
                    RemoveLocked(imageInfo.id, cached);
                }

                long bytes = GetBitmapBytes(loaded);
                if (bytes > 0 && bytes <= MaxCacheBytes)
                {
                    AddLocked(imageInfo.id, loaded, bytes);
                    return CloneBitmap(loaded);
                }

                // A bitmap larger than the cache budget is returned directly.
                // The caller owns it and the cache never retains it.
                return loaded;
            }
        }

        /// <summary>
        /// Preloads an image into the cache without creating a caller-owned copy.
        /// Images that exceed the cache budget are discarded after decoding.
        /// </summary>
        public void Warm(CoreImageInfo imageInfo)
        {
            Size size = GetThumbnailSize(imageInfo);
            if (size.Width <= 0 || size.Height <= 0 || m_core == null || imageInfo == null)
                return;

            lock (m_sync)
            {
                if (m_disposed)
                    return;

                CacheEntry cached;
                if (m_storage.TryGetValue(imageInfo.id, out cached))
                {
                    if (cached.Bitmap != null && cached.Bitmap.Width == size.Width && cached.Bitmap.Height == size.Height)
                    {
                        TouchLocked(cached);
                        return;
                    }
                    RemoveLocked(imageInfo.id, cached);
                }
            }

            Bitmap loaded = LoadBitmap(imageInfo, size);
            if (loaded == null)
                return;

            lock (m_sync)
            {
                if (m_disposed)
                {
                    loaded.Dispose();
                    return;
                }

                CacheEntry cached;
                if (m_storage.TryGetValue(imageInfo.id, out cached))
                {
                    loaded.Dispose();
                    if (cached.Bitmap != null && cached.Bitmap.Width == size.Width && cached.Bitmap.Height == size.Height)
                        TouchLocked(cached);
                    else
                        RemoveLocked(imageInfo.id, cached);
                    return;
                }

                long bytes = GetBitmapBytes(loaded);
                if (bytes > 0 && bytes <= MaxCacheBytes)
                    AddLocked(imageInfo.id, loaded, bytes);
                else
                    loaded.Dispose();
            }
        }

        private Bitmap LoadBitmap(CoreImageInfo imageInfo, Size size)
        {
            try
            {
                return BitmapWorker.LoadBitmap(m_core, size, imageInfo.path);
            }
            catch (Exception exception)
            {
                Trace.TraceWarning("Thumbnail decode failed for '{0}': {1}", imageInfo?.path, exception);
                return null;
            }
        }

        private static Bitmap CloneBitmap(Bitmap bitmap)
        {
            try
            {
                return bitmap == null ? null : new Bitmap(bitmap);
            }
            catch (Exception exception)
            {
                Trace.TraceWarning("A cached thumbnail could not be cloned: {0}", exception);
                return null;
            }
        }

        private static long GetBitmapBytes(Bitmap bitmap)
        {
            if (bitmap == null || bitmap.Width <= 0 || bitmap.Height <= 0)
                return 0;

            return (long)bitmap.Width * (long)bitmap.Height * 4L;
        }

        private void AddLocked(ulong id, Bitmap bitmap, long bytes)
        {
            MakeRoomLocked(bytes);

            CacheEntry entry = new CacheEntry();
            entry.Bitmap = bitmap;
            entry.Bytes = bytes;
            entry.Node = m_lru.AddLast(id);
            m_storage[id] = entry;
            m_cachedBytes += bytes;
        }

        private void MakeRoomLocked(long incomingBytes)
        {
            while (m_cachedBytes > MaxCacheBytes - incomingBytes && m_lru.First != null)
            {
                ulong oldestId = m_lru.First.Value;
                CacheEntry oldest;
                if (m_storage.TryGetValue(oldestId, out oldest))
                    RemoveLocked(oldestId, oldest);
                else
                    m_lru.RemoveFirst();
            }
        }

        private void TouchLocked(CacheEntry entry)
        {
            if (entry == null || entry.Node == null)
                return;

            m_lru.Remove(entry.Node);
            entry.Node = m_lru.AddLast(entry.Node.Value);
        }

        private void RemoveLocked(ulong id, CacheEntry entry)
        {
            m_storage.Remove(id);
            if (entry != null)
            {
                if (entry.Node != null)
                    m_lru.Remove(entry.Node);
                m_cachedBytes -= entry.Bytes;
                if (entry.Bitmap != null)
                    entry.Bitmap.Dispose();
                entry.Bitmap = null;
                entry.Node = null;
                entry.Bytes = 0;
            }
        }

        private void ClearLocked()
        {
            foreach (KeyValuePair<ulong, CacheEntry> pair in m_storage)
            {
                if (pair.Value != null && pair.Value.Bitmap != null)
                {
                    pair.Value.Bitmap.Dispose();
                    pair.Value.Bitmap = null;
                }
            }
            m_storage.Clear();
            m_lru.Clear();
            m_cachedBytes = 0;
        }

        private Size GetThumbnailSize(CoreImageInfo imageInfo)
        {
            if (imageInfo == null || imageInfo.width == 0 || imageInfo.height == 0 || m_options == null)
                return Size.Empty;

            Size sizeMax = m_options.resultsOptions.thumbnailSizeMax;
            if (sizeMax.Width <= 0 || sizeMax.Height <= 0)
                return Size.Empty;

            double scaleX = (double)sizeMax.Width / imageInfo.width;
            double scaleY = (double)sizeMax.Height / imageInfo.height;
            double scale = Math.Min(scaleX, scaleY);
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0)
                return Size.Empty;

            int width = Math.Max(1, Math.Min(sizeMax.Width, (int)Math.Round(imageInfo.width * scale)));
            int height = Math.Max(1, Math.Min(sizeMax.Height, (int)Math.Round(imageInfo.height * scale)));
            return new Size(width, height);
        }

        public void Dispose()
        {
            lock (m_sync)
            {
                if (m_disposed)
                    return;
                m_disposed = true;
                ClearLocked();
            }
            GC.SuppressFinalize(this);
        }
    }
}
