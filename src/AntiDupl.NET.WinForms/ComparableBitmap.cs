/*
* AntiDupl.NET Program (http://ermig1979.github.io/AntiDupl).
*
* Copyright (c) 2002-2018 Yermalayeu Ihar, 2013-2018 Borisov Dmitry.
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
using System.Drawing;
using System.Drawing.Imaging;

namespace AntiDupl.NET.WinForms
{
    public class ComparableBitmap
    {
        private const long MaxSectionPixels = 16L * 1024L * 1024L;

        public Rectangle Rect { get; set; }
        private byte[] _grayScaleData = null;
        public byte[] GrayscaleData
        {
            get { return _grayScaleData; }
        }

        /// <summary>
        /// Color matrix used to convert the image to grayscale.
        /// </summary>
        private static readonly ColorMatrix colorMatrix = new ColorMatrix(
               new float[][]
              {
                 new float[] { .3f, .3f, .3f, 0, 0 },
                 new float[] { .59f, .59f, .59f, 0, 0 },
                 new float[] { .11f, .11f, .11f, 0, 0 },
                 new float[] { 0, 0, 0, 1, 0 },
                 new float[] { 0, 0, 0, 0, 1 }
              });

        public ComparableBitmap(Bitmap bitmapSource, Rectangle section)
        {
            if (bitmapSource == null)
                throw new ArgumentNullException("bitmapSource");
            if (section.Width <= 0 || section.Height <= 0)
                throw new ArgumentOutOfRangeException("section");

            Rectangle bounds = new Rectangle(0, 0, bitmapSource.Width, bitmapSource.Height);
            if (Rectangle.Intersect(bounds, section) != section)
                throw new ArgumentOutOfRangeException("section", "The section must be inside the source bitmap.");

            long pixels = (long)section.Width * (long)section.Height;
            if (pixels <= 0 || pixels > MaxSectionPixels)
                throw new ArgumentOutOfRangeException("section", "The selected bitmap section exceeds the memory limit.");

            Rect = section;

            using (Bitmap sectionBmp = new Bitmap(section.Width, section.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics graphics = Graphics.FromImage(sectionBmp))
                {
                    graphics.DrawImage(bitmapSource, new Rectangle(0, 0, section.Width, section.Height),
                        section, GraphicsUnit.Pixel);
                }

                using (Bitmap grayBitmap = ToGrayScale(sectionBmp))
                {
                    _grayScaleData = GetBmpBytes(grayBitmap);
                }
            }
        }

        /// <summary>
        /// Extracts one grayscale byte per pixel from the 32-bpp bitmap.
        /// </summary>
        private static byte[] GetBmpBytes(Bitmap bitmap)
        {
            if (bitmap == null)
                throw new ArgumentNullException("bitmap");

            long pixelCount = (long)bitmap.Width * (long)bitmap.Height;
            if (bitmap.Width <= 0 || bitmap.Height <= 0 || pixelCount <= 0 || pixelCount > MaxSectionPixels)
                throw new ArgumentOutOfRangeException("bitmap");

            BitmapData bitmapData = null;
            try
            {
                bitmapData = bitmap.LockBits(
                    new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                    ImageLockMode.ReadOnly,
                    PixelFormat.Format32bppArgb);

                if (bitmapData == null || bitmapData.Scan0 == IntPtr.Zero || bitmapData.Stride == 0)
                    throw new InvalidOperationException("Unable to lock the bitmap pixels.");

                long absoluteStride = Math.Abs((long)bitmapData.Stride);
                if (absoluteStride < (long)bitmap.Width * 4L || absoluteStride * bitmap.Height > MaxSectionPixels * 4L)
                    throw new InvalidOperationException("The bitmap stride is invalid or exceeds the memory limit.");

                byte[] bitmapBytes = new byte[(int)pixelCount];
                unsafe
                {
                    byte* scan0 = (byte*)bitmapData.Scan0.ToPointer();
                    int outputIndex = 0;
                    for (int y = 0; y < bitmap.Height; ++y)
                    {
                        byte* row = scan0 + (long)y * bitmapData.Stride;
                        for (int x = 0; x < bitmap.Width; ++x)
                        {
                            bitmapBytes[outputIndex++] = row[(long)x * 4L];
                        }
                    }
                }

                return bitmapBytes;
            }
            finally
            {
                if (bitmapData != null)
                    bitmap.UnlockBits(bitmapData);
            }
        }

        private static Bitmap ToGrayScale(Bitmap source)
        {
            if (source == null)
                throw new ArgumentNullException("source");

            Bitmap grayBitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(grayBitmap))
                using (ImageAttributes attributes = new ImageAttributes())
                {
                    attributes.SetColorMatrix(colorMatrix);
                    graphics.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height),
                        0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
                }

                return grayBitmap;
            }
            catch
            {
                grayBitmap.Dispose();
                throw;
            }
        }
    }
}
