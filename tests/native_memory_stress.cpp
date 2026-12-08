#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <Windows.h>
#include <Psapi.h>

#include <algorithm>
#include <atomic>
#include <chrono>
#include <cstdint>
#include <cstring>
#include <cwchar>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <limits>
#include <stdexcept>
#include <string>
#include <thread>
#include <vector>

#include "AntiDupl.h"

#pragma comment(lib, "Psapi.lib")

namespace
{
    using CreateWFunction = adEngineHandle(__cdecl*)(const adCharW*);
    using ReleaseFunction = adError(__cdecl*)(adEngineHandle);
    using SearchFunction = adError(__cdecl*)(adEngineHandle);
    using PathWithSubFolderSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathWSFPtr, adSize);
    using OptionsGetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using OptionsSetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using StatisticGetFunction = adError(__cdecl*)(adEngineHandle, adStatisticPtr);

    struct Api
    {
        HMODULE module = nullptr;
        CreateWFunction createW = nullptr;
        ReleaseFunction release = nullptr;
        SearchFunction search = nullptr;
        PathWithSubFolderSetWFunction pathWithSubFolderSetW = nullptr;
        OptionsGetFunction optionsGet = nullptr;
        OptionsSetFunction optionsSet = nullptr;
        StatisticGetFunction statisticGet = nullptr;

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
                pathWithSubFolderSetW = Resolve<PathWithSubFolderSetWFunction>("adPathWithSubFolderSetW");
                optionsGet = Resolve<OptionsGetFunction>("adOptionsGet");
                optionsSet = Resolve<OptionsSetFunction>("adOptionsSet");
                statisticGet = Resolve<StatisticGetFunction>("adStatisticGet");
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

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    void WriteLargeBitmap(const std::filesystem::path& path,
        std::uint32_t width, std::uint32_t height)
    {
        const std::uint32_t rowBytes = (width * 3u + 3u) & ~3u;
        const std::uint64_t pixelBytes64 = static_cast<std::uint64_t>(rowBytes) * height;
        const std::uint64_t maxFileSize = (std::numeric_limits<std::uint32_t>::max)();
        Require(pixelBytes64 <= maxFileSize - sizeof(BitmapFileHeader) - sizeof(BitmapInfoHeader),
            "Large bitmap fixture exceeds the supported BMP file-size field.");
        const std::uint32_t pixelBytes = static_cast<std::uint32_t>(pixelBytes64);

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42;
        fileHeader.fileSize = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader)) + pixelBytes;
        fileHeader.pixelOffset = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader));

        BitmapInfoHeader infoHeader{};
        infoHeader.headerSize = static_cast<std::uint32_t>(sizeof(BitmapInfoHeader));
        infoHeader.width = static_cast<std::int32_t>(width);
        infoHeader.height = static_cast<std::int32_t>(height);
        infoHeader.planes = 1;
        infoHeader.bitsPerPixel = 24;
        infoHeader.compression = 0;
        infoHeader.imageSize = pixelBytes;
        infoHeader.horizontalResolution = 2835;
        infoHeader.verticalResolution = 2835;

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create large bitmap fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader),
            static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(&infoHeader),
            static_cast<std::streamsize>(sizeof(infoHeader)));

        std::vector<std::uint8_t> row(rowBytes, 0);
        for (std::uint32_t y = 0; y < height; ++y)
        {
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const std::size_t offset = static_cast<std::size_t>(x) * 3u;
                // Non-uniform deterministic texture exercises the normal decode
                // and thumbnail path without holding a full source image in RAM.
                row[offset] = static_cast<std::uint8_t>((x * 23u + y * 7u + (x >> 4)) & 0xFFu);
                row[offset + 1u] = static_cast<std::uint8_t>((x * 3u + y * 19u + (y >> 3)) & 0xFFu);
                row[offset + 2u] = static_cast<std::uint8_t>((x * 13u + y * 11u + (x >> 2)) & 0xFFu);
            }
            output.write(reinterpret_cast<const char*>(row.data()),
                static_cast<std::streamsize>(row.size()));
            Require(output.good(), "Could not finish writing large bitmap fixture: " + path.string());
        }
        output.close();
        Require(!output.fail(), "Could not close large bitmap fixture: " + path.string());
    }

    SIZE_T GetPrivateBytes()
    {
        PROCESS_MEMORY_COUNTERS_EX counters{};
        counters.cb = sizeof(counters);
        if (!GetProcessMemoryInfo(GetCurrentProcess(),
            reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&counters), sizeof(counters)))
            throw std::runtime_error("GetProcessMemoryInfo failed; Win32 error=" + std::to_string(GetLastError()));
        return counters.PrivateUsage;
    }

    void ConfigureEngine(Api& api, adEngineHandle engine,
        const std::filesystem::path& searchDirectory)
    {
        adSearchOptions searchOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_SEARCH, &searchOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_SEARCH) failed.");
        searchOptions.system = FALSE;
        searchOptions.hidden = FALSE;
        searchOptions.JPEG = FALSE;
        searchOptions.BMP = TRUE;
        searchOptions.GIF = FALSE;
        searchOptions.PNG = FALSE;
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
        compareOptions.transformedImage = FALSE;
        compareOptions.shiftedImage = FALSE;
        compareOptions.sizeControl = TRUE;
        compareOptions.typeControl = FALSE;
        compareOptions.ratioControl = FALSE;
        compareOptions.thresholdDifference = 1.0;
        compareOptions.compareInsideOneFolder = TRUE;
        compareOptions.compareInsideOneSearchPath = TRUE;
        compareOptions.algorithmComparing = AD_COMPARING_SSIM;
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
        advancedOptions.collectThreadCount = 2;
        advancedOptions.compareThreadCount = 1;
        advancedOptions.reducedImageSize = 32;
        advancedOptions.ignoreFrameWidth = 0;
        advancedOptions.resultCountMax = 1000;
        Require(api.optionsSet(engine, AD_OPTIONS_ADVANCED, &advancedOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_ADVANCED) failed.");

        const std::wstring searchPath = searchDirectory.wstring();
        Require(!searchPath.empty() && searchPath.size() + 1u <= MAX_PATH_EX,
            "Memory fixture path is empty or exceeds MAX_PATH_EX.");
        adPathWSF searchPaths[1]{};
        std::wmemcpy(searchPaths[0], searchPath.c_str(), searchPath.size() + 1u);
        searchPaths[0][MAX_PATH_EX] = TRUE;
        Require(api.pathWithSubFolderSetW(engine, AD_PATH_SEARCH, searchPaths, 1) == AD_OK,
            "Could not set the large-image search directory.");
    }

    void RemoveTreeWithRetry(const std::filesystem::path& path)
    {
        std::error_code error;
        for (int attempt = 0; attempt < 12; ++attempt)
        {
            error.clear();
            std::filesystem::remove_all(path, error);
            if (!error && !std::filesystem::exists(path))
                return;
            Sleep(250);
        }
        throw std::runtime_error("Could not clean the memory stress fixture directory: " +
            path.string() + (error ? " (" + error.message() + ")" : " (directory remains)"));
    }
}

int wmain(int argc, wchar_t* argv[])
{
    try
    {
        Require(argc >= 3,
            "Usage: AntiDuplMemoryStress.exe <portable-package-directory> <fixture-root>");
        const std::filesystem::path dllDirectory(argv[1]);
        const std::filesystem::path fixtureRoot(argv[2]);
        std::error_code error;
        std::filesystem::remove_all(fixtureRoot, error);
        Require(!error, "Could not clear the previous memory fixture directory: " + error.message());
        std::filesystem::create_directories(fixtureRoot / L"search", error);
        Require(!error, "Could not create the memory fixture directory: " + error.message());
        std::filesystem::create_directories(fixtureRoot / L"user", error);
        Require(!error, "Could not create the engine user directory: " + error.message());

        constexpr std::uint32_t imageSide = 3072;
        WriteLargeBitmap(fixtureRoot / L"search" / L"large_a.bmp", imageSide, imageSide);
        WriteLargeBitmap(fixtureRoot / L"search" / L"large_b.bmp", imageSide, imageSide);

        {
            Api api(dllDirectory);
            adEngineHandle engine = api.createW((fixtureRoot / L"user").c_str());
            Require(engine != nullptr, "adCreateW failed for memory stress engine.");
            try
            {
                ConfigureEngine(api, engine, fixtureRoot / L"search");
                const SIZE_T baseline = GetPrivateBytes();
                std::atomic<bool> finished(false);
                std::atomic<SIZE_T> peak(baseline);
                std::thread sampler([&]()
                {
                    while (!finished.load(std::memory_order_relaxed))
                    {
                        PROCESS_MEMORY_COUNTERS_EX counters{};
                        counters.cb = sizeof(counters);
                        if (GetProcessMemoryInfo(GetCurrentProcess(),
                            reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&counters), sizeof(counters)))
                        {
                            SIZE_T observed = peak.load(std::memory_order_relaxed);
                            while (observed < counters.PrivateUsage &&
                                !peak.compare_exchange_weak(observed, counters.PrivateUsage,
                                    std::memory_order_relaxed, std::memory_order_relaxed))
                            {
                            }
                        }
                        Sleep(10);
                    }
                });

                const adError searchResult = api.search(engine);
                finished.store(true, std::memory_order_relaxed);
                sampler.join();
                Require(searchResult == AD_OK, "Large-image adSearch failed.");

                adStatistic statistics{};
                Require(api.statisticGet(engine, &statistics) == AD_OK,
                    "adStatisticGet failed after large-image search.");
                Require(statistics.searchedImageNumber == 2 &&
                    statistics.collectedImageNumber == 2 && statistics.duplImagePairNumber == 1,
                    "Large-image search did not collect both fixtures and identify their duplicate pair.");

                const SIZE_T sampledPeak = peak.load(std::memory_order_relaxed);
                const SIZE_T afterSearch = GetPrivateBytes();
                const SIZE_T peakBytes = (std::max)(sampledPeak, afterSearch);
                const SIZE_T growthBytes = peakBytes > baseline ? peakBytes - baseline : 0;
                constexpr SIZE_T maxGrowth = 512u * 1024u * 1024u;
                std::cout << "PASS large-image search: " << imageSide << "x" << imageSide
                    << " x2, collected=" << statistics.collectedImageNumber
                    << ", duplicatePairs=" << statistics.duplImagePairNumber << '\n';
                std::cout << "Private Bytes baseline=" << (baseline / (1024u * 1024u))
                    << " MiB, peak=" << (peakBytes / (1024u * 1024u))
                    << " MiB, growth=" << (growthBytes / (1024u * 1024u)) << " MiB\n";
                Require(growthBytes <= maxGrowth,
                    "Large-image search exceeded the 512 MiB private-bytes growth budget.");
            }
            catch (...)
            {
                (void)api.release(engine);
                throw;
            }
            Require(api.release(engine) == AD_OK,
                "adRelease failed after large-image memory stress test.");
        }

        SetDllDirectoryW(nullptr);
        RemoveTreeWithRetry(fixtureRoot);
        std::cout << "ALL LARGE-IMAGE MEMORY STRESS TESTS PASSED\n";
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "LARGE-IMAGE MEMORY STRESS TEST FAILED: " << exception.what() << '\n';
        return 1;
    }
    catch (...)
    {
        std::cerr << "LARGE-IMAGE MEMORY STRESS TEST FAILED: unexpected non-standard exception.\n";
        return 2;
    }
}
