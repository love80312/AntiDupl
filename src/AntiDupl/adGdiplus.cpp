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
#include <windows.h>
#include <gdiplus.h>
#include <memory>
#include <vector>
#include <cstdlib>
#include <cstring>
#pragma comment (lib, "GDIPlus.lib")

#include "adPerformance.h"
#include "adGdiplus.h"
#include "adImageExif.h"

namespace ad
{
    static const UINT MAX_GDIPLUS_DIMENSION = 32768;
    static const unsigned long long MAX_GDIPLUS_PIXELS = 64ULL * 1024ULL * 1024ULL;
    static const size_t MAX_GDIPLUS_METADATA_BYTES = 16U * 1024U * 1024U;
    static const size_t MAX_GDIPLUS_TEXT_BYTES = 1024U * 1024U;

    static bool IsAllowedBitmapSize(UINT width, UINT height)
    {
        if (width == 0 || height == 0 || width > MAX_GDIPLUS_DIMENSION || height > MAX_GDIPLUS_DIMENSION)
            return false;
        return (unsigned long long)width * (unsigned long long)height <= MAX_GDIPLUS_PIXELS;
    }

    bool GetEncoderClsid(const ::GUID & formatGuid, ::CLSID* pClsid)
    {
        if (pClsid == NULL)
            return false;

        UINT num = 0, size = 0;
        if (Gdiplus::GetImageEncodersSize(&num, &size) != Gdiplus::Ok || size == 0 || num == 0 ||
            (size_t)size > MAX_GDIPLUS_METADATA_BYTES)
            return false;

        Gdiplus::ImageCodecInfo *pImageCodecInfo = (Gdiplus::ImageCodecInfo*)malloc(size);
        if (pImageCodecInfo == NULL)
            return false;

        bool found = false;
        if (Gdiplus::GetImageEncoders(num, size, pImageCodecInfo) == Gdiplus::Ok)
        {
            for (UINT i = 0; i < num; ++i)
            {
                if (pImageCodecInfo[i].FormatID == formatGuid)
                {
                    *pClsid = pImageCodecInfo[i].Clsid;
                    found = true;
                    break;
                }
            }
        }

        free(pImageCodecInfo);
        return found;
    }

    static TImage::TFormat GetFormat(const GUID & guid)
    {
        if(guid == Gdiplus::ImageFormatBMP)
            return TImage::Bmp;
        else if(guid == Gdiplus::ImageFormatGIF)
            return TImage::Gif;
        else if(guid == Gdiplus::ImageFormatJPEG)
            return TImage::Jpeg;
        else if(guid == Gdiplus::ImageFormatPNG)
            return TImage::Png;
        else if(guid == Gdiplus::ImageFormatTIFF)
            return TImage::Tiff;
        else if(guid == Gdiplus::ImageFormatEMF)
            return TImage::Emf;
        else if(guid == Gdiplus::ImageFormatWMF)
            return TImage::Wmf;
        else if(guid == Gdiplus::ImageFormatEXIF)
            return TImage::Exif;
        else if(guid == Gdiplus::ImageFormatIcon)
            return TImage::Icon;
        else
            return TImage::None;
    }

    static TImage::TFormat GetFormat(Gdiplus::Bitmap *pBitmap)
    {
        GUID guid;
        if (pBitmap && pBitmap->GetRawFormat(&guid) == Gdiplus::Ok)
            return GetFormat(guid);
        return TImage::None;
    }

    static bool EnableCustomConversion(Gdiplus::Bitmap *pBitmap)
    {
        if (pBitmap == NULL)
            return false;

        Gdiplus::PixelFormat pixelFormat = pBitmap->GetPixelFormat();
        return pixelFormat == PixelFormat32bppARGB || pixelFormat == PixelFormat24bppRGB;
    }

    static bool CustomConversion(Gdiplus::BitmapData *pBitmapData, TView *pView)
    {
        if (pBitmapData == NULL || pView == NULL || pBitmapData->Scan0 == NULL || pView->data == NULL ||
            pBitmapData->Width == 0 || pBitmapData->Height == 0 ||
            pBitmapData->Width != pView->width || pBitmapData->Height != pView->height ||
            pBitmapData->Stride == 0 || pView->stride <= 0)
            return false;

        UINT width = pBitmapData->Width;
        UINT height = pBitmapData->Height;
        unsigned char *pSrc = (unsigned char *)pBitmapData->Scan0;
        unsigned char *pDst = pView->data;

        if (pBitmapData->PixelFormat == PixelFormat32bppARGB)
        {
            const unsigned long long sourceStride = pBitmapData->Stride < 0 ?
                (unsigned long long)(-(long long)pBitmapData->Stride) : (unsigned long long)pBitmapData->Stride;
            if (sourceStride < (unsigned long long)width * 4ULL ||
                (size_t)pView->stride < (size_t)width * 4U)
                return false;

            for (UINT row = 0; row < height; ++row)
            {
                memcpy(pDst, pSrc, (size_t)width * 4U);
                pDst += pView->stride;
                pSrc += pBitmapData->Stride;
            }
        }
        else if (pBitmapData->PixelFormat == PixelFormat24bppRGB)
        {
            const unsigned long long sourceStride = pBitmapData->Stride < 0 ?
                (unsigned long long)(-(long long)pBitmapData->Stride) : (unsigned long long)pBitmapData->Stride;
            if (sourceStride < (unsigned long long)width * 3ULL ||
                (size_t)pView->stride < (size_t)width * 4U)
                return false;
            SimdBgrToBgra(pSrc, width, height, pBitmapData->Stride, pDst, pView->stride, 0xFF);
        }
        else
        {
            return false;
        }

        return true;
    }

    static TView* GetView(Gdiplus::Bitmap *pBitmap)
    {
        if (pBitmap == NULL || pBitmap->GetLastStatus() != Gdiplus::Ok)
            return NULL;

        UINT width = pBitmap->GetWidth();
        UINT height = pBitmap->GetHeight();
        if (!IsAllowedBitmapSize(width, height))
            return NULL;

        std::unique_ptr<TView> pView;
        if (EnableCustomConversion(pBitmap))
        {
            Gdiplus::Rect rect(0, 0, (INT)width, (INT)height);
            Gdiplus::BitmapData bitmapData;
            ZeroMemory(&bitmapData, sizeof(bitmapData));
            if (pBitmap->LockBits(&rect, Gdiplus::ImageLockModeRead, pBitmap->GetPixelFormat(), &bitmapData) != Gdiplus::Ok)
                return NULL;

            bool converted = false;
            try
            {
                pView.reset(new TView(width, height, TView::Bgra32, NULL));
                if (pView.get() != NULL && pView->data != NULL)
                    converted = CustomConversion(&bitmapData, pView.get());
            }
            catch (...)
            {
                pBitmap->UnlockBits(&bitmapData);
                throw;
            }

            Gdiplus::Status unlockStatus = pBitmap->UnlockBits(&bitmapData);
            if (!converted || unlockStatus != Gdiplus::Ok)
                return NULL;
        }
        else
        {
            pView.reset(new TView(width, height, TView::Bgra32, NULL));
            if (pView.get() == NULL || pView->data == NULL)
                return NULL;

            Gdiplus::Bitmap dst((INT)width, (INT)height, (INT)pView->stride, PixelFormat32bppARGB, pView->data);
            if (dst.GetLastStatus() != Gdiplus::Ok)
                return NULL;

            Gdiplus::Graphics graphics(&dst);
            if (graphics.GetLastStatus() != Gdiplus::Ok ||
                graphics.DrawImage(pBitmap, 0, 0, (INT)width, (INT)height) != Gdiplus::Ok)
                return NULL;
        }

        return pView.release();
    }

    static void FullExifStruct(TString *structProperty, const Gdiplus::PropertyItem *gdiProp, TImageExif *imageExif)
    {
        if (structProperty == NULL || gdiProp == NULL || imageExif == NULL ||
            gdiProp->length == 0 || gdiProp->length > MAX_GDIPLUS_TEXT_BYTES || gdiProp->value == NULL)
            return;

        // PropertyItem::value is length-delimited; do not read beyond its buffer
        // looking for a NUL terminator supplied by the image file.
        std::vector<char> boundedText((size_t)gdiProp->length + 1U, '\0');
        memcpy(&boundedText[0], gdiProp->value, (size_t)gdiProp->length);
        TString str(&boundedText[0]);
        str.Trim();
        if (str.length() > 0)
        {
            structProperty->assign(str);
            imageExif->isEmpty = false;
        }
    }

    static void GetExifProperty(Gdiplus::Bitmap *pBitmap, TImageExif *pImageExif)
    {
        if (pBitmap == NULL || pImageExif == NULL)
            return;

        UINT size = 0;
        UINT count = 0;
        if (pBitmap->GetPropertySize(&size, &count) != Gdiplus::Ok || size == 0 || count == 0 ||
            (size_t)size > MAX_GDIPLUS_METADATA_BYTES || count > size / sizeof(Gdiplus::PropertyItem))
            return;

        Gdiplus::PropertyItem *pPropBuffer = (Gdiplus::PropertyItem*)malloc(size);
        if (pPropBuffer == NULL)
            return;

        if (pBitmap->GetAllPropertyItems(size, count, pPropBuffer) == Gdiplus::Ok)
        {
            for (UINT j = 0; j < count; ++j)
            {
                Gdiplus::PropertyItem &it = pPropBuffer[j];
                if (!it.length || !it.value || it.length > MAX_GDIPLUS_TEXT_BYTES)
                    continue;

                switch (it.id)
                {
                case PropertyTagImageDescription:
                    FullExifStruct(&pImageExif->imageDescription, &it, pImageExif);
                    break;
                case PropertyTagEquipMake:
                    FullExifStruct(&pImageExif->equipMake, &it, pImageExif);
                    break;
                case PropertyTagEquipModel:
                    FullExifStruct(&pImageExif->equipModel, &it, pImageExif);
                    break;
                case PropertyTagSoftwareUsed:
                    FullExifStruct(&pImageExif->softwareUsed, &it, pImageExif);
                    break;
                case PropertyTagDateTime:
                    FullExifStruct(&pImageExif->dateTime, &it, pImageExif);
                    break;
                case PropertyTagArtist:
                    FullExifStruct(&pImageExif->artist, &it, pImageExif);
                    break;
                case PropertyTagExifUserComment:
                    FullExifStruct(&pImageExif->userComment, &it, pImageExif);
                    break;
                }
            }
        }

        free(pPropBuffer);
    }

    // Загрузка изображения с помощью GDI+.
    TGdiplus* TGdiplus::Load(HGLOBAL hGlobal)
    {
        AD_FUNCTION_PERFORMANCE_TEST

        if (hGlobal == NULL)
            return NULL;

        TImageExif imageExif;
        TImage::TFormat format = TImage::None;
        std::unique_ptr<TView> pView;
        IStream *pStream = NULL;

        if (::CreateStreamOnHGlobal(hGlobal, FALSE, &pStream) != S_OK || pStream == NULL)
            return NULL;

        try
        {
            std::unique_ptr<Gdiplus::Bitmap> pBitmap(Gdiplus::Bitmap::FromStream(pStream));
            if (pBitmap.get() != NULL && pBitmap->GetLastStatus() == Gdiplus::Ok)
            {
                UINT width = pBitmap->GetWidth();
                UINT height = pBitmap->GetHeight();
                if (IsAllowedBitmapSize(width, height))
                {
                    format = GetFormat(pBitmap.get());
                    pView.reset(GetView(pBitmap.get()));
                    if (pView.get() != NULL)
                    {
                        try
                        {
                            GetExifProperty(pBitmap.get(), &imageExif);
                        }
                        catch (...)
                        {
                            // EXIF metadata is optional; preserve a successfully decoded image.
                        }
                        AD_PERFORMANCE_TEST_SET_SIZE((size_t)width * (size_t)height)
                    }
                }
            }
        }
        catch (...)
        {
            pView.reset();
        }

        pStream->Release();

        if (pView.get() == NULL)
            return NULL;

        std::unique_ptr<TGdiplus> pGdiplus(new TGdiplus());
        pGdiplus->m_exifInfo = imageExif;
        pGdiplus->m_pView = pView.release();
        pGdiplus->m_format = format;
        return pGdiplus.release();
    }

    // GDI+ decodes lazily; this path only reads metadata for images decoded by another library.
    bool TGdiplus::LoadExif(HGLOBAL hGlobal, TImageExif &imageExif)
    {
        if (hGlobal == NULL)
            return false;

        bool loaded = false;
        IStream *pStream = NULL;
        if (::CreateStreamOnHGlobal(hGlobal, FALSE, &pStream) != S_OK || pStream == NULL)
            return false;

        try
        {
            std::unique_ptr<Gdiplus::Bitmap> pBitmap(Gdiplus::Bitmap::FromStream(pStream));
            if (pBitmap.get() != NULL && pBitmap->GetLastStatus() == Gdiplus::Ok)
            {
                GetExifProperty(pBitmap.get(), &imageExif);
                loaded = true;
            }
        }
        catch (...)
        {
            loaded = false;
        }

        pStream->Release();
        return loaded;
    }

    bool TGdiplus::Save(const TView *pView, const TChar *fileName, TImage::TFormat format)
    {
        if (pView == NULL || pView->data == NULL || pView->width == 0 || pView->height == 0 || fileName == NULL)
            return false;
        if (pView->width > MAX_GDIPLUS_DIMENSION || pView->height > MAX_GDIPLUS_DIMENSION ||
            (unsigned long long)pView->width * (unsigned long long)pView->height > MAX_GDIPLUS_PIXELS ||
            pView->stride <= 0 || (size_t)pView->stride < (size_t)pView->width * 4U)
            return false;

        Gdiplus::PixelFormat pixelFormat;
        switch(pView->format)
        {
        case TView::Bgra32:
            pixelFormat = PixelFormat32bppARGB;
            break;
        default:
            return false;
        }

        ::GUID imageFormatId;
        switch(format)
        {
        case TImage::Png:
            imageFormatId = Gdiplus::ImageFormatPNG;
            break;
        default:
            return false;
        }

        ::CLSID codecClsid;
        if (GetEncoderClsid(imageFormatId, &codecClsid))
        {
            Gdiplus::Bitmap bitmap((INT)pView->width, (INT)pView->height, (INT)pView->stride, pixelFormat, pView->data);
            if (bitmap.GetLastStatus() != Gdiplus::Ok)
                return false;
            return bitmap.Save(TString(fileName).ToWString().c_str(), &codecClsid, 0) == Gdiplus::Ok;
        }
        return false;
    }
}
