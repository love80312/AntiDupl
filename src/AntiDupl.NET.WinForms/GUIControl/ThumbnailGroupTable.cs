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
using System.Threading;
using System.Windows.Forms;

using AntiDupl.NET.Core;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Таблица групп.
    /// </summary>
    public class ThumbnailGroupTable : Panel
    {
        private CoreLib m_core;
        private AntiDupl.NET.WinForms.Options m_options;
        private CoreGroup[] m_groups;
        private int m_maxGroupIndex = -1;
        private MainSplitContainer m_mainSplitContainer;

        private ThumbnailStorage m_thumbnailStorage = null;
        private volatile bool m_abortUpdateThumbnailsThread = false;
        private volatile int m_updateThumbnailsGeneration;
        private Thread m_updateThumbnailsThread = null;

        private ThumbnailGroupPanel[] m_thumbnailGroupPanels;
        private bool m_changeControls = true;
        private DateTime m_lastUpdate = DateTime.Now;
        private bool m_disposing;

        public delegate void CurrentThumbnailChangedHandler(CoreGroup group, int index);
        public event CurrentThumbnailChangedHandler OnCurrentThumbnailChanged;

        public ThumbnailGroupTable(CoreLib core, AntiDupl.NET.WinForms.Options options, MainSplitContainer mainSplitContainer)
        {
            m_core = core;
            m_options = options;
            m_mainSplitContainer = mainSplitContainer;
            m_thumbnailStorage = new ThumbnailStorage(m_core, m_options);
            InitializeComponents();
        }

        private void InitializeComponents()
        {
            Location = new Point(0, 0);
            Dock = DockStyle.Fill;
            AutoScroll = true;
            DoubleBuffered = true;
            BackColor = Color.Transparent;
            MouseEnter += new EventHandler(OnMouseEnter);
        }

        public void UpdateGroups()
        {
            UpdateThumbnailsStop();
            GetGroups();
            UpdateControls();
            UpdateThumbnailsStart();
            Invalidate();
        }

        public void ClearGroups()
        {
            UpdateThumbnailsStop();
            DisposeGroupPanels();
            if (m_thumbnailStorage != null)
                m_thumbnailStorage.Clear();
            m_groups = new CoreGroup[0];
            m_maxGroupIndex = -1;
            AutoScrollMinSize = Size.Empty;
        }

        private void DisposeGroupPanels()
        {
            if (m_thumbnailGroupPanels != null)
            {
                for (int i = 0; i < m_thumbnailGroupPanels.Length; ++i)
                {
                    ThumbnailGroupPanel panel = m_thumbnailGroupPanels[i];
                    m_thumbnailGroupPanels[i] = null;
                    if (panel != null)
                    {
                        Controls.Remove(panel);
                        panel.Dispose();
                    }
                }
                m_thumbnailGroupPanels = null;
            }

            // Also dispose any child control that was added before the array was initialized.
            while (Controls.Count > 0)
            {
                Control control = Controls[0];
                Controls.RemoveAt(0);
                control.Dispose();
            }
        }

        /// <summary>
        /// Получаем из списка результатов группы и назначаем их скрытому полю m_groups.
        /// </summary>
        private void GetGroups()
        {
            uint groupSize = m_core.GetGroupSize();
            if (groupSize == 0)
            {
                m_groups = new CoreGroup[0];
                m_maxGroupIndex = -1;
                return;
            }

            m_groups = m_core.GetGroup(0, groupSize);
            m_maxGroupIndex = 0;
            int groupSizeMax = 0;
            for (int i = 0; i < m_groups.Length; ++i)
            {
                if (m_groups[i].images.Length > groupSizeMax)
                {
                    groupSizeMax = m_groups[i].images.Length;
                    m_maxGroupIndex = i;
                }
            }
        }

        /// <summary>
        /// Устанавливаем размеры таблицы.
        /// </summary>
        private void UpdateControls()
        {
            SuspendDrawing(this);
            try
            {
                DisposeGroupPanels();
                int width = Padding.Horizontal;
                int height = Padding.Vertical;

                if (m_groups != null && m_groups.Length > 0)
                {
                    m_thumbnailGroupPanels = new ThumbnailGroupPanel[m_groups.Length];
                    AddGroupPanel(0);

                    if (m_groups.Length > 1)
                        AddGroupPanel(m_groups.Length - 1);

                    if (m_maxGroupIndex != 0 && m_maxGroupIndex != m_groups.Length - 1)
                        AddGroupPanel(m_maxGroupIndex);

                    ThumbnailGroupPanel maxPanel = m_thumbnailGroupPanels[m_maxGroupIndex];
                    height += (maxPanel.Height + maxPanel.Margin.Vertical) * m_groups.Length;
                    width += maxPanel.Width + maxPanel.Margin.Horizontal;
                }

                AutoScrollMinSize = new Size(width, height);
                RefreshVisibleThumbnails();
            }
            finally
            {
                ResumeDrawing(this);
            }
        }

        /// <summary>
        /// Это первая или последняя группа.
        /// </summary>
        private bool IsSpecial(int index)
        {
            return m_groups != null && m_groups.Length > 0 &&
                (index == 0 || index == m_groups.Length - 1 || index == m_maxGroupIndex);
        }

        private int GetVisibleGroupIndexMin()
        {
            int height = m_thumbnailGroupPanels[0].Height + m_thumbnailGroupPanels[0].Margin.Vertical;
            if (height <= 0)
                return 0;
            int index = (int)Math.Floor((-AutoScrollPosition.Y - Padding.Top) / (double)height);
            return Math.Max(0, index);
        }

        private int GetVisibleGroupIndexMax()
        {
            int height = m_thumbnailGroupPanels[0].Height + m_thumbnailGroupPanels[0].Margin.Vertical;
            if (height <= 0)
                return 0;
            int index = (int)Math.Ceiling((ClientSize.Height - AutoScrollPosition.Y - Padding.Top) / (double)height);
            // The method returns an exclusive upper bound for the visible range.
            return Math.Min(m_groups.Length, index);
        }

        /// <summary>
        /// Создаем и добавляем панель с группой изображений.
        /// </summary>
        private void AddGroupPanel(int index)
        {
            if (m_thumbnailGroupPanels == null || index < 0 || index >= m_thumbnailGroupPanels.Length ||
                m_thumbnailGroupPanels[index] != null || m_groups == null)
                return;

            ThumbnailGroupPanel groupPanel = new ThumbnailGroupPanel(m_core, m_options, m_groups[index], this);
            groupPanel.Location = new Point(
                Padding.Left + groupPanel.Margin.Left + AutoScrollPosition.X,
                Padding.Top + groupPanel.Margin.Top + AutoScrollPosition.Y + (groupPanel.Height + groupPanel.Margin.Vertical) * index);

            // Group panels may be created off-screen for layout measurement.
            // Thumbnails are loaded only when the group enters the visible range.
            m_thumbnailGroupPanels[index] = groupPanel;
            Controls.Add(groupPanel);
            m_changeControls = true;
        }

        private void AddGroupPanels(int indexMin, int indexMax)
        {
            if (m_thumbnailGroupPanels == null || m_groups == null)
                return;

            List<Control> controls = new List<Control>();
            for (int i = indexMin; i < indexMax; ++i)
            {
                if (i < 0 || i >= m_thumbnailGroupPanels.Length || m_thumbnailGroupPanels[i] != null)
                    continue;

                ThumbnailGroupPanel groupPanel = new ThumbnailGroupPanel(m_core, m_options, m_groups[i], this);
                groupPanel.Location = new Point(
                    Padding.Left + groupPanel.Margin.Left + AutoScrollPosition.X,
                    Padding.Top + groupPanel.Margin.Top + AutoScrollPosition.Y + (groupPanel.Height + groupPanel.Margin.Vertical) * i);

                controls.Add(groupPanel);
                m_thumbnailGroupPanels[i] = groupPanel;
            }

            if (controls.Count > 0)
                Controls.AddRange(controls.ToArray());
        }

        /// <summary>
        /// Удаляем и освобождаем невидимую панель группы.
        /// </summary>
        private void RemoveGroupPanel(int index)
        {
            if (m_thumbnailGroupPanels == null || index < 0 || index >= m_thumbnailGroupPanels.Length ||
                m_thumbnailGroupPanels[index] == null || IsSpecial(index))
                return;

            ThumbnailGroupPanel panel = m_thumbnailGroupPanels[index];
            m_thumbnailGroupPanels[index] = null;
            Controls.Remove(panel);
            panel.Dispose();
            m_changeControls = true;
        }

        private void UpdateVisiblePanels()
        {
            if (m_thumbnailGroupPanels == null || m_thumbnailGroupPanels.Length == 0 || m_thumbnailGroupPanels[0] == null)
                return;

            int minIndex = GetVisibleGroupIndexMin();
            int maxIndex = GetVisibleGroupIndexMax();

            SuspendLayout();
            try
            {
                for (int i = 0; i < minIndex; ++i)
                    RemoveGroupPanel(i);
                for (int i = minIndex; i < maxIndex; ++i)
                {
                    AddGroupPanel(i);
                    RefreshGroupThumbnails(i);
                }
                for (int i = maxIndex; i < m_thumbnailGroupPanels.Length; ++i)
                    RemoveGroupPanel(i);
            }
            finally
            {
                ResumeLayout(true);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if ((DateTime.Now - m_lastUpdate).TotalMilliseconds < 10)
                return;

            m_lastUpdate = DateTime.Now;
            m_changeControls = false;
            UpdateVisiblePanels();

            if (m_changeControls)
                Invalidate();
            else
                base.OnPaint(e);
        }

        protected override void OnScroll(ScrollEventArgs se)
        {
            base.OnScroll(se);
            if (!m_disposing && !IsDisposed)
                RefreshVisibleThumbnails();
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            if (!m_disposing && !IsDisposed)
                RefreshVisibleThumbnails();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
        }

        public void UpdateThumbnailsStart()
        {
            if (m_disposing || m_groups == null || m_groups.Length == 0)
                return;

            UpdateThumbnailsStop();
            m_abortUpdateThumbnailsThread = false;
            int generation = m_updateThumbnailsGeneration;
            m_updateThumbnailsThread = new Thread(() => UpdateThumbnailsThread(generation));
            m_updateThumbnailsThread.IsBackground = true;
            m_updateThumbnailsThread.Name = "AntiDupl thumbnail loader";
            m_updateThumbnailsThread.Start();
        }

        public void UpdateThumbnailsStop()
        {
            // Invalidate callbacks that the old worker may already have queued
            // with BeginInvoke before its thread exits.
            ++m_updateThumbnailsGeneration;
            m_abortUpdateThumbnailsThread = true;
            Thread worker = m_updateThumbnailsThread;
            if (worker != null)
            {
                if (worker != Thread.CurrentThread)
                {
                    try
                    {
                        worker.Join();
                    }
                    catch (ThreadStateException)
                    {
                    }
                }
                m_updateThumbnailsThread = null;
            }
        }

        /// <summary>
        /// Decode and warm the bounded cache on a worker thread. Controls are only
        /// inspected or changed on the UI thread after the warm-up completes.
        /// </summary>
        private void UpdateThumbnailsThread(int generation)
        {
            try
            {
                CoreGroup[] groups = m_groups;
                if (groups == null)
                    return;

                for (int i = 0; i < groups.Length; ++i)
                {
                    if (m_abortUpdateThumbnailsThread || generation != m_updateThumbnailsGeneration)
                        return;

                    CoreGroup group = groups[i];
                    if (group == null || group.images == null)
                    {
                        Trace.TraceError("Thumbnail warm-up skipped invalid group record at index {0}.", i);
                        continue;
                    }

                    CoreImageInfo[] images = group.images;
                    for (int j = 0; j < images.Length; ++j)
                    {
                        if (m_abortUpdateThumbnailsThread || generation != m_updateThumbnailsGeneration)
                            return;
                        if (images[j] == null)
                        {
                            Trace.TraceError("Thumbnail warm-up skipped an empty image record at group {0}, index {1}.", i, j);
                            continue;
                        }
                        m_thumbnailStorage.Warm(images[j]);
                    }
                }

                if (!m_abortUpdateThumbnailsThread && generation == m_updateThumbnailsGeneration &&
                    !m_disposing && IsHandleCreated && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(new MethodInvoker(() => RefreshVisibleThumbnails(generation)));
                    }
                    catch (ObjectDisposedException)
                    {
                        // The control was disposed while the worker was finishing.
                    }
                    catch (InvalidOperationException)
                    {
                        // The control handle was destroyed while the worker was finishing.
                    }
                }
            }
            catch (Exception exception)
            {
                Trace.TraceError("Thumbnail warm-up worker failed: {0}", exception);
            }
        }

        private void RefreshGroupThumbnails(int groupIndex)
        {
            if (m_disposing || IsDisposed || m_thumbnailGroupPanels == null ||
                groupIndex < 0 || groupIndex >= m_thumbnailGroupPanels.Length || m_thumbnailStorage == null)
                return;

            ThumbnailGroupPanel groupPanel = m_thumbnailGroupPanels[groupIndex];
            if (groupPanel == null || groupPanel.IsDisposed || groupPanel.Disposing)
                return;

            // Use screen coordinates so AutoScrollPosition and nested child offsets
            // are handled consistently for both horizontal and vertical scrolling.
            Rectangle visibleScreenBounds = RectangleToScreen(ClientRectangle);
            ThumbnailPanel[] thumbnailPanels = groupPanel.ThumbnailPanels;
            for (int j = 0; j < thumbnailPanels.Length; ++j)
            {
                if (m_disposing || IsDisposed)
                    return;

                ThumbnailPanel thumbnailPanel = thumbnailPanels[j];
                if (thumbnailPanel == null || thumbnailPanel.IsDisposed)
                    continue;

                Rectangle thumbnailScreenBounds = thumbnailPanel.RectangleToScreen(thumbnailPanel.ClientRectangle);
                if (!visibleScreenBounds.IntersectsWith(thumbnailScreenBounds))
                {
                    thumbnailPanel.ReleaseThumbnail();
                    continue;
                }

                if (!thumbnailPanel.ThumbnailLoadAttempted)
                    thumbnailPanel.Thumbnail = m_thumbnailStorage.Get(thumbnailPanel.ImageInfo);
            }
        }

        private void RefreshVisibleThumbnails(int generation)
        {
            if (m_abortUpdateThumbnailsThread || generation != m_updateThumbnailsGeneration ||
                m_disposing || IsDisposed)
                return;

            RefreshVisibleThumbnails();
        }

        private void RefreshVisibleThumbnails()
        {
            if (m_disposing || IsDisposed || m_thumbnailGroupPanels == null ||
                m_thumbnailGroupPanels.Length == 0 || m_thumbnailGroupPanels[0] == null)
                return;

            // Iterate every instantiated panel, not only the vertical range. The
            // first/last/max groups are retained for layout and must also release
            // thumbnails when they move outside the viewport.
            for (int i = 0; i < m_thumbnailGroupPanels.Length; ++i)
            {
                if (m_thumbnailGroupPanels[i] != null)
                    RefreshGroupThumbnails(i);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !m_disposing)
            {
                m_disposing = true;
                UpdateThumbnailsStop();
                DisposeGroupPanels();
                if (m_thumbnailStorage != null)
                {
                    m_thumbnailStorage.Dispose();
                    m_thumbnailStorage = null;
                }
            }

            base.Dispose(disposing);
        }

        private void OnMouseEnter(object sender, EventArgs e)
        {
            Focus();
        }

        private const int WM_SETREDRAW = 0x000B;

        public static void SuspendDrawing(Control control)
        {
            if (control == null || control.IsDisposed || !control.IsHandleCreated)
                return;

            Message msgSuspendUpdate = Message.Create(control.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
            NativeWindow window = NativeWindow.FromHandle(control.Handle);
            if (window != null)
                window.DefWndProc(ref msgSuspendUpdate);
        }

        public static void ResumeDrawing(Control control)
        {
            if (control == null || control.IsDisposed || !control.IsHandleCreated)
                return;

            IntPtr wparam = new IntPtr(1);
            Message msgResumeUpdate = Message.Create(control.Handle, WM_SETREDRAW, wparam, IntPtr.Zero);
            NativeWindow window = NativeWindow.FromHandle(control.Handle);
            if (window != null)
                window.DefWndProc(ref msgResumeUpdate);
            control.Invalidate();
        }

        public void ChangeCurrentThumbnail(CoreGroup group, int index)
        {
            if (OnCurrentThumbnailChanged != null)
                OnCurrentThumbnailChanged(group, index);
        }

        public bool Rename(CoreGroup group, int index, string newFileName)
        {
            if (m_core.Rename(group.id, index, newFileName))
            {
                UpdateGroups();
                return true;
            }
            return false;
        }
    }
}
