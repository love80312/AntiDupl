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
using System.IO;
using System.ComponentModel;
using System.Threading;
using System.Windows.Forms;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    /// <summary>
    /// Панель одного изображения и информации о нем, checkbox.
    /// Each Thumbnail bitmap assigned to this control is owned and disposed here.
    /// </summary>
    public class ThumbnailPanel : RaisedPanel
    {
        private const int IBW = 1;
        private const int EBW = 2;

        private readonly CoreLib m_core;
        private readonly CoreGroup m_group;
        private readonly int m_index;
        private readonly AntiDupl.NET.WinForms.Options m_options;
        private readonly ThumbnailGroupPanel m_thumbnailGroupPanel;
        private readonly int m_ownerThreadId;
        private readonly object m_thumbnailLock = new object();
        private readonly HashSet<Bitmap> m_pendingThumbnails = new HashSet<Bitmap>();
        private bool m_thumbnailDisposing;
        private bool m_thumbnailLoadAttempted;
        private int m_thumbnailGeneration;

        private TableLayoutPanel m_mainLayout;
        private TableLayoutPanel m_controlLayout;
        private CheckBox m_checkBox;
        private PictureBox m_pictureBox;
        private TableLayoutPanel m_infoLayout;
        private Label m_fileSizeLabel;
        private Label m_imageSizeLabel;
        private Label m_imageTypeLabel;
        private Label m_fileNameLabel;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Bitmap Thumbnail
        {
            get { return m_pictureBox == null ? null : (Bitmap)m_pictureBox.Image; }
            set { SetThumbnail(value); }
        }

        public bool ThumbnailLoadAttempted
        {
            get
            {
                lock (m_thumbnailLock)
                    return m_thumbnailLoadAttempted;
            }
        }

        public CoreImageInfo ImageInfo { get { return m_group.images[m_index]; } }

        public ThumbnailPanel(CoreLib core, AntiDupl.NET.WinForms.Options options, CoreGroup group, int index, ThumbnailGroupPanel thumbnailGroupPanel)
        {
            m_core = core;
            m_options = options;
            m_group = group;
            m_index = index;
            m_thumbnailGroupPanel = thumbnailGroupPanel;
            m_ownerThreadId = Thread.CurrentThread.ManagedThreadId;
            InitializeComponents();
            SetImageInfo();
        }

        private void SetThumbnail(Bitmap value)
        {
            int generation;
            lock (m_thumbnailLock)
            {
                m_thumbnailLoadAttempted = true;
                generation = m_thumbnailGeneration;
            }

            if (Thread.CurrentThread.ManagedThreadId == m_ownerThreadId)
            {
                ApplyThumbnail(value, generation);
                return;
            }

            lock (m_thumbnailLock)
            {
                if (m_thumbnailDisposing || IsDisposed || Disposing || !IsHandleCreated)
                {
                    if (!m_thumbnailDisposing && !IsDisposed && !Disposing &&
                        generation == m_thumbnailGeneration)
                        m_thumbnailLoadAttempted = false;
                    SafeDispose(value);
                    return;
                }

                if (value != null)
                    m_pendingThumbnails.Add(value);
            }

            try
            {
                BeginInvoke(new MethodInvoker(() => ApplyThumbnail(value, generation)));
            }
            catch (ObjectDisposedException)
            {
                RemovePendingAndDispose(value, generation);
            }
            catch (InvalidOperationException)
            {
                RemovePendingAndDispose(value, generation);
            }
        }

        private void ApplyThumbnail(Bitmap value, int generation)
        {
            lock (m_thumbnailLock)
            {
                if (value != null)
                    m_pendingThumbnails.Remove(value);

                if (generation != m_thumbnailGeneration || m_thumbnailDisposing || IsDisposed || Disposing ||
                    m_pictureBox == null || m_pictureBox.IsDisposed)
                {
                    SafeDispose(value);
                    return;
                }

                Bitmap previous = m_pictureBox.Image as Bitmap;
                if (object.ReferenceEquals(previous, value))
                    return;

                m_pictureBox.Image = value;
                SafeDispose(previous);
            }
        }

        /// <summary>
        /// Releases the control-owned thumbnail when it leaves the viewport.
        /// A later viewport refresh is allowed to load it again.
        /// </summary>
        public void ReleaseThumbnail()
        {
            lock (m_thumbnailLock)
            {
                if (m_thumbnailDisposing || IsDisposed || Disposing)
                    return;

                ++m_thumbnailGeneration;
                m_thumbnailLoadAttempted = false;

                foreach (Bitmap pending in m_pendingThumbnails)
                    SafeDispose(pending);
                m_pendingThumbnails.Clear();

                if (m_pictureBox != null && !m_pictureBox.IsDisposed)
                {
                    Bitmap current = m_pictureBox.Image as Bitmap;
                    m_pictureBox.Image = null;
                    SafeDispose(current);
                }
            }
            Invalidate();
        }

        private void RemovePendingAndDispose(Bitmap value, int generation)
        {
            lock (m_thumbnailLock)
            {
                if (value != null)
                    m_pendingThumbnails.Remove(value);
                if (!m_thumbnailDisposing && !IsDisposed && !Disposing &&
                    generation == m_thumbnailGeneration)
                    m_thumbnailLoadAttempted = false;
                SafeDispose(value);
            }
        }

        private static void SafeDispose(Bitmap bitmap)
        {
            if (bitmap == null)
                return;

            try
            {
                bitmap.Dispose();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                lock (m_thumbnailLock)
                {
                    m_thumbnailDisposing = true;
                    ++m_thumbnailGeneration;
                    foreach (Bitmap pending in m_pendingThumbnails)
                        SafeDispose(pending);
                    m_pendingThumbnails.Clear();

                    if (m_pictureBox != null)
                    {
                        Bitmap current = m_pictureBox.Image as Bitmap;
                        m_pictureBox.Image = null;
                        SafeDispose(current);
                    }
                }
            }

            base.Dispose(disposing);
        }

        private void InitializeComponents()
        {
            DoubleBuffered = true;
            BackColor = Color.Transparent;

            m_mainLayout = InitFactory.Layout.Create(1, 4, 0, 0);
            m_mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            m_mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            m_mainLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            m_controlLayout = InitFactory.Layout.Create(1, 1, 0, 0);
            m_controlLayout.Height = 16;
            m_checkBox = new ThemedCheckBox();
            m_checkBox.Location = new Point(0, 0);
            m_checkBox.Margin = new Padding(0);
            m_checkBox.Padding = new Padding(0);
            m_checkBox.Height = 16;
            m_checkBox.Click += new EventHandler(OnCheckBoxClick);
            m_controlLayout.Controls.Add(m_checkBox, 0, 0);

            m_pictureBox = new PictureBox();
            m_pictureBox.Location = new Point(0, 0);
            m_pictureBox.ClientSize = m_options.resultsOptions.thumbnailSizeMax;
            m_pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            ThemeColors.SetBorder(m_pictureBox);
            m_pictureBox.Image = null;
            m_pictureBox.Padding = new Padding(0);
            m_pictureBox.Margin = new Padding(0);
            m_pictureBox.Location = new Point(Padding.Left, Padding.Top);
            m_pictureBox.BackColor = Color.Transparent;
            m_pictureBox.Click += new EventHandler(OnClick);

            m_fileSizeLabel = CreateLabel();
            m_imageSizeLabel = CreateLabel();
            m_imageTypeLabel = CreateLabel();
            m_fileNameLabel = CreateLabel();

            m_infoLayout = InitFactory.Layout.Create(3, 1, 0, 0);
            m_infoLayout.Height = 16;
            m_infoLayout.Controls.Add(m_fileSizeLabel, 0, 0);
            m_infoLayout.Controls.Add(m_imageSizeLabel, 1, 0);
            m_infoLayout.Controls.Add(m_imageTypeLabel, 2, 0);

            m_mainLayout.Controls.Add(m_controlLayout, 0, 0);
            m_mainLayout.Controls.Add(m_pictureBox, 0, 1);
            m_mainLayout.Controls.Add(m_infoLayout, 0, 2);
            m_mainLayout.Controls.Add(m_fileNameLabel, 0, 3);
            Controls.Add(m_mainLayout);
            SetSize();
        }

        private Label CreateLabel()
        {
            Label label = new Label();
            label.Location = new Point(0, 0);
            label.Padding = new Padding(0, 0, 0, 0);
            label.Margin = new Padding(0, 0, 0, 0);
            label.TextAlign = ContentAlignment.TopCenter;
            label.AutoSize = false;
            ThemeColors.SetBorder(label);
            label.Height = label.Font.Height + 2;
            label.FlatStyle = FlatStyle.System;
            label.Text = "0";
            label.Click += new EventHandler(OnClick);
            return label;
        }

        private void SetSize()
        {
            m_fileSizeLabel.Width = 40;
            m_imageSizeLabel.Width = 60;
            m_imageTypeLabel.Width = 28;
            m_fileNameLabel.Width = 128;
            m_fileNameLabel.Location = new Point(0, 0);

            Font font = m_fileSizeLabel.Font;
            int width = m_pictureBox.Width + Padding.Horizontal;
            int height = m_pictureBox.Height + (font.Height + m_fileSizeLabel.Margin.Vertical + m_fileSizeLabel.Padding.Vertical +
                m_infoLayout.Padding.Vertical) * 3 + m_mainLayout.Padding.Vertical + m_mainLayout.Margin.Vertical + Padding.Vertical + 8;
            ClientSize = new Size(width, height);
        }

        private void SetImageInfo()
        {
            CoreImageInfo info = m_group.images[m_index];
            m_fileSizeLabel.Text = info.GetFileSizeString();
            m_imageSizeLabel.Text = string.Format("{0}×{1}", info.width, info.height);
            m_imageTypeLabel.Text = (info.type == CoreDll.ImageType.None ? "   " : info.GetImageTypeString());
            m_fileNameLabel.Text = Path.GetFileNameWithoutExtension(info.path);

            bool[] selected = m_core.GetSelection(m_group.id, (uint)m_index, 1);
            m_checkBox.Checked = selected != null && selected.Length > 0 && selected[0];
        }

        private void OnCheckBoxClick(object sender, EventArgs e)
        {
            bool requestedSelection = m_checkBox.Checked;
            CoreDll.SelectionType selectionType = requestedSelection
                ? CoreDll.SelectionType.SelectCurrent
                : CoreDll.SelectionType.UnselectCurrent;

            if (!m_core.SetSelection(m_group.id, m_index, selectionType))
            {
                m_checkBox.Checked = !requestedSelection;
                MessageDialog.Show(FindForm(),
                    (Resources.Strings.Current ?? new Strings()).CoreError_SetSelectionFailed,
                    Application.ProductName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            m_thumbnailGroupPanel.Table.ChangeCurrentThumbnail(m_group, m_index);
        }

        private void OnClick(object sender, EventArgs e)
        {
            m_thumbnailGroupPanel.Table.ChangeCurrentThumbnail(m_group, m_index);
        }
    }
}
