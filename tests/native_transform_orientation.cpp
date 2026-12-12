#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <Windows.h>

#include <algorithm>
#include <cstdint>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <memory>
#include <cwchar>
#include <initializer_list>
#include <stdexcept>
#include <string>
#include <vector>

#include "AntiDupl.h"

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
    void WriteBitmap(const std::filesystem::path& path, std::uint32_t side,
        PixelFactory pixelFactory)
    {
        std::error_code error;
        std::filesystem::create_directories(path.parent_path(), error);
        Require(!error, "Could not create bitmap directory: " + error.message());

        const std::uint32_t rowBytes = (side * 3u + 3u) & ~3u;
        const std::size_t pixelBytes = static_cast<std::size_t>(rowBytes) * side;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42u;
        fileHeader.fileSize = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader) + pixelBytes);
        fileHeader.pixelOffset = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader));

        BitmapInfoHeader infoHeader{};
        infoHeader.headerSize = static_cast<std::uint32_t>(sizeof(BitmapInfoHeader));
        infoHeader.width = static_cast<std::int32_t>(side);
        infoHeader.height = static_cast<std::int32_t>(side);
        infoHeader.planes = 1u;
        infoHeader.bitsPerPixel = 24u;
        infoHeader.compression = 0u;
        infoHeader.imageSize = static_cast<std::uint32_t>(pixelBytes);
        infoHeader.horizontalResolution = 2835;
        infoHeader.verticalResolution = 2835;

        std::vector<std::uint8_t> pixels(pixelBytes, 0u);
        for (std::uint32_t fileY = 0; fileY < side; ++fileY)
        {
            const std::uint32_t logicalY = side - 1u - fileY;
            for (std::uint32_t x = 0; x < side; ++x)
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
        const std::string& label)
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
        // Use the documented default thresholds for each algorithm so the
        // orientation tests exercise normal settings rather than a shared,
        // artificially strict or permissive threshold.
        const AlgorithmCase algorithms[] = {
            { AD_COMPARING_SQUARED_SUM, 5.0, "SquaredSum" },
            { AD_COMPARING_SSIM, 20.0, "SSIM" },
            { AD_COMPARING_LOCAL_COLOR, 4.0, "LocalColor" },
            { AD_COMPARING_BLOCK_SSIM, 20.0, "BlockSSIM" },
            { AD_COMPARING_HYBRID, 5.0, "Hybrid" }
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
        const std::filesystem::path& fixtureRoot, const std::filesystem::path& userRoot)
    {
        const std::filesystem::path sampleDirectory = repositoryRoot / L"SAMPLE";
        const std::filesystem::path pngSource = sampleDirectory / L"186_194.png";
        const std::filesystem::path jpegSource = sampleDirectory / L"k568agotp14087_0179.jpg";
        Require(std::filesystem::is_regular_file(pngSource),
            "SAMPLE/186_194.png is missing from the checked-out repository.");
        Require(std::filesystem::is_regular_file(jpegSource),
            "SAMPLE/k568agotp14087_0179.jpg is missing from the checked-out repository.");

        // Run both path orders. The images are the same upright pages, but
        // which file sorts first must not change the reported orientation.
        for (const bool pngIsFirst : { true, false })
        {
            const std::wstring caseName = pngIsFirst ? L"sample-author-pages-png-first" :
                L"sample-author-pages-jpeg-first";
            const std::filesystem::path caseRoot = fixtureRoot / caseName;
            const std::filesystem::path firstSource = pngIsFirst ? pngSource : jpegSource;
            const std::filesystem::path secondSource = pngIsFirst ? jpegSource : pngSource;
            const std::filesystem::path firstTarget = caseRoot / L"folder-a" / firstSource.filename();
            const std::filesystem::path secondTarget = caseRoot / L"folder-b" / secondSource.filename();
            std::error_code error;
            std::filesystem::create_directories(firstTarget.parent_path(), error);
            Require(!error, "Could not create first SAMPLE fixture directory: " + error.message());
            std::filesystem::create_directories(secondTarget.parent_path(), error);
            Require(!error, "Could not create second SAMPLE fixture directory: " + error.message());
            std::filesystem::copy_file(firstSource, firstTarget,
                std::filesystem::copy_options::overwrite_existing, error);
            Require(!error, "Could not copy first SAMPLE image: " + error.message());
            std::filesystem::copy_file(secondSource, secondTarget,
                std::filesystem::copy_options::overwrite_existing, error);
            Require(!error, "Could not copy second SAMPLE image: " + error.message());

            const std::string orderName = pngIsFirst ? "PNG-first" : "JPEG-first";
            const adTransformType actual = RunPair(api,
                userRoot / caseName, caseRoot,
                AD_COMPARING_BLOCK_SSIM, 20.0, true,
                "BlockSSIM uploaded author-page sample remains upright (" + orderName + ")");
            Require(actual == AD_TRANSFORM_TURN_0,
                "The uploaded upright author-page pair was reported with a non-zero rotation (" +
                orderName + "): " + std::to_string(static_cast<int>(actual)));
        }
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

        Api api(dllDirectory);
        RunSyntheticRotationTests(api, fixtureRoot, fixtureRoot / L"user-data");
        RunSampleOrientationTest(api, repositoryRoot, fixtureRoot, fixtureRoot / L"user-data");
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
