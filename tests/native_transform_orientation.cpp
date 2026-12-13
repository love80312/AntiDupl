#define NOMINMAX

#include <Windows.h>
#include <gdiplus.h>

#include <algorithm>
#include <cstdint>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <limits>
#include <memory>
#include <cwchar>
#include <initializer_list>
#include <stdexcept>
#include <string>
#include <vector>

#include "AntiDupl.h"

#pragma comment(lib, "Gdiplus.lib")

namespace
{
    using CreateWFunction = adEngineHandle(__cdecl*)(const adCharW*);
    using ReleaseFunction = adError(__cdecl*)(adEngineHandle);
    using SearchFunction = adError(__cdecl*)(adEngineHandle);
    using PathSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathPtrW, adSize);
    using PathWithSubFolderSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathWSFPtr, adSize);
    using OptionsGetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using OptionsSetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using StatisticGetFunction = adError(__cdecl*)(adEngineHandle, adStatisticPtr);
    using ResultGetWFunction = adError(__cdecl*)(adEngineHandle, adSizePtr, adResultPtrW, adSizePtr);

    struct Api
    {
        HMODULE module = nullptr;
        CreateWFunction createW = nullptr;
        ReleaseFunction release = nullptr;
        SearchFunction search = nullptr;
        PathSetWFunction pathSetW = nullptr;
        PathWithSubFolderSetWFunction pathWithSubFolderSetW = nullptr;
        OptionsGetFunction optionsGet = nullptr;
        OptionsSetFunction optionsSet = nullptr;
        StatisticGetFunction statisticGet = nullptr;
        ResultGetWFunction resultGetW = nullptr;

        explicit Api(const std::filesystem::path& dllDirectory)
        {
            const std::filesystem::path dllPath = dllDirectory / L"AntiDupl.dll";
            if (!std::filesystem::is_regular_file(dllPath))
                throw std::runtime_error("AntiDupl.dll was not found in the portable package.");

            if (!SetDllDirectoryW(dllDirectory.c_str()))
                throw std::runtime_error("SetDllDirectoryW failed; Win32 error=" + std::to_string(GetLastError()));

            module = LoadLibraryW(dllPath.c_str());
            if (module == nullptr)
                throw std::runtime_error("LoadLibraryW failed; Win32 error=" + std::to_string(GetLastError()));

            try
            {
                createW = Resolve<CreateWFunction>("adCreateW");
                release = Resolve<ReleaseFunction>("adRelease");
                search = Resolve<SearchFunction>("adSearch");
                pathSetW = Resolve<PathSetWFunction>("adPathSetW");
                pathWithSubFolderSetW = Resolve<PathWithSubFolderSetWFunction>("adPathWithSubFolderSetW");
                optionsGet = Resolve<OptionsGetFunction>("adOptionsGet");
                optionsSet = Resolve<OptionsSetFunction>("adOptionsSet");
                statisticGet = Resolve<StatisticGetFunction>("adStatisticGet");
                resultGetW = Resolve<ResultGetWFunction>("adResultGetW");
            }
            catch (...)
            {
                FreeLibrary(module);
                module = nullptr;
                throw;
            }
        }

        Api(const Api&) = delete;
        Api& operator=(const Api&) = delete;

        ~Api()
        {
            if (module != nullptr)
                FreeLibrary(module);
            SetDllDirectoryW(nullptr);
        }

    private:
        template <typename Function>
        Function Resolve(const char* name)
        {
            const FARPROC address = GetProcAddress(module, name);
            if (address == nullptr)
                throw std::runtime_error(std::string("Missing AntiDupl export: ") + name);

            static_assert(sizeof(Function) == sizeof(FARPROC), "Unexpected Windows function-pointer size.");
            Function function = nullptr;
            std::memcpy(&function, &address, sizeof(function));
            return function;
        }
    };

    struct EngineGuard
    {
        Api& api;
        adEngineHandle handle;

        EngineGuard(Api& apiValue, const std::filesystem::path& userDirectory)
            : api(apiValue), handle(nullptr)
        {
            std::error_code error;
            std::filesystem::create_directories(userDirectory, error);
            if (error)
                throw std::runtime_error("Could not create user directory: " + error.message());
            handle = api.createW(userDirectory.c_str());
            if (handle == nullptr)
                throw std::runtime_error("adCreateW failed.");
        }

        EngineGuard(const EngineGuard&) = delete;
        EngineGuard& operator=(const EngineGuard&) = delete;

        ~EngineGuard()
        {
            if (handle != nullptr)
                (void)api.release(handle);
        }
    };

#pragma pack(push, 1)
    struct BitmapFileHeader
    {
        std::uint16_t signature;
        std::uint32_t fileSize;
        std::uint16_t reserved1;
        std::uint16_t reserved2;
        std::uint32_t pixelOffset;
    };

    struct BitmapInfoHeader
    {
        std::uint32_t headerSize;
        std::int32_t width;
        std::int32_t height;
        std::uint16_t planes;
        std::uint16_t bitsPerPixel;
        std::uint32_t compression;
        std::uint32_t imageSize;
        std::int32_t horizontalResolution;
        std::int32_t verticalResolution;
        std::uint32_t colorsUsed;
        std::uint32_t importantColors;
    };
#pragma pack(pop)

    struct Pixel
    {
        std::uint8_t red;
        std::uint8_t green;
        std::uint8_t blue;
    };

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    class GdiplusSession
    {
    public:
        GdiplusSession()
        {
            Gdiplus::GdiplusStartupInput startupInput;
            const Gdiplus::Status status = Gdiplus::GdiplusStartup(
                &m_token, &startupInput, nullptr);
            Require(status == Gdiplus::Ok,
                "GdiplusStartup failed; status=" + std::to_string(static_cast<int>(status)));
        }

        GdiplusSession(const GdiplusSession&) = delete;
        GdiplusSession& operator=(const GdiplusSession&) = delete;

        ~GdiplusSession()
        {
            if (m_token != 0)
                Gdiplus::GdiplusShutdown(m_token);
        }

    private:
        ULONG_PTR m_token = 0;
    };

    CLSID GetPngEncoderClsid()
    {
        UINT encoderCount = 0;
        UINT bufferSize = 0;
        const Gdiplus::Status sizeStatus = Gdiplus::GetImageEncodersSize(
            &encoderCount, &bufferSize);
        Require(sizeStatus == Gdiplus::Ok && encoderCount > 0 && bufferSize > 0,
            "Could not query the GDI+ image encoders.");

        std::vector<std::uint8_t> buffer(static_cast<std::size_t>(bufferSize));
        auto* encoders = reinterpret_cast<Gdiplus::ImageCodecInfo*>(buffer.data());
        const Gdiplus::Status encoderStatus = Gdiplus::GetImageEncoders(
            encoderCount, bufferSize, encoders);
        Require(encoderStatus == Gdiplus::Ok,
            "Could not enumerate the GDI+ image encoders.");

        for (UINT index = 0; index < encoderCount; ++index)
        {
            if (encoders[index].MimeType != nullptr &&
                std::wcscmp(encoders[index].MimeType, L"image/png") == 0)
                return encoders[index].Clsid;
        }
        throw std::runtime_error("The GDI+ PNG encoder is unavailable.");
    }

    void WriteRotatedPng(const std::filesystem::path& sourcePath,
        const std::filesystem::path& targetPath, unsigned int clockwiseDegrees,
        const CLSID& pngEncoder)
    {
        Gdiplus::Bitmap image(sourcePath.c_str(), FALSE);
        Require(image.GetLastStatus() == Gdiplus::Ok &&
            image.GetWidth() > 0 && image.GetHeight() > 0,
            "GDI+ could not decode the real-image rotation fixture: " + sourcePath.string());
        const unsigned long long pixelCount =
            static_cast<unsigned long long>(image.GetWidth()) * image.GetHeight();
        Require(image.GetWidth() <= 32768u && image.GetHeight() <= 32768u &&
            pixelCount <= 64ULL * 1024ULL * 1024ULL,
            "Real-image rotation fixture exceeds AntiDupl's supported image-size limits: " +
            sourcePath.string());

        Gdiplus::RotateFlipType rotateType = Gdiplus::RotateNoneFlipNone;
        switch (clockwiseDegrees)
        {
        case 0u:
            rotateType = Gdiplus::RotateNoneFlipNone;
            break;
        case 90u:
            rotateType = Gdiplus::Rotate90FlipNone;
            break;
        case 180u:
            rotateType = Gdiplus::Rotate180FlipNone;
            break;
        case 270u:
            rotateType = Gdiplus::Rotate270FlipNone;
            break;
        default:
            throw std::runtime_error("Unsupported real-image fixture rotation.");
        }

        const Gdiplus::Status rotateStatus = image.RotateFlip(rotateType);
        Require(rotateStatus == Gdiplus::Ok,
            "GDI+ could not rotate the real-image fixture: " + sourcePath.string());

        std::error_code error;
        std::filesystem::create_directories(targetPath.parent_path(), error);
        Require(!error, "Could not create rotated real-image fixture directory: " + error.message());

        // PNG is lossless. A JPEG sample is decoded once by GDI+ and then
        // written as PNG so the test does not add another lossy JPEG encode.
        const Gdiplus::Status saveStatus = image.Save(targetPath.c_str(), &pngEncoder, nullptr);
        Require(saveStatus == Gdiplus::Ok,
            "GDI+ could not save the lossless rotated fixture: " + targetPath.string());
    }

    Pixel PatternPixel(std::uint32_t x, std::uint32_t y)
    {
        const std::uint32_t mixed = x * 37u + y * 53u + x * y * 7u +
            ((x / 8u) * 19u) ^ ((y / 8u) * 31u);
        std::uint8_t value = static_cast<std::uint8_t>(mixed & 0xFFu);
        if (x > 72u && x < 111u && y > 9u && y < 43u)
            value = static_cast<std::uint8_t>(value / 3u);
        if (x > 13u && x < 36u && y > 79u && y < 119u)
            value = static_cast<std::uint8_t>(255u - value);
        return Pixel{ value, static_cast<std::uint8_t>((value * 3u + x) & 0xFFu),
            static_cast<std::uint8_t>((value * 5u + y) & 0xFFu) };
    }

    Pixel RotatedPixel(std::uint32_t x, std::uint32_t y,
        std::uint32_t side, unsigned int clockwiseDegrees)
    {
        switch (clockwiseDegrees)
        {
        case 90u:
            return PatternPixel(y, side - 1u - x);
        case 180u:
            return PatternPixel(side - 1u - x, side - 1u - y);
        case 270u:
            return PatternPixel(side - 1u - y, x);
        default:
            return PatternPixel(x, y);
        }
    }

    template <typename PixelFactory>
    void WriteBitmap(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, PixelFactory pixelFactory)
    {
        Require(width > 0u && height > 0u,
            "Bitmap fixture dimensions must be non-zero.");

        std::error_code error;
        std::filesystem::create_directories(path.parent_path(), error);
        Require(!error, "Could not create bitmap directory: " + error.message());

        const std::uint32_t rowBytes = (width * 3u + 3u) & ~3u;
        const std::size_t pixelBytes = static_cast<std::size_t>(rowBytes) * height;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42u;
        fileHeader.fileSize = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader) + pixelBytes);
        fileHeader.pixelOffset = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader));

        BitmapInfoHeader infoHeader{};
        infoHeader.headerSize = static_cast<std::uint32_t>(sizeof(BitmapInfoHeader));
        infoHeader.width = static_cast<std::int32_t>(width);
        infoHeader.height = static_cast<std::int32_t>(height);
        infoHeader.planes = 1u;
        infoHeader.bitsPerPixel = 24u;
        infoHeader.compression = 0u;
        infoHeader.imageSize = static_cast<std::uint32_t>(pixelBytes);
        infoHeader.horizontalResolution = 2835;
        infoHeader.verticalResolution = 2835;

        std::vector<std::uint8_t> pixels(pixelBytes, 0u);
        for (std::uint32_t fileY = 0; fileY < height; ++fileY)
        {
            const std::uint32_t logicalY = height - 1u - fileY;
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const Pixel pixel = pixelFactory(x, logicalY);
                const std::size_t offset = static_cast<std::size_t>(fileY) * rowBytes +
                    static_cast<std::size_t>(x) * 3u;
                pixels[offset] = pixel.blue;
                pixels[offset + 1u] = pixel.green;
                pixels[offset + 2u] = pixel.red;
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create bitmap: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader),
            static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(&infoHeader),
            static_cast<std::streamsize>(sizeof(infoHeader)));
        output.write(reinterpret_cast<const char*>(pixels.data()),
            static_cast<std::streamsize>(pixels.size()));
        Require(output.good(), "Could not finish writing bitmap: " + path.string());
    }

    template <typename PixelFactory>
    void WriteBitmap(const std::filesystem::path& path, std::uint32_t side,
        PixelFactory pixelFactory)
    {
        WriteBitmap(path, side, side, pixelFactory);
    }

    void ConfigureEngine(Api& api, adEngineHandle engine,
        const std::filesystem::path& searchDirectory,
        adAlgorithmComparing algorithm, double threshold,
        bool allowDifferentDimensions)
    {
        adSearchOptions searchOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_SEARCH, &searchOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_SEARCH) failed.");
        searchOptions.system = FALSE;
        searchOptions.hidden = FALSE;
        searchOptions.JPEG = TRUE;
        searchOptions.BMP = TRUE;
        searchOptions.PNG = TRUE;
        searchOptions.GIF = FALSE;
        searchOptions.TIFF = FALSE;
        searchOptions.EMF = FALSE;
        searchOptions.WMF = FALSE;
        searchOptions.EXIF = FALSE;
        searchOptions.ICON = FALSE;
        searchOptions.JP2 = FALSE;
        searchOptions.PSD = FALSE;
        searchOptions.DDS = FALSE;
        searchOptions.TGA = FALSE;
        searchOptions.WEBP = FALSE;
        searchOptions.HEIF = FALSE;
        searchOptions.AVIF = FALSE;
        searchOptions.JXL = FALSE;
        Require(api.optionsSet(engine, AD_OPTIONS_SEARCH, &searchOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_SEARCH) failed.");

        adCompareOptions compareOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_COMPARE, &compareOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_COMPARE) failed.");
        compareOptions.checkOnEquality = TRUE;
        compareOptions.transformedImage = TRUE;
        compareOptions.shiftedImage = FALSE;
        compareOptions.sizeControl = allowDifferentDimensions ? FALSE : TRUE;
        compareOptions.typeControl = FALSE;
        compareOptions.ratioControl = FALSE;
        compareOptions.thresholdDifference = threshold;
        compareOptions.compareInsideOneFolder = TRUE;
        compareOptions.compareInsideOneSearchPath = TRUE;
        compareOptions.algorithmComparing = algorithm;
        compareOptions.skipHardlinks = FALSE;
        compareOptions.compareSameFileName = FALSE;
        Require(api.optionsSet(engine, AD_OPTIONS_COMPARE, &compareOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_COMPARE) failed.");

        adDefectOptions defectOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_DEFECT, &defectOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_DEFECT) failed.");
        defectOptions.checkOnDefect = FALSE;
        defectOptions.checkOnBlockiness = FALSE;
        defectOptions.checkOnBlurring = FALSE;
        Require(api.optionsSet(engine, AD_OPTIONS_DEFECT, &defectOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_DEFECT) failed.");

        adAdvancedOptions advancedOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_ADVANCED, &advancedOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_ADVANCED) failed.");
        advancedOptions.collectThreadCount = 1;
        advancedOptions.compareThreadCount = 1;
        advancedOptions.reducedImageSize = 32;
        advancedOptions.ignoreFrameWidth = 0;
        advancedOptions.resultCountMax = 100;
        Require(api.optionsSet(engine, AD_OPTIONS_ADVANCED, &advancedOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_ADVANCED) failed.");

        Require(api.pathSetW(engine, AD_PATH_IGNORE, nullptr, 0) == AD_OK,
            "Could not clear ignored paths.");

        const std::wstring searchPath = searchDirectory.wstring();
        Require(!searchPath.empty() && searchPath.size() + 1u <= MAX_PATH_EX,
            "Transform regression fixture path is empty or exceeds MAX_PATH_EX.");
        adPathWSF searchPaths[1]{};
        std::wmemcpy(searchPaths[0], searchPath.c_str(), searchPath.size() + 1u);
        searchPaths[0][MAX_PATH_EX] = TRUE;
        Require(api.pathWithSubFolderSetW(engine, AD_PATH_SEARCH, searchPaths, 1) == AD_OK,
            "Could not set the transform regression search path.");
    }

    adTransformType RunPair(Api& api,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& searchDirectory,
        adAlgorithmComparing algorithm, double threshold, bool allowDifferentDimensions,
        const std::string& label, double* resultDifference = nullptr)
    {
        EngineGuard engine(api, userDirectory);
        ConfigureEngine(api, engine.handle, searchDirectory, algorithm, threshold,
            allowDifferentDimensions);
        Require(api.search(engine.handle) == AD_OK, "adSearch failed: " + label);

        adStatistic statistics{};
        Require(api.statisticGet(engine.handle, &statistics) == AD_OK,
            "adStatisticGet failed: " + label);
        Require(statistics.searchedImageNumber == 2,
            "Expected exactly two images for " + label + ", got " +
            std::to_string(statistics.searchedImageNumber));
        Require(statistics.duplImagePairNumber == 1,
            "Expected exactly one duplicate pair for " + label + ", got " +
            std::to_string(statistics.duplImagePairNumber));

        adSize start = 0;
        adSize count = 1;
        std::unique_ptr<adResultW> result(new adResultW{});
        Require(api.resultGetW(engine.handle, &start, result.get(), &count) == AD_OK,
            "adResultGetW failed: " + label);
        Require(count == 1 && result->type == AD_RESULT_DUPL_IMAGE_PAIR,
            "Could not retrieve exactly one duplicate-pair result for " + label);

        const std::wstring firstPath(result->first.path);
        const std::wstring secondPath(result->second.path);
        Require(firstPath < secondPath,
            "Result pair orientation is not path-canonical for " + label);

        if (resultDifference != nullptr)
            *resultDifference = result->difference;

        const adTransformType transform = result->transform;
        std::cout << "PASS " << label << ": transform=" << static_cast<int>(transform)
            << ", difference=" << result->difference << '\n';
        return transform;
    }

    adTransformType ExpectedTransform(unsigned int clockwiseDegrees, bool originalIsFirst)
    {
        // The core's Turn operation is counter-clockwise. The transform stored
        // in the result describes how the path-sorted first image aligns to the
        // second, so the expected enum depends on which file occupies the first
        // path position.
        unsigned int degrees = clockwiseDegrees;
        if (originalIsFirst && degrees != 180u)
            degrees = 360u - degrees;
        switch (degrees)
        {
        case 90u: return AD_TRANSFORM_TURN_90;
        case 180u: return AD_TRANSFORM_TURN_180;
        case 270u: return AD_TRANSFORM_TURN_270;
        default: return AD_TRANSFORM_TURN_0;
        }
    }

    void RunSyntheticRotationTests(Api& api, const std::filesystem::path& fixtureRoot,
        const std::filesystem::path& userRoot)
    {
        struct AlgorithmCase
        {
            adAlgorithmComparing algorithm;
            double threshold;
            const char* name;
        };
        // Match the strict exact-duplicate thresholds already exercised by
        // native_algorithm_accuracy.cpp. Rotated copies are lossless, so the
        // orientation test must not depend on permissive thresholds.
        const AlgorithmCase algorithms[] = {
            { AD_COMPARING_SQUARED_SUM, 1.0, "SquaredSum" },
            { AD_COMPARING_SSIM, 1.0, "SSIM" },
            { AD_COMPARING_LOCAL_COLOR, 4.0, "LocalColor" },
            { AD_COMPARING_BLOCK_SSIM, 1.0, "BlockSSIM" },
            { AD_COMPARING_HYBRID, 4.0, "Hybrid" }
        };
        const unsigned int rotations[] = { 0u, 90u, 180u, 270u };
        constexpr std::uint32_t side = 128u;

        for (const AlgorithmCase& algorithm : algorithms)
        {
            for (const unsigned int degrees : rotations)
            {
                for (const bool originalIsFirst : { true, false })
                {
                    const std::string orderName = originalIsFirst ? "original-first" : "rotated-first";
                    const std::string label = std::string(algorithm.name) + " " +
                        std::to_string(degrees) + "deg " + orderName;
                    const std::filesystem::path caseRoot = fixtureRoot / label;
                    const std::filesystem::path firstDirectory = caseRoot / L"folder-a";
                    const std::filesystem::path secondDirectory = caseRoot / L"folder-b";
                    const std::filesystem::path originalPath = originalIsFirst ?
                        firstDirectory / L"original.bmp" : secondDirectory / L"original.bmp";
                    const std::filesystem::path rotatedPath = originalIsFirst ?
                        secondDirectory / L"rotated.bmp" : firstDirectory / L"rotated.bmp";

                    WriteBitmap(originalPath, side, [](std::uint32_t x, std::uint32_t y)
                    {
                        return PatternPixel(x, y);
                    });
                    WriteBitmap(rotatedPath, side, [degrees, side](std::uint32_t x, std::uint32_t y)
                    {
                        return RotatedPixel(x, y, side, degrees);
                    });

                    const adTransformType expected = ExpectedTransform(degrees, originalIsFirst);
                    const adTransformType actual = RunPair(api,
                        userRoot / label, caseRoot, algorithm.algorithm, algorithm.threshold, false, label);
                    Require(actual == expected,
                        "Wrong transform for " + label + ": expected " +
                        std::to_string(static_cast<int>(expected)) + ", got " +
                        std::to_string(static_cast<int>(actual)));
                }
            }
        }
    }

    void RunSampleOrientationTest(Api& api, const std::filesystem::path& repositoryRoot,
        const std::filesystem::path& fixtureRoot, const std::filesystem::path& userRoot,
        const CLSID& pngEncoder)
    {
        struct SampleCase
        {
            const wchar_t* relativePath;
            const char* name;
        };
        const SampleCase samples[] = {
            { L"AntiDupl_Rotation_Test_Dataset/real_image_fixtures/186_194.png", "sample-png" },
            { L"AntiDupl_Rotation_Test_Dataset/real_image_fixtures/k568agotp14087_0179.jpg", "sample-jpeg" }
        };
        const unsigned int rotations[] = { 0u, 90u, 180u, 270u };

        // Each real sample is tested against its own losslessly rotated copies.
        // These fixtures now live with the rotation test data, not in a root SAMPLE folder.
        // The original distinct-page pair remains a separate threshold-20 negative test.
        for (const SampleCase& sample : samples)
        {
            const std::filesystem::path sourcePath = repositoryRoot / sample.relativePath;
            Require(std::filesystem::is_regular_file(sourcePath),
                std::string("Missing real-image orientation fixture: ") + sample.name +
                " (" + sourcePath.string() + ")");

            const std::filesystem::path canonicalSource = fixtureRoot / L"generated-real-samples" /
                (std::string(sample.name) + "-canonical.png");
            WriteRotatedPng(sourcePath, canonicalSource, 0u, pngEncoder);

            for (const unsigned int degrees : rotations)
            {
                const std::string rotationName = std::to_string(degrees) + "deg";
                const std::filesystem::path rotatedMaster = fixtureRoot / L"generated-real-samples" /
                    (std::string(sample.name) + "-" + rotationName + ".png");
                WriteRotatedPng(canonicalSource, rotatedMaster, degrees, pngEncoder);

                for (const bool originalIsFirst : { true, false })
                {
                    const std::string orderName = originalIsFirst ? "original-first" : "rotated-first";
                    const std::string label = std::string(sample.name) + " " + rotationName + " " + orderName;
                    const std::filesystem::path caseRoot = fixtureRoot / label;
                    const std::filesystem::path originalDirectory = originalIsFirst ?
                        caseRoot / L"folder-a" : caseRoot / L"folder-b";
                    const std::filesystem::path rotatedDirectory = originalIsFirst ?
                        caseRoot / L"folder-b" : caseRoot / L"folder-a";
                    const std::filesystem::path originalTarget = originalDirectory / L"original.png";
                    const std::filesystem::path rotatedTarget = rotatedDirectory / L"rotated.png";

                    std::error_code error;
                    std::filesystem::create_directories(originalDirectory, error);
                    Require(!error, "Could not create original real-image fixture directory: " + error.message());
                    std::filesystem::create_directories(rotatedDirectory, error);
                    Require(!error, "Could not create rotated real-image fixture directory: " + error.message());
                    std::filesystem::copy_file(canonicalSource, originalTarget,
                        std::filesystem::copy_options::overwrite_existing, error);
                    Require(!error, "Could not copy canonical real-image fixture: " + error.message());
                    std::filesystem::copy_file(rotatedMaster, rotatedTarget,
                        std::filesystem::copy_options::overwrite_existing, error);
                    Require(!error, "Could not copy rotated real-image fixture: " + error.message());

                    const adTransformType expected = ExpectedTransform(degrees, originalIsFirst);
                    const adTransformType actual = RunPair(api,
                        userRoot / label, caseRoot,
                        AD_COMPARING_BLOCK_SSIM, 5.0, true, label);
                    Require(actual == expected,
                        "Wrong real-image BlockSSIM transform for " + label + ": expected " +
                        std::to_string(static_cast<int>(expected)) + ", got " +
                        std::to_string(static_cast<int>(actual)));
                }
            }
        }
    }

    void CopySamplePair(const std::filesystem::path& firstSource,
        const std::filesystem::path& secondSource, const std::filesystem::path& caseRoot)
    {
        const std::filesystem::path firstTarget = caseRoot / L"folder-a" / firstSource.filename();
        const std::filesystem::path secondTarget = caseRoot / L"folder-b" / secondSource.filename();
        std::error_code error;
        std::filesystem::create_directories(firstTarget.parent_path(), error);
        Require(!error, "Could not create first sample-pair fixture directory: " + error.message());
        std::filesystem::create_directories(secondTarget.parent_path(), error);
        Require(!error, "Could not create second sample-pair fixture directory: " + error.message());
        std::filesystem::copy_file(firstSource, firstTarget,
            std::filesystem::copy_options::overwrite_existing, error);
        Require(!error, "Could not copy first sample-pair fixture: " + error.message());
        std::filesystem::copy_file(secondSource, secondTarget,
            std::filesystem::copy_options::overwrite_existing, error);
        Require(!error, "Could not copy second sample-pair fixture: " + error.message());
    }

    void RunDifferentSampleNegativeTest(Api& api, const std::filesystem::path& repositoryRoot,
        const std::filesystem::path& fixtureRoot, const std::filesystem::path& userRoot)
    {
        const std::filesystem::path firstSource = repositoryRoot /
            L"AntiDupl_Rotation_Test_Dataset/real_image_fixtures/186_194.png";
        const std::filesystem::path secondSource = repositoryRoot /
            L"AntiDupl_Rotation_Test_Dataset/real_image_fixtures/k568agotp14087_0179.jpg";
        Require(std::filesystem::is_regular_file(firstSource) &&
            std::filesystem::is_regular_file(secondSource),
            "The two distinct-page negative-test fixtures are missing from real_image_fixtures.");

        const std::filesystem::path caseRoot = fixtureRoot / L"different-author-pages-negative";
        CopySamplePair(firstSource, secondSource, caseRoot);

        EngineGuard engine(api, userRoot / L"different-author-pages-negative");
        ConfigureEngine(api, engine.handle, caseRoot,
            AD_COMPARING_BLOCK_SSIM, 20.0, true);
        Require(api.search(engine.handle) == AD_OK,
            "adSearch failed for the distinct author-page negative test.");

        adStatistic statistics{};
        Require(api.statisticGet(engine.handle, &statistics) == AD_OK,
            "adStatisticGet failed for the distinct author-page negative test.");
        Require(statistics.searchedImageNumber == 2,
            "The distinct author-page negative test did not load exactly two images.");
        Require(statistics.duplImagePairNumber == 0,
            "BlockSSIM falsely grouped the two distinct author-information pages at threshold 20.");
        std::cout << "PASS BlockSSIM rejects the two distinct author-information pages at threshold 20\n";
    }

    void RunSymmetricImageMinimumDifferenceFloorTieTest(Api& api,
        const std::filesystem::path& fixtureRoot,
        const std::filesystem::path& userRoot)
    {
        const std::filesystem::path caseRoot = fixtureRoot / L"symmetric-image-exact-transform-tie";
        const std::filesystem::path firstPath = caseRoot / L"folder-a" / L"first.bmp";
        const std::filesystem::path secondPath = caseRoot / L"folder-b" / L"second.bmp";
        constexpr std::uint32_t side = 128u;

        const auto solidPixel = [](std::uint32_t, std::uint32_t)
        {
            return Pixel{ 127u, 127u, 127u };
        };
        WriteBitmap(firstPath, side, solidPixel);
        WriteBitmap(secondPath, side, solidPixel);

        const std::string label = "BlockSSIM symmetric minimum-difference-floor tie";
        const adTransformType actual = RunPair(api,
            userRoot / L"symmetric-image-exact-transform-tie", caseRoot,
            AD_COMPARING_BLOCK_SSIM, 1.0, false, label);
        const adTransformType uncertain = AD_TRANSFORM_UNCERTAIN;
        Require(actual == uncertain,
            "Symmetric images whose orientation scores differ only by the minimum-difference floor must report an uncertain direction.");
        std::cout << "PASS symmetric minimum-difference-floor orientation ties are marked uncertain\n";
    }

    void RunSameAspectQuarterTurnGuardTest(Api& api,
        const std::filesystem::path& fixtureRoot,
        const std::filesystem::path& userRoot)
    {
        // Both files have identical portrait dimensions. Their content is
        // deliberately quarter-turned relative to each other after AntiDupl's
        // square normalization, so the transformed candidate is a real,
        // near-exact match while the original rectangles still have the same
        // orientation. The geometry filter must therefore suppress the
        // quarter-turn direction instead of reporting a false rotation.
        constexpr std::uint32_t width = 256u;
        constexpr std::uint32_t squareSide = 256u;
        constexpr std::uint32_t height = squareSide * 2u;

        const std::filesystem::path caseRoot =
            fixtureRoot / L"same-aspect-portrait-quarter-turn-guard";
        const std::filesystem::path firstPath =
            caseRoot / L"folder-a" / L"portrait-original.bmp";
        const std::filesystem::path secondPath =
            caseRoot / L"folder-b" / L"portrait-quarter-turned-content.bmp";

        // AreaResize converts both 256x512 images to the same 256x256 square
        // before the reduced-image pyramid is built. Repeating each source row
        // twice makes this reduction exact and deterministic.
        WriteBitmap(firstPath, width, height,
            [](std::uint32_t x, std::uint32_t y)
            {
                return PatternPixel(x, y / 2u);
            });
        WriteBitmap(secondPath, width, height,
            [squareSide](std::uint32_t x, std::uint32_t y)
            {
                return RotatedPixel(x, y / 2u, squareSide, 90u);
            });

        const std::string label =
            "BlockSSIM same-aspect portrait quarter-turn geometry guard";
        double bestDifference = (std::numeric_limits<double>::max)();
        const adTransformType actual = RunPair(api,
            userRoot / L"same-aspect-portrait-quarter-turn-guard", caseRoot,
            AD_COMPARING_BLOCK_SSIM, 1.0, true, label, &bestDifference);

        Require(bestDifference <= 0.01,
            "The same-aspect portrait fixture did not produce the expected near-exact quarter-turn match; difference=" +
            std::to_string(bestDifference));
        Require(actual == AD_TRANSFORM_UNCERTAIN,
            "BlockSSIM must suppress a quarter-turn candidate when both matched source rectangles are portrait; expected uncertain direction, got " +
            std::to_string(static_cast<int>(actual)));
        std::cout << "PASS same-aspect portrait quarter-turn candidate is retained as a duplicate but its direction is uncertain\n";
    }

}

int wmain(int argc, wchar_t* argv[])
{
    try
    {
        Require(argc >= 4,
            "Usage: AntiDuplTransformOrientation.exe <portable-package-directory> <repository-root> <fixture-root>");

        const std::filesystem::path dllDirectory(argv[1]);
        const std::filesystem::path repositoryRoot(argv[2]);
        const std::filesystem::path fixtureRoot(argv[3]);
        std::error_code error;
        std::filesystem::remove_all(fixtureRoot, error);
        Require(!error, "Could not clear previous transform fixture directory: " + error.message());
        std::filesystem::create_directories(fixtureRoot, error);
        Require(!error, "Could not create transform fixture directory: " + error.message());

        GdiplusSession gdiplus;
        const CLSID pngEncoder = GetPngEncoderClsid();
        Api api(dllDirectory);
        RunSyntheticRotationTests(api, fixtureRoot, fixtureRoot / L"user-data");
        RunSampleOrientationTest(api, repositoryRoot, fixtureRoot,
            fixtureRoot / L"user-data", pngEncoder);
        RunDifferentSampleNegativeTest(api, repositoryRoot, fixtureRoot,
            fixtureRoot / L"user-data");
        RunSymmetricImageMinimumDifferenceFloorTieTest(api, fixtureRoot,
            fixtureRoot / L"user-data");
        RunSameAspectQuarterTurnGuardTest(api, fixtureRoot,
            fixtureRoot / L"user-data");
        std::cout << "ALL TRANSFORM ORIENTATION REGRESSION TESTS PASSED\n";
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "TRANSFORM ORIENTATION REGRESSION TEST FAILED: "
            << exception.what() << '\n';
        return 1;
    }
    catch (...)
    {
        std::cerr << "TRANSFORM ORIENTATION REGRESSION TEST FAILED: unexpected error\n";
        return 1;
    }
}
