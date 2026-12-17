using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Enums;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public static class BitmapWorker
    {
        // A thumbnail is intentionally much smaller than a full-resolution source image.
        // 64 MiB at 32 bpp is a maximum of 16 megapixels per thumbnail.
        private const long MaxThumbnailBytes = 64L * 1024L * 1024L;
        private const int MaxThumbnailDimension = 32768;

        public static Bitmap LoadBitmap(CoreLib coreLib, int width, int height, string path)
        {
            if (coreLib == null || string.IsNullOrEmpty(path) || width <= 0 || height <= 0 ||
                width > MaxThumbnailDimension || height > MaxThumbnailDimension)
                return null;

            // Use 64-bit arithmetic before allocating the GDI+ bitmap.
            long pixelCount = (long)width * (long)height;
            if (pixelCount <= 0 || pixelCount > MaxThumbnailBytes / 4L)
                return null;

            Bitmap bitmap = null;
            BitmapData bitmapData = null;
            bool loaded = false;

            try
            {
                bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                bitmapData = bitmap.LockBits(
                    new Rectangle(0, 0, width, height),
                    ImageLockMode.WriteOnly,
                    PixelFormat.Format32bppArgb);

                if (bitmapData != null && bitmapData.Scan0 != IntPtr.Zero &&
                    bitmapData.Width == width && bitmapData.Height == height && bitmapData.Stride != 0)
                {
                    long absoluteStride = Math.Abs((long)bitmapData.Stride);
                    if (absoluteStride >= (long)width * 4L && absoluteStride * height <= MaxThumbnailBytes)
                    {
                        AdBitmap[] nativeBitmap = new AdBitmap[1];
                        nativeBitmap[0].width = (uint)bitmapData.Width;
                        nativeBitmap[0].height = (uint)bitmapData.Height;
                        nativeBitmap[0].stride = bitmapData.Stride;
                        nativeBitmap[0].format = PixelFormatType.Argb32;
                        nativeBitmap[0].data = bitmapData.Scan0;

                        loaded = coreLib.LoadBitmap(path, nativeBitmap) == Error.Ok;
                    }
                }
            }
            catch (Exception exception)
            {
                Trace.TraceWarning("Could not decode thumbnail '{0}': {1}", path, exception);
                loaded = false;
            }
            finally
            {
                if (bitmapData != null && bitmap != null)
                {
                    try
                    {
                        bitmap.UnlockBits(bitmapData);
                    }
                    catch (Exception exception)
                    {
                        Trace.TraceError("Could not unlock thumbnail bitmap '{0}': {1}", path, exception);
                        loaded = false;
                    }
                }
            }

            if (!loaded)
            {
                if (bitmap != null)
                    bitmap.Dispose();
                return null;
            }

            return bitmap;
        }

        public static Bitmap LoadBitmap(CoreLib coreLib, Size size, string path)
        {
            return LoadBitmap(coreLib, size.Width, size.Height, path);
        }

        public static Bitmap LoadBitmap(CoreLib coreLib, CoreImageInfo imageInfo)
        {
            if (imageInfo == null || imageInfo.width > int.MaxValue || imageInfo.height > int.MaxValue)
                return null;

            return LoadBitmap(
                coreLib,
                (int)imageInfo.width,
                (int)imageInfo.height,
                imageInfo.path);
        }
    }
}
