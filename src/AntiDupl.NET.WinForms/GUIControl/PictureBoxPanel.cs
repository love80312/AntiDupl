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
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.IO;
using System.ComponentModel;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public class PictureBoxPanel : Panel
    {
        private const int MAX_PATH = 260;
        private const long MAX_PREVIEW_FILE_BYTES = 256L * 1024L * 1024L;
        private const int MAX_PREVIEW_IMAGE_DIMENSION = 32768;
        private const long MAX_PREVIEW_IMAGE_PIXELS = 16L * 1024L * 1024L;

        private CoreLib m_core;
        private Options m_options;
        private CoreImageInfo m_currentImageInfo;
        private Size m_neighbourSizeMax;
        private bool m_enableHoverZoom;
        private Timer m_hoverZoomTimer;
        private ImageZoomPreviewForm m_hoverZoomForm;
        private Point m_hoverPoint;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool EnableHoverZoom
        {
            get { return m_enableHoverZoom; }
            set
            {
                m_enableHoverZoom = value;
                if (!value)
                    HideHoverZoom();
            }
        }

        private Rectangle m_bitmapRect;
        private MemoryStream m_memoryStream;
        private Bitmap m_bitmap;

        /// <summary>
        /// 原始載入的圖片，不包含差異標示覆蓋層。
        /// </summary>
        public Bitmap Bitmap
        {
            get { return m_bitmap; }
        }

        private bool m_animationEnable = false;
        private bool m_currentlyAnimating = false;

        private Rectangle[] m_rectanglesOfDifferences;
        private DifferenceBoundarySegment[] m_differenceBoundarySegments;

        private ImagePreviewPanel.Position m_position;
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ImagePreviewPanel.Position Position
        {
            get { return m_position; }
            set
            {
                m_position = value;
            }
        }
        private string m_prevFile;
        private string m_nextFile;
        private Bitmap m_prevBitmap;
        private Bitmap m_nextBitmap;
        private Rectangle m_prevBitmapRect;
        private Rectangle m_nextBitmapRect;
        private enum Neighbour
        {
            Previous,
            Next,
        }


        public PictureBoxPanel(CoreLib core, Options options)
        {
            m_core = core;
            m_options = options;
            InitializeComponents();
            m_options.resultsOptions.OnImageViewChange += new ResultsOptions.ImageViewChangeHandler(OnImageViewChange);
            m_hoverZoomTimer = new Timer();
            m_hoverZoomTimer.Tick += OnHoverZoomTimerTick;
            m_options.OnChange += new Options.ChangeHandler(OnOptionsChanged);
        }

        private void InitializeComponents()
        {
            Location = new System.Drawing.Point(0, 0);
            Dock = DockStyle.Fill;
            ThemeColors.SetBorder(this);
            BackColor = ThemeColors.PreviewBackground;
            DoubleBuffered = true;

            DoubleClick += new EventHandler(OnImageDoubleClicked);
            SizeChanged += new EventHandler(OnSizeChanged);
        }

        public void UpdateImage(CoreImageInfo currentImageInfo)
        {
            HideHoverZoom();
            ReleaseCurrentImage();
            CleanNeighbours();
            m_currentImageInfo = currentImageInfo;

            if (currentImageInfo == null)
            {
                UpdateImagePadding(m_neighbourSizeMax);
                Invalidate();
                return;
            }

            if (currentImageInfo.type != CoreDll.ImageType.None)
            {
                if (currentImageInfo.path.Length < MAX_PATH && currentImageInfo.type <= CoreDll.ImageType.Icon)
                {
                    try
                    {
                        if (LoadFileToMemoryStream(ref m_memoryStream, currentImageInfo.path))
                        {
                            // The stream must remain alive while GDI+ uses this bitmap.
                            Bitmap decoded = new Bitmap(m_memoryStream);
                            if (IsPreviewBitmapSizeAllowed(decoded))
                            {
                                m_bitmap = decoded;
                                m_animationEnable = ImageAnimator.CanAnimate(m_bitmap);
                                m_currentlyAnimating = false;
                            }
                            else
                            {
                                decoded.Dispose();
                                DisposeMemoryStream();
                                m_bitmap = BitmapWorker.LoadBitmap(m_core, currentImageInfo);
                            }
                        }
                        else
                        {
                            DisposeMemoryStream();
                            m_bitmap = BitmapWorker.LoadBitmap(m_core, currentImageInfo);
                        }
                    }
                    catch
                    {
                        if (m_bitmap != null)
                        {
                            m_bitmap.Dispose();
                            m_bitmap = null;
                        }
                        DisposeMemoryStream();
                        m_animationEnable = false;
                        m_currentlyAnimating = false;
                        m_bitmap = BitmapWorker.LoadBitmap(m_core, currentImageInfo);
                    }
                }
                else
                {
                    m_bitmap = BitmapWorker.LoadBitmap(m_core, currentImageInfo);
                }
            }

            if (m_options.resultsOptions.ShowNeighboursImages)
                ShowNeighboursImages(true);

            UpdateImagePadding(m_neighbourSizeMax);
            Invalidate();
        }

        private void ReleaseCurrentImage()
        {
            StopAnimate();

            if (m_bitmap != null)
            {
                m_bitmap.Dispose();
                m_bitmap = null;
            }

            DisposeMemoryStream();
            m_animationEnable = false;
            m_currentlyAnimating = false;
            m_rectanglesOfDifferences = null;
            m_differenceBoundarySegments = null;
        }

        private void DisposeMemoryStream()
        {
            if (m_memoryStream != null)
            {
                m_memoryStream.Dispose();
                m_memoryStream = null;
            }
        }

        private bool LoadFileToMemoryStream(ref MemoryStream memoryStream, string path)
        {
            if (memoryStream != null)
            {
                memoryStream.Dispose();
                memoryStream = null;
            }

            FileInfo fileInfo = new FileInfo(path);
            if (!fileInfo.Exists)
                return false;

            try
            {
                using (FileStream fileStream = new FileStream(
                    fileInfo.FullName, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (fileStream.Length <= 0 || fileStream.Length > MAX_PREVIEW_FILE_BYTES ||
                        fileStream.Length > int.MaxValue)
                        return false;

                    byte[] buffer = new byte[checked((int)fileStream.Length)];
                    // Read() is allowed to return fewer bytes than requested.
                    // ReadExactly prevents decoding a partially read image file.
                    fileStream.ReadExactly(buffer);
                    memoryStream = new MemoryStream(buffer, writable: false);
                }
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }


        private static bool IsPreviewBitmapSizeAllowed(Bitmap bitmap)
        {
            if (bitmap == null || bitmap.Width <= 0 || bitmap.Height <= 0 ||
                bitmap.Width > MAX_PREVIEW_IMAGE_DIMENSION || bitmap.Height > MAX_PREVIEW_IMAGE_DIMENSION)
                return false;

            return (long)bitmap.Width * (long)bitmap.Height <= MAX_PREVIEW_IMAGE_PIXELS;
        }

        private void AnimateImage()
        {
            if (!m_currentlyAnimating)
            {
                ImageAnimator.Animate(m_bitmap, new EventHandler(OnFrameChanged));
                m_currentlyAnimating = true;
            }
        }

        private void StopAnimate()
        {
            m_animationEnable = false;
            if (m_bitmap != null && m_currentlyAnimating)
            {
                try
                {
                    ImageAnimator.StopAnimate(m_bitmap, new EventHandler(OnFrameChanged));
                }
                catch (ObjectDisposedException)
                {
                }
            }
            m_currentlyAnimating = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!m_enableHoverZoom || !m_options.resultsOptions.HoverZoomEnabled ||
                Bitmap == null || !m_bitmapRect.Contains(e.Location))
            {
                HideHoverZoom();
                return;
            }

            m_hoverPoint = e.Location;
            if (m_hoverZoomForm != null && m_hoverZoomForm.Visible)
            {
                // Limit repainting to roughly 30 frames per second while the
                // pointer moves, rather than redrawing on every MouseMove event.
                if (!m_hoverZoomTimer.Enabled)
                {
                    m_hoverZoomTimer.Interval = 33;
                    m_hoverZoomTimer.Start();
                }
            }
            else
            {
                int delay = m_options.resultsOptions.HoverZoomDelay;
                if (delay <= 0)
                    UpdateHoverZoom();
                else
                {
                    // Reset the delay while the pointer is still moving. The
                    // preview appears after the pointer settles over the image.
                    m_hoverZoomTimer.Stop();
                    m_hoverZoomTimer.Interval = delay;
                    m_hoverZoomTimer.Start();
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            HideHoverZoom();
        }

        private void OnHoverZoomTimerTick(object sender, EventArgs e)
        {
            m_hoverZoomTimer.Stop();
            UpdateHoverZoom();
        }

        private void UpdateHoverZoom()
        {
            Bitmap source = Bitmap;
            if (!m_enableHoverZoom || !m_options.resultsOptions.HoverZoomEnabled ||
                source == null || !m_bitmapRect.Contains(m_hoverPoint))
            {
                HideHoverZoom();
                return;
            }
            if (m_hoverZoomForm == null || m_hoverZoomForm.IsDisposed)
                m_hoverZoomForm = new ImageZoomPreviewForm();
            m_hoverZoomForm.UpdatePreview(source, m_bitmapRect, m_hoverPoint,
                m_options.resultsOptions.HoverZoomPercent,
                m_options.resultsOptions.HoverZoomWidth,
                m_options.resultsOptions.HoverZoomHeight,
                PointToScreen(m_hoverPoint));
        }

        private void OnOptionsChanged()
        {
            if (!m_options.resultsOptions.HoverZoomEnabled)
                HideHoverZoom();
        }

        private void HideHoverZoom()
        {
            if (m_hoverZoomTimer != null)
                m_hoverZoomTimer.Stop();
            if (m_hoverZoomForm != null && !m_hoverZoomForm.IsDisposed)
            {
                m_hoverZoomForm.Hide();
                m_hoverZoomForm.ClearPreview();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                m_options.OnChange -= new Options.ChangeHandler(OnOptionsChanged);
                m_options.resultsOptions.OnImageViewChange -= new ResultsOptions.ImageViewChangeHandler(OnImageViewChange);
                HideHoverZoom();
                CleanNeighbours();
                ReleaseCurrentImage();
                if (m_hoverZoomTimer != null)
                {
                    m_hoverZoomTimer.Stop();
                    m_hoverZoomTimer.Dispose();
                    m_hoverZoomTimer = null;
                }
                if (m_hoverZoomForm != null)
                {
                    m_hoverZoomForm.Close();
                    m_hoverZoomForm.Dispose();
                    m_hoverZoomForm = null;
                }
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (m_animationEnable)
            {
                try
                {
                    AnimateImage();
                    ImageAnimator.UpdateFrames();
                }
                catch
                {
                    m_animationEnable = false;
                }
            }
            if (m_bitmap != null)
            {
                e.Graphics.DrawImage(m_bitmap, m_bitmapRect);
                DrawDifferences(e.Graphics);
            }
            if (m_options.resultsOptions.ShowNeighboursImages)
            {
                if (m_prevBitmap != null)
                    e.Graphics.DrawImage(m_prevBitmap, m_prevBitmapRect);
                if (m_nextBitmap != null)
                    e.Graphics.DrawImage(m_nextBitmap, m_nextBitmapRect);
            }
        }

        /// <summary>
        /// 在原圖上方繪製差異標示。格子填色保留實際形狀，邊線只繪製區域外輪廓。
        /// </summary>
        private void DrawDifferences(Graphics graphics)
        {
            if (graphics == null || m_bitmap == null ||
                m_rectanglesOfDifferences == null || m_rectanglesOfDifferences.Length == 0 ||
                m_differenceBoundarySegments == null || m_differenceBoundarySegments.Length == 0 ||
                m_bitmap.Width <= 0 || m_bitmap.Height <= 0 ||
                m_bitmapRect.Width <= 0 || m_bitmapRect.Height <= 0)
                return;

            Rectangle visibleImageRectangle = Rectangle.Intersect(ClientRectangle, m_bitmapRect);
            if (visibleImageRectangle.Width <= 0 || visibleImageRectangle.Height <= 0)
                return;

            float scaleX = m_bitmapRect.Width / (float)m_bitmap.Width;
            float scaleY = m_bitmapRect.Height / (float)m_bitmap.Height;
            float lineScale = Math.Min(scaleX, scaleY);

            int normalizedSize = Math.Max(1, m_options.resultsOptions.NormalizedSizeOfImage);
            int configuredThickness = Math.Max(1, m_options.resultsOptions.PenThickness);
            int sourcePenThickness = Math.Max(1,
                Math.Min(m_bitmap.Width, m_bitmap.Height) * configuredThickness / normalizedSize);

            float innerPenWidth = Math.Max(1.0f, sourcePenThickness * lineScale);
            float outerPenWidth = innerPenWidth + Math.Max(1.0f, lineScale);

            GraphicsState state = graphics.Save();
            try
            {
                graphics.SetClip(visibleImageRectangle, CombineMode.Intersect);
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;

                using (SolidBrush fillBrush = new SolidBrush(Color.FromArgb(28, 255, 205, 64)))
                using (Pen outerPen = new Pen(Color.FromArgb(225, 38, 38, 38), outerPenWidth))
                using (Pen innerPen = new Pen(Color.FromArgb(245, 255, 205, 64), innerPenWidth))
                {
                    RectangleF visibleRectangle = new RectangleF(
                        visibleImageRectangle.X, visibleImageRectangle.Y,
                        visibleImageRectangle.Width, visibleImageRectangle.Height);

                    // Fill each selected cell separately so the highlighted area
                    // follows the exact irregular union and never fills empty gaps.
                    for (int i = 0; i < m_rectanglesOfDifferences.Length; ++i)
                    {
                        Rectangle source = m_rectanglesOfDifferences[i];
                        float x = m_bitmapRect.X + source.X * scaleX;
                        float y = m_bitmapRect.Y + source.Y * scaleY;
                        float width = source.Width * scaleX;
                        float height = source.Height * scaleY;

                        if (width < 0)
                        {
                            x += width;
                            width = -width;
                        }
                        if (height < 0)
                        {
                            y += height;
                            height = -height;
                        }
                        if (width <= 0 || height <= 0)
                            continue;

                        RectangleF drawRectangle = new RectangleF(x, y, width, height);
                        if (drawRectangle.IntersectsWith(visibleRectangle))
                            graphics.FillRectangle(fillBrush, drawRectangle);
                    }

                    // Shared edges have already been cancelled. Drawing these
                    // segments only outlines the external contour of each region.
                    for (int i = 0; i < m_differenceBoundarySegments.Length; ++i)
                    {
                        DifferenceBoundarySegment segment = m_differenceBoundarySegments[i];
                        float x1 = m_bitmapRect.X + segment.Start.X * scaleX;
                        float y1 = m_bitmapRect.Y + segment.Start.Y * scaleY;
                        float x2 = m_bitmapRect.X + segment.End.X * scaleX;
                        float y2 = m_bitmapRect.Y + segment.End.Y * scaleY;

                        if (!visibleRectangle.IntersectsWith(RectangleF.FromLTRB(
                            Math.Min(x1, x2) - outerPenWidth,
                            Math.Min(y1, y2) - outerPenWidth,
                            Math.Max(x1, x2) + outerPenWidth,
                            Math.Max(y1, y2) + outerPenWidth)))
                            continue;

                        graphics.DrawLine(outerPen, x1, y1, x2, y2);
                        graphics.DrawLine(innerPen, x1, y1, x2, y2);
                    }
                }
            }
            finally
            {
                graphics.Restore(state);
            }
        }

        private void OnFrameChanged(object sender, EventArgs e)
        {
            Invalidate();
        }

        private void OnImageDoubleClicked(object sender, System.EventArgs e)
        {
            ImageOpener.OpenFile(m_currentImageInfo.path);
        }

        private void OnSizeChanged(object sender, EventArgs e)
        {
            HideHoverZoom();
            UpdateImagePadding(m_neighbourSizeMax);
            if (m_options.resultsOptions.ShowNeighboursImages)
                ShowNeighboursImages(false);
            Refresh();
        }

        private void OnImageViewChange()
        {
            HideHoverZoom();
            UpdateImagePadding(m_neighbourSizeMax);
            if (m_options.resultsOptions.ShowNeighboursImages)
                ShowNeighboursImages(true);
            Refresh();
        }

        public void UpdateImagePadding(Size neighbourSizeMax)
        {
            m_neighbourSizeMax = neighbourSizeMax;
            if (m_currentImageInfo != null)
            {
                int horizontalPosition = 0, verticalPosition = 0;
                int clientWidth = ClientSize.Width;
                int clientHeight = ClientSize.Height;
                int currentWidth = (int)m_currentImageInfo.width;
                int currentHeight = (int)m_currentImageInfo.height;
                int targetWidth = 100;
                int targetHeight = 100;
                if (currentWidth > 0 && currentHeight > 0)
                {
                    if (m_options.resultsOptions.ProportionalImageSize)
                    {
                        int neighbourWidth = (int)m_neighbourSizeMax.Width;
                        int neighbourHeight = (int)m_neighbourSizeMax.Height;
                        int maxWidth = Math.Max(currentWidth, neighbourWidth);
                        int maxHeight = Math.Max(currentHeight, neighbourHeight);
                        if (m_options.resultsOptions.StretchSmallImages || maxWidth >= clientWidth || maxHeight >= clientHeight)
                        {
                            if (maxWidth * clientHeight > maxHeight * clientWidth)
                            {
                                targetHeight = currentHeight * clientWidth / maxWidth;
                                targetWidth = currentWidth * clientWidth / maxWidth;

                                verticalPosition = (clientHeight - targetHeight) / 2;
                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                    {
                                        horizontalPosition = clientWidth - targetWidth; //сдвигаем влево
                                        verticalPosition = (clientHeight - targetHeight) / 2;
                                    }
                                    else
                                    {
                                        horizontalPosition = (clientWidth - targetWidth) / 2;
                                        verticalPosition = 0;
                                    }
                                }
                                else
                                {
                                    horizontalPosition = (clientWidth - targetWidth) / 2;
                                    verticalPosition = (clientHeight - targetHeight) / 2;
                                }
                            }
                            else
                            {
                                targetHeight = currentHeight * clientHeight / maxHeight;
                                targetWidth = currentWidth * clientHeight / maxHeight;

                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                    {
                                        horizontalPosition = clientWidth - targetWidth; //сдвигаем влево
                                        verticalPosition = (clientHeight - targetHeight) / 2; //посеридине
                                    }
                                    else
                                    {
                                        horizontalPosition = (clientWidth - targetWidth) / 2;
                                        verticalPosition = 0;
                                    }
                                }
                                else
                                {
                                    verticalPosition = (clientHeight - targetHeight) / 2;
                                    horizontalPosition = (clientWidth - targetWidth) / 2;
                                }
                            }
                        }
                        else
                        {
                            targetHeight = currentHeight;
                            targetWidth = currentWidth;
                            if (m_options.resultsOptions.ShowNeighboursImages)
                            {
                                if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                {
                                    verticalPosition = (clientHeight - currentHeight) / 2;
                                    horizontalPosition = clientWidth - currentWidth;
                                }
                                else
                                {
                                    verticalPosition = 0;
                                    horizontalPosition = (clientWidth - currentWidth) / 2;
                                }
                            }
                            else
                            {
                                verticalPosition = (clientHeight - currentHeight) / 2;
                                horizontalPosition = (clientWidth - currentWidth) / 2;
                            }
                        }
                    }
                    else //если не надо пропорциональными делать
                    {
                        if (m_options.resultsOptions.StretchSmallImages || currentWidth >= clientWidth || currentHeight >= clientHeight)
                        {
                            if (currentWidth * clientHeight > currentHeight * clientWidth) //если ширина больше
                            {
                                targetWidth = clientWidth;
                                targetHeight = clientWidth * currentHeight / currentWidth;
                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                        verticalPosition = (clientHeight - targetHeight) / 2;
                                    else
                                        verticalPosition = 0;
                                }
                                else
                                    verticalPosition = (clientHeight - targetHeight) / 2;

                            }
                            else
                            {
                                targetWidth = clientHeight * currentWidth / currentHeight;
                                targetHeight = clientHeight;
                                if (m_options.resultsOptions.ShowNeighboursImages)
                                {
                                    if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                        horizontalPosition = clientWidth - targetWidth;
                                }
                                else
                                    horizontalPosition = (clientWidth - targetWidth) / 2;
                            }
                        }
                        else
                        {
                            if (m_options.resultsOptions.ShowNeighboursImages)
                            {
                                if (m_position == ImagePreviewPanel.Position.Top || m_position == ImagePreviewPanel.Position.Bottom)
                                    horizontalPosition = clientWidth - currentWidth;
                                else
                                    verticalPosition = 0;
                            }
                            else
                            {
                                verticalPosition = (clientHeight - currentHeight) / 2;
                                horizontalPosition = (clientWidth - currentWidth) / 2;
                            }
                            targetWidth = currentWidth;
                            targetHeight = currentHeight;
                        }
                    }
                }

                // Neighbour images have the room beside the image.
                if (m_options.resultsOptions.AlignImagesToDivider && !m_options.resultsOptions.ShowNeighboursImages)
                {
                    switch (m_position)
                    {
                        case ImagePreviewPanel.Position.Left:
                            horizontalPosition = clientWidth - targetWidth;
                            break;
                        case ImagePreviewPanel.Position.Right:
                            horizontalPosition = 0;
                            break;
                        case ImagePreviewPanel.Position.Top:
                            verticalPosition = clientHeight - targetHeight;
                            break;
                        case ImagePreviewPanel.Position.Bottom:
                            verticalPosition = 0;
                            break;
                    }
                }

                m_bitmapRect = new Rectangle(horizontalPosition, verticalPosition, targetWidth, targetHeight);
            }
            //Refresh();
        }

        /// <summary>
        /// Sets difference cells and caches the external contour for painting.
        /// The bitmap itself is never modified.
        /// </summary>
        public bool SetDifference(List<Rectangle> rectanglesOfDifferenceIn)
        {
            HideHoverZoom();
            if (m_animationEnable || m_bitmap == null || rectanglesOfDifferenceIn == null ||
                m_options.resultsOptions.NormalizedSizeOfImage <= 0)
                return false;

            try
            {
                double multiplierX = m_bitmap.Width / (double)m_options.resultsOptions.NormalizedSizeOfImage;
                double multiplierY = m_bitmap.Height / (double)m_options.resultsOptions.NormalizedSizeOfImage;
                Rectangle[] scaledRectangles = new Rectangle[rectanglesOfDifferenceIn.Count];

                for (int i = 0; i < rectanglesOfDifferenceIn.Count; ++i)
                {
                    Rectangle source = rectanglesOfDifferenceIn[i];
                    // Scale shared edges from their absolute coordinates. Scaling
                    // each cell width independently can introduce one-pixel seams
                    // through integer truncation, preventing common edges from cancelling.
                    int left = (int)(source.Left * multiplierX);
                    int top = (int)(source.Top * multiplierY);
                    int right = (int)(source.Right * multiplierX);
                    int bottom = (int)(source.Bottom * multiplierY);
                    scaledRectangles[i] = new Rectangle(
                        left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
                }

                m_rectanglesOfDifferences = scaledRectangles;
                m_differenceBoundarySegments = DifferenceRegionMerger.BuildBoundarySegments(scaledRectangles).ToArray();
                Invalidate(m_bitmapRect);
                return true;
            }
            catch (Exception)
            {
                m_rectanglesOfDifferences = null;
                m_differenceBoundarySegments = null;
                return false;
            }
        }

        public void ClearDifference()
        {
            HideHoverZoom();
            m_rectanglesOfDifferences = null;
            m_differenceBoundarySegments = null;
            Invalidate(m_bitmapRect);
        }

        private void ShowNeighboursImages(bool forceLoad)
        {
            if (!m_options.resultsOptions.ShowNeighboursImages || m_currentImageInfo == null)
            {
                CleanNeighbours();
                return;
            }

            if (forceLoad)
            {
                CleanNeighbours();
                GetNeighboursFileNames(m_currentImageInfo.path, ref m_prevFile, ref m_nextFile);
            }

            if (m_prevFile != null && m_prevBitmap == null)
                m_prevBitmap = GetBitmap(m_prevFile);
            if (m_prevBitmap != null)
                m_prevBitmapRect = GetRectangle(m_position, m_prevBitmap, Neighbour.Previous);

            if (m_nextFile != null && m_nextBitmap == null)
                m_nextBitmap = GetBitmap(m_nextFile);
            if (m_nextBitmap != null)
                m_nextBitmapRect = GetRectangle(m_position, m_nextBitmap, Neighbour.Next);
        }

        private void CleanNeighbours()
        {
            m_prevFile = null;
            m_nextFile = null;
            if (m_prevBitmap != null)
            {
                m_prevBitmap.Dispose();
                m_prevBitmap = null;
            }
            if (m_nextBitmap != null)
            {
                m_nextBitmap.Dispose();
                m_nextBitmap = null;
            }
        }

        private Rectangle GetRectangle(ImagePreviewPanel.Position position, Bitmap bitmap, Neighbour neighbour)
        {
            const float PERCENT_OF_NEIGHBOUR = 0.30F;
            int clientWidth = ClientSize.Width;
            int clientHeight = ClientSize.Height;
            int neighbourMaxWidth = (int)((float)clientWidth * PERCENT_OF_NEIGHBOUR);
            int neighbourMaxHeight = (int)((float)clientHeight * PERCENT_OF_NEIGHBOUR);
            int currentWidth = bitmap.Width;
            int currentHeight = bitmap.Height;
            int horizontalPosition = 0, verticalPosition = 0;
            int neighbourWidth, neighbourHeight;

            if (currentWidth > currentHeight)
            {
                neighbourWidth = neighbourMaxWidth;
                neighbourHeight = neighbourMaxWidth * currentHeight / currentWidth;
            }
            else if (currentWidth < currentHeight)
            {
                neighbourHeight = neighbourMaxHeight;
                neighbourWidth = neighbourMaxHeight * currentWidth / currentHeight;
            }
            else
            {
                neighbourWidth = neighbourMaxWidth;
                neighbourHeight = neighbourMaxHeight;
            }

            if (position == ImagePreviewPanel.Position.Top || position == ImagePreviewPanel.Position.Bottom)
            {
                if (neighbour == Neighbour.Next)
                {
                    verticalPosition = clientHeight - neighbourHeight;
                }
            }
            else
            {
                verticalPosition = clientHeight - neighbourHeight;
                if (neighbour == Neighbour.Next)
                {
                    horizontalPosition = clientWidth - neighbourWidth;
                }
            }

            return new Rectangle(horizontalPosition, verticalPosition, neighbourWidth, neighbourHeight);
        }

        private Bitmap GetBitmap(string fileName)
        {
            MemoryStream memoryStream = null;
            try
            {
                if (String.IsNullOrEmpty(fileName) || !LoadFileToMemoryStream(ref memoryStream, fileName))
                    return null;

                using (memoryStream)
                using (Bitmap decoded = new Bitmap(memoryStream))
                {
                    if (!IsPreviewBitmapSizeAllowed(decoded))
                        return null;

                    // Clone while the stream is alive so the returned bitmap does
                    // not depend on a disposed local MemoryStream.
                    return new Bitmap(decoded);
                }
            }
            catch
            {
                if (memoryStream != null)
                    memoryStream.Dispose();
                return null;
            }
        }

        private void GetNeighboursFileNames(string filePreview, ref string m_prevFile, ref string m_nextFile)
        {
            if (m_prevFile != null || m_nextFile != null || String.IsNullOrEmpty(filePreview))
                return;

            try
            {
                string directory = Path.GetDirectoryName(filePreview);
                if (String.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                    return;

                string target = Path.GetFullPath(filePreview);
                if (!File.Exists(target))
                    return;
                string fullDirectory = Path.GetFullPath(directory);

                // Stream directory entries instead of allocating and sorting a
                // FileInfo[] for every preview. Only the nearest previous and
                // next paths are retained, so temporary memory remains O(1).
                StringComparer comparer = StringComparer.CurrentCulture;

                foreach (string candidate in Directory.EnumerateFiles(fullDirectory))
                {
                    int comparison = comparer.Compare(candidate, target);
                    if (comparison < 0)
                    {
                        if (m_prevFile == null || comparer.Compare(candidate, m_prevFile) > 0)
                            m_prevFile = candidate;
                    }
                    else if (comparison > 0)
                    {
                        if (m_nextFile == null || comparer.Compare(candidate, m_nextFile) < 0)
                            m_nextFile = candidate;
                    }
                }

                if (m_prevFile != null && !File.Exists(m_prevFile))
                    m_prevFile = null;
                if (m_nextFile != null && !File.Exists(m_nextFile))
                    m_nextFile = null;
            }
            catch (IOException)
            {
                m_prevFile = null;
                m_nextFile = null;
            }
            catch (UnauthorizedAccessException)
            {
                m_prevFile = null;
                m_nextFile = null;
            }
            catch (ArgumentException)
            {
                m_prevFile = null;
                m_nextFile = null;
            }
            catch (NotSupportedException)
            {
                m_prevFile = null;
                m_nextFile = null;
            }
        }
    }
}
