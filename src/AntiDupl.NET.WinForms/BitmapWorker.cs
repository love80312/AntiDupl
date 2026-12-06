using System;
using System.Drawing;
using System.Drawing.Imaging;

using AntiDupl.NET.Core;
using AntiDupl.NET.Core.Enums;
using AntiDupl.NET.Core.Original;

namespace AntiDupl.NET.WinForms
{
    public static class BitmapWorker
    {
        // Thumbnail images should remain small. This hard ceiling prevents a
        // malformed or misconfigured thumbnail size from exhausting process memory.
        private const long MaxThumbnailBytes = 256L * 1024L * 1024L;

        public static Bitmap LoadBitmap(CoreLib coreLib, int width, int height, string path)
        {
            if (coreLib == null || string.IsNullOrEmpty(path) || width <= 0 || height <= 0)
                return null;

            // Divide before multiplying so the byte-count check cannot overflow.
            if ((long)width > MaxThumbnailBytes / 4L / height)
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
                    PixelFormat.Format32bppArgb,
                    new BitmapData());

                if (bitmapData != null && bitmapData.Scan0 != IntPtr.Zero &&
                    bitmapData.Width > 0 && bitmapData.Height > 0 && bitmapData.Stride != 0)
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
            catch (Exception)
            {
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
                    catch (Exception)
                    {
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
            if (imageInfo == null)
                return null;

            if (imageInfo.width > int.MaxValue || imageInfo.height > int.MaxValue)
                return null;

            return LoadBitmap(
                coreLib,
                (int)imageInfo.width,
                (int)imageInfo.height,
                imageInfo.path);
        }
    }
}
