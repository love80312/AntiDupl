#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <Windows.h>
#include <Psapi.h>

#include <atomic>
#include <chrono>
#include <cstdint>
#include <cstring>
#include <cwchar>
#include <filesystem>
#include <fstream>
#include <iostream>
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
    using StopFunction = adError(__cdecl*)(adEngineHandle);
    using SearchFunction = adError(__cdecl*)(adEngineHandle);
    using PathSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathPtrW, adSize);
    using OptionsGetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using OptionsSetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using StatisticGetFunction = adError(__cdecl*)(adEngineHandle, adStatisticPtr);
    using StatusGetWFunction = adError(__cdecl*)(adEngineHandle, adThreadType, adSize, adStatusPtrW);
    using ResultApplyToFunction = adError(__cdecl*)(adEngineHandle, adLocalActionType, adTargetType);
    using RenameCurrentWFunction = adError(__cdecl*)(adEngineHandle, adRenameCurrentType, const adCharW*);

    struct Api
    {
        HMODULE module = nullptr;
        CreateWFunction createW = nullptr;
        ReleaseFunction release = nullptr;
        StopFunction stop = nullptr;
        SearchFunction search = nullptr;
        PathSetWFunction pathSetW = nullptr;
        OptionsGetFunction optionsGet = nullptr;
        OptionsSetFunction optionsSet = nullptr;
        StatisticGetFunction statisticGet = nullptr;
        StatusGetWFunction statusGetW = nullptr;
        ResultApplyToFunction resultApplyTo = nullptr;
        RenameCurrentWFunction renameCurrentW = nullptr;

        explicit Api(const std::filesystem::path& dllDirectory)
        {
            const std::filesystem::path dllPath = dllDirectory / L"AntiDupl.dll";
            if (!std::filesystem::is_regular_file(dllPath))
                throw std::runtime_error("AntiDupl.dll was not found in the downloaded build artifact.");

            if (!SetDllDirectoryW(dllDirectory.c_str()))
                throw std::runtime_error("SetDllDirectoryW failed while preparing the native DLL search path.");

            module = LoadLibraryW(dllPath.c_str());
            if (module == nullptr)
                throw std::runtime_error("LoadLibraryW failed for AntiDupl.dll; Win32 error=" + std::to_string(GetLastError()));

            try
            {
                createW = Resolve<CreateWFunction>("adCreateW");
                release = Resolve<ReleaseFunction>("adRelease");
                stop = Resolve<StopFunction>("adStop");
                search = Resolve<SearchFunction>("adSearch");
                pathSetW = Resolve<PathSetWFunction>("adPathSetW");
                optionsGet = Resolve<OptionsGetFunction>("adOptionsGet");
                optionsSet = Resolve<OptionsSetFunction>("adOptionsSet");
                statisticGet = Resolve<StatisticGetFunction>("adStatisticGet");
                statusGetW = Resolve<StatusGetWFunction>("adStatusGetW");
                resultApplyTo = Resolve<ResultApplyToFunction>("adResultApplyTo");
                renameCurrentW = Resolve<RenameCurrentWFunction>("adRenameCurrentW");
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

    struct FixtureSet
    {
        std::filesystem::path cancellationDirectory;
        std::filesystem::path completionDirectory;
        std::filesystem::path invalidDirectory;
        std::size_t cancellationImageCount = 0;
        std::size_t completionImageCount = 0;
        std::size_t invalidImageCount = 0;
    };

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    void RunResultEnumValidationTests(Api& api, adEngineHandle engine)
    {
        // Invalid negative values and the one-past-the-end sentinels must be
        // rejected by the public API before reaching undo/redo operations.
        Require(api.resultApplyTo(engine, static_cast<adLocalActionType>(-1), AD_TARGET_CURRENT) ==
            AD_ERROR_INVALID_LOCAL_ACTION_TYPE,
            "adResultApplyTo accepted a negative local action type.");
        Require(api.resultApplyTo(engine, static_cast<adLocalActionType>(AD_LOCAL_ACTION_SIZE), AD_TARGET_CURRENT) ==
            AD_ERROR_INVALID_LOCAL_ACTION_TYPE,
            "adResultApplyTo accepted AD_LOCAL_ACTION_SIZE.");

        Require(api.resultApplyTo(engine, AD_LOCAL_ACTION_DELETE_FIRST, static_cast<adTargetType>(-1)) ==
            AD_ERROR_INVALID_TARGET_TYPE,
            "adResultApplyTo accepted a negative target type.");
        Require(api.resultApplyTo(engine, AD_LOCAL_ACTION_DELETE_FIRST, static_cast<adTargetType>(AD_TARGET_SIZE)) ==
            AD_ERROR_INVALID_TARGET_TYPE,
            "adResultApplyTo accepted AD_TARGET_SIZE.");

        const adCharW* unusedFileName = L"unused-enum-validation.tmp";
        Require(api.renameCurrentW(engine, static_cast<adRenameCurrentType>(-1), unusedFileName) ==
            AD_ERROR_INVALID_RENAME_CURRENT_TYPE,
            "adRenameCurrentW accepted a negative rename-current type.");
        Require(api.renameCurrentW(engine, static_cast<adRenameCurrentType>(AD_RENAME_CURRENT_SIZE), unusedFileName) ==
            AD_ERROR_INVALID_RENAME_CURRENT_TYPE,
            "adRenameCurrentW accepted AD_RENAME_CURRENT_SIZE.");

        // Valid enum values must continue through normal validation. With a
        // newly created engine and no result rows, both operations return the
        // existing no-target error rather than an enum-validation error.
        Require(api.resultApplyTo(engine, AD_LOCAL_ACTION_DELETE_FIRST, AD_TARGET_CURRENT) ==
            AD_ERROR_ZERO_TARGET,
            "adResultApplyTo changed behavior for valid enum values on an empty result set.");
        Require(api.renameCurrentW(engine, AD_RENAME_CURRENT_FIRST, unusedFileName) ==
            AD_ERROR_ZERO_TARGET,
            "adRenameCurrentW changed behavior for valid enum values on an empty result set.");

        std::cout << "PASS result API enum validation: negative, upper-bound, and valid-control cases\n";
    }

    void WriteBitmap(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, std::uint32_t pattern)
    {
        const std::uint32_t rowBytes = (width * 3u + 3u) & ~3u;
        const std::uint32_t pixelBytes = rowBytes * height;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42;
        fileHeader.fileSize = static_cast<std::uint32_t>(sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader)) + pixelBytes;
        fileHeader.pixelOffset = static_cast<std::uint32_t>(sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader));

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
        Require(output.is_open(), "Could not create bitmap fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader), static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(&infoHeader), static_cast<std::streamsize>(sizeof(infoHeader)));

        std::vector<unsigned char> pixels(pixelBytes, 0);
        for (std::uint32_t y = 0; y < height; ++y)
        {
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const std::size_t offset = static_cast<std::size_t>(y) * rowBytes +
                    static_cast<std::size_t>(x) * 3u;
                const unsigned char red = static_cast<unsigned char>((x * 3u + y * 7u + pattern * 29u) & 0xFFu);
                const unsigned char green = static_cast<unsigned char>((x * 11u + y * 5u + pattern * 47u) & 0xFFu);
                const unsigned char blue = static_cast<unsigned char>((x * 13u + y * 17u + pattern * 61u) & 0xFFu);
                pixels[offset] = blue;
                pixels[offset + 1u] = green;
                pixels[offset + 2u] = red;
            }
        }
        output.write(reinterpret_cast<const char*>(pixels.data()),
            static_cast<std::streamsize>(pixels.size()));

        Require(output.good(), "Could not finish writing bitmap fixture: " + path.string());
    }

    FixtureSet CreateFixtures(const std::filesystem::path& root)
    {
        std::error_code error;
        std::filesystem::remove_all(root, error);
        error.clear();
        std::filesystem::create_directories(root, error);
        Require(!error, "Could not create runtime fixture root.");

        FixtureSet fixtures;
        fixtures.cancellationDirectory = root / L"cancel-large";
        fixtures.completionDirectory = root / L"complete-small";
        fixtures.invalidDirectory = root / L"invalid-images";
        std::filesystem::create_directories(fixtures.cancellationDirectory);
        std::filesystem::create_directories(fixtures.completionDirectory);
        std::filesystem::create_directories(fixtures.invalidDirectory);

        // Repeated patterns also exercise comparison. The collector queue is
        // bounded at 16 pending entries; 15 outstanding assignments leave at
        // least 14 full-size HGLOBAL buffers queued (>192 MiB in total).
        fixtures.cancellationImageCount = 32;
        for (std::size_t i = 0; i < fixtures.cancellationImageCount; ++i)
        {
            const std::filesystem::path file = fixtures.cancellationDirectory /
                (L"cancel_" + std::to_wstring(i) + L".bmp");
            WriteBitmap(file, 2304, 2304, static_cast<std::uint32_t>(i % 24u));
        }

        // Small identical-pattern images must complete and produce duplicate pairs.
        fixtures.completionImageCount = 24;
        for (std::size_t i = 0; i < fixtures.completionImageCount; ++i)
        {
            const std::filesystem::path file = fixtures.completionDirectory /
                (L"complete_" + std::to_wstring(i) + L".bmp");
            WriteBitmap(file, 128, 128, static_cast<std::uint32_t>(i % 6u));
        }

        // Invalid BMP payloads exercise image decode failure and cleanup paths.
        fixtures.invalidImageCount = 12;
        const char invalidPayload[] = "NOT_A_VALID_BITMAP_FILE";
        for (std::size_t i = 0; i < fixtures.invalidImageCount; ++i)
        {
            const std::filesystem::path file = fixtures.invalidDirectory /
                (L"invalid_" + std::to_wstring(i) + L".bmp");
            std::ofstream output(file, std::ios::binary | std::ios::trunc);
            Require(output.is_open(), "Could not create invalid bitmap fixture.");
            output.write(invalidPayload, static_cast<std::streamsize>(sizeof(invalidPayload) - 1u));
            Require(output.good(), "Could not write invalid bitmap fixture.");
        }

        return fixtures;
    }

    void ConfigureEngine(Api& api, adEngineHandle engine, const std::filesystem::path& userDirectory,
        const std::filesystem::path& searchDirectory)
    {
        std::error_code error;
        std::filesystem::create_directories(userDirectory, error);
        Require(!error, "Could not create per-engine user directory.");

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
        Require(api.optionsSet(engine, AD_OPTIONS_COMPARE, &compareOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_COMPARE) failed.");

        adDefectOptions defectOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_DEFECT, &defectOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_DEFECT) failed.");
        defectOptions.checkOnDefect = TRUE;
        defectOptions.checkOnBlockiness = FALSE;
        defectOptions.checkOnBlurring = FALSE;
        Require(api.optionsSet(engine, AD_OPTIONS_DEFECT, &defectOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_DEFECT) failed.");

        adAdvancedOptions advancedOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_ADVANCED, &advancedOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_ADVANCED) failed.");
        // Keep one collect queue so its bounded pending count is directly
        // measurable; two compare workers exercise multi-queue synchronization.
        advancedOptions.collectThreadCount = 1;
        advancedOptions.compareThreadCount = 2;
        Require(api.optionsSet(engine, AD_OPTIONS_ADVANCED, &advancedOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_ADVANCED) failed.");

        Require(api.pathSetW(engine, AD_PATH_IGNORE, nullptr, 0) == AD_OK,
            "adPathSetW(AD_PATH_IGNORE) failed while clearing default ignored paths.");

        const std::wstring searchPath = searchDirectory.wstring();
        Require(!searchPath.empty() && searchPath.size() < MAX_PATH_EX,
            "Runtime fixture path is empty or exceeds MAX_PATH_EX.");
        adPathW searchPaths[1]{};
        std::wmemcpy(searchPaths[0], searchPath.c_str(), searchPath.size() + 1u);
        Require(api.pathSetW(engine, AD_PATH_SEARCH, searchPaths, 1) == AD_OK,
            "adPathSetW(AD_PATH_SEARCH) failed.");
    }

    SIZE_T GetPrivateBytes()
    {
        PROCESS_MEMORY_COUNTERS_EX counters{};
        counters.cb = static_cast<DWORD>(sizeof(counters));
        Require(GetProcessMemoryInfo(GetCurrentProcess(),
            reinterpret_cast<PROCESS_MEMORY_COUNTERS*>(&counters), static_cast<DWORD>(sizeof(counters))) != FALSE,
            "GetProcessMemoryInfo failed.");
        return counters.PrivateUsage;
    }

    // The first remove_all attempt can race with Windows image/file handles
    // being released by worker teardown. Retry after the engine and DLL have
    // already been destroyed; never report a successful test with leftovers.
    void RemoveTreeWithRetry(const std::filesystem::path& root)
    {
        std::error_code error;
        for (int attempt = 0; attempt < 12; ++attempt)
        {
            error.clear();
            std::filesystem::remove_all(root, error);
            if (!error)
            {
                const bool remains = std::filesystem::exists(root, error);
                if (!error && !remains)
                    return;
            }
            Sleep(250);
        }
        throw std::runtime_error("Could not remove runtime fixture directory after 12 retries: " +
            root.string() + (error ? " (" + error.message() + ")" : " (directory still exists)"));
    }

    bool WaitForCollection(Api& api, adEngineHandle engine, std::size_t expectedImages,
        std::size_t minimumAssigned, std::size_t minimumOutstanding,
        std::size_t targetCollected, std::atomic<bool>& searchDone,
        adStatistic& latest, adStatusW& collectStatus)
    {
        const auto deadline = std::chrono::steady_clock::now() + std::chrono::seconds(60);
        while (std::chrono::steady_clock::now() < deadline)
        {
            if (searchDone.load(std::memory_order_acquire))
                return false;

            Require(api.statisticGet(engine, &latest) == AD_OK,
                "adStatisticGet failed while waiting for worker progress.");
            if (latest.searchedImageNumber >= expectedImages)
            {
                const adError statusResult = api.statusGetW(
                    engine, AD_THREAD_TYPE_COLLECT, 0, &collectStatus);
                const std::size_t outstanding = collectStatus.total >= collectStatus.current
                    ? collectStatus.total - collectStatus.current : 0;
                if (statusResult == AD_OK &&
                    collectStatus.total >= minimumAssigned &&
                    outstanding >= minimumOutstanding &&
                    latest.collectedImageNumber >= targetCollected)
                    return true;
                if (statusResult != AD_OK && statusResult != AD_ERROR_INVALID_THREAD_ID)
                    Require(false, "adStatusGetW failed while waiting for queued collection work.");
            }

            std::this_thread::sleep_for(std::chrono::milliseconds(2));
        }
        return false;
    }

    void RunCancellationCycle(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory, const FixtureSet& fixtures,
        std::size_t iteration)
    {
        ConfigureEngine(api, engine, userDirectory, fixtures.cancellationDirectory);

        std::thread searchThread;
        std::atomic<bool> searchDone(false);
        std::atomic<adError> searchResult(AD_ERROR_UNKNOWN);
        searchThread = std::thread([&]()
        {
            searchResult.store(api.search(engine), std::memory_order_release);
            searchDone.store(true, std::memory_order_release);
        });

        try
        {
            adStatistic progress{};
            adStatusW collectStatus{};
            // Require 15 outstanding collection assignments and one completed
            // item before cancellation. The active worker releases its own
            // HGLOBAL before advancing the completed count, leaving at least
            // 14 full-size HGLOBAL buffers in the bounded queue (>192 MiB).
            constexpr std::size_t kMinimumAssigned = 16;
            constexpr std::size_t kMinimumOutstanding = 15;
            constexpr std::size_t kCancelAfterCollectedImages = 1;
            const bool reachedTarget = WaitForCollection(api, engine,
                fixtures.cancellationImageCount, kMinimumAssigned,
                kMinimumOutstanding, kCancelAfterCollectedImages,
                searchDone, progress, collectStatus);

            if (!reachedTarget)
            {
                (void)api.stop(engine);
                if (searchThread.joinable())
                    searchThread.join();
                throw std::runtime_error("Search did not reach the cancellation checkpoint; searched=" +
                    std::to_string(progress.searchedImageNumber) + ", collected=" +
                    std::to_string(progress.collectedImageNumber));
            }

            std::cout << "  cancellation checkpoint: assigned=" << collectStatus.total
                << ", completed=" << collectStatus.current
                << ", outstanding=" << (collectStatus.total - collectStatus.current) << '\n';
            std::this_thread::sleep_for(std::chrono::milliseconds(8));
            Require(!searchDone.load(std::memory_order_acquire),
                "The large fixture search completed before cancellation could be exercised.");

            const adError stopResult = api.stop(engine);
            if (searchThread.joinable())
                searchThread.join();

            Require(stopResult == AD_OK, "adStop failed during cancellation cycle.");
            Require(searchResult.load(std::memory_order_acquire) == AD_OK,
                "adSearch did not return AD_OK after cancellation.");

            adStatistic finalStatistics{};
            Require(api.statisticGet(engine, &finalStatistics) == AD_OK,
                "adStatisticGet failed after cancellation.");
            Require(finalStatistics.collectedImageNumber < fixtures.cancellationImageCount,
                "Cancellation did not interrupt collection before all images were processed.");

            std::cout << "PASS cancellation cycle " << (iteration + 1u)
                << ": searched=" << finalStatistics.searchedImageNumber
                << ", collected=" << finalStatistics.collectedImageNumber
                << ", compared=" << finalStatistics.comparedImageNumber << '\n';
        }
        catch (...)
        {
            if (searchThread.joinable())
            {
                (void)api.stop(engine);
                searchThread.join();
            }
            throw;
        }
    }

    void RunCompletedAndInvalidSearches(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory, const FixtureSet& fixtures)
    {
        ConfigureEngine(api, engine, userDirectory, fixtures.completionDirectory);
        Require(api.search(engine) == AD_OK, "adSearch failed for the valid-image completion test.");

        adStatistic validStatistics{};
        Require(api.statisticGet(engine, &validStatistics) == AD_OK,
            "adStatisticGet failed after valid-image completion.");
        Require(validStatistics.searchedImageNumber == fixtures.completionImageCount,
            "Valid-image completion test searched an unexpected number of files.");
        Require(validStatistics.collectedImageNumber == fixtures.completionImageCount,
            "Valid-image completion test did not collect every image.");
        Require(validStatistics.comparedImageNumber > 0,
            "Valid-image completion test did not exercise the comparison worker.");
        Require(validStatistics.duplImagePairNumber > 0,
            "Identical bitmap fixtures did not produce any duplicate pairs.");

        std::cout << "PASS completed search: searched=" << validStatistics.searchedImageNumber
            << ", collected=" << validStatistics.collectedImageNumber
            << ", compared=" << validStatistics.comparedImageNumber
            << ", duplicatePairs=" << validStatistics.duplImagePairNumber << '\n';

        ConfigureEngine(api, engine, userDirectory, fixtures.invalidDirectory);
        Require(api.search(engine) == AD_OK, "adSearch failed while processing invalid bitmap files.");

        adStatistic invalidStatistics{};
        Require(api.statisticGet(engine, &invalidStatistics) == AD_OK,
            "adStatisticGet failed after invalid-image search.");
        Require(invalidStatistics.searchedImageNumber == fixtures.invalidImageCount,
            "Invalid-image test searched an unexpected number of files.");
        Require(invalidStatistics.collectedImageNumber == fixtures.invalidImageCount,
            "Invalid-image test did not finish processing every invalid file.");
        Require(invalidStatistics.defectImageNumber > 0,
            "Invalid bitmap files were not reported through the defect pipeline.");

        std::cout << "PASS invalid-image handling: searched=" << invalidStatistics.searchedImageNumber
            << ", collected=" << invalidStatistics.collectedImageNumber
            << ", defects=" << invalidStatistics.defectImageNumber << '\n';
    }
}

int wmain(int argc, wchar_t* argv[])
{
    try
    {
        Require(argc >= 3, "Usage: AntiDuplRuntimeSafety.exe <portable-package-directory> <fixture-root>");
        const std::filesystem::path dllDirectory(argv[1]);
        const std::filesystem::path fixtureRoot(argv[2]);

        std::cout << "AntiDupl native runtime safety test" << '\n';
        std::cout << "DLL directory: " << dllDirectory.string() << '\n';
        std::cout << "Fixture root: " << fixtureRoot.string() << '\n';

        const FixtureSet fixtures = CreateFixtures(fixtureRoot);
        std::cout << "Fixtures created: cancellation=" << fixtures.cancellationImageCount
            << ", completion=" << fixtures.completionImageCount
            << ", invalid=" << fixtures.invalidImageCount << '\n';

        {
            Api api(dllDirectory);
            // Keep one engine alive for every cancellation cycle. This mirrors
            // repeated user stop/restart operations and prevents engine teardown
            // from hiding buffers that should have been released by Finish().
            const std::filesystem::path userDirectory = fixtureRoot / L"shared-engine-user";
            std::error_code directoryError;
            std::filesystem::create_directories(userDirectory, directoryError);
            Require(!directoryError, "Could not create shared engine user directory.");

            adEngineHandle engine = api.createW(userDirectory.c_str());
            Require(engine != nullptr, "adCreateW failed for shared runtime test engine.");

            try
            {
                RunResultEnumValidationTests(api, engine);

                // Take the baseline after loading the production DLL and
                // creating the persistent engine, but before scanning fixtures.
                const SIZE_T memoryBaseline = GetPrivateBytes();
                constexpr std::size_t kCancellationCycles = 6;
                constexpr SIZE_T kMaximumPrivateBytesGrowth = 192u * 1024u * 1024u;
                std::cout << "Private Bytes baseline: "
                    << (memoryBaseline / (1024u * 1024u)) << " MiB\n";

                for (std::size_t i = 0; i < kCancellationCycles; ++i)
                {
                    RunCancellationCycle(api, engine, userDirectory, fixtures, i);
                    const SIZE_T memoryAfterCycle = GetPrivateBytes();
                    const SIZE_T growth = memoryAfterCycle > memoryBaseline
                        ? memoryAfterCycle - memoryBaseline : 0;
                    std::cout << "  Private Bytes after cycle " << (i + 1u) << ": "
                        << (memoryAfterCycle / (1024u * 1024u)) << " MiB (growth "
                        << (growth / (1024u * 1024u)) << " MiB)\n";
                    Require(growth <= kMaximumPrivateBytesGrowth,
                        "Private Bytes grew by more than 192 MiB after cancellation cycle " +
                        std::to_string(i + 1u) + ".");
                }

                RunCompletedAndInvalidSearches(api, engine, userDirectory, fixtures);
            }
            catch (...)
            {
                (void)api.stop(engine);
                (void)api.release(engine);
                throw;
            }

            Require(api.release(engine) == AD_OK,
                "adRelease failed after the shared-engine runtime tests.");
        }

        SetDllDirectoryW(nullptr);
        RemoveTreeWithRetry(fixtureRoot);

        std::cout << "PASS runtime fixture cleanup: removed after engine and DLL shutdown\n";
        std::cout << "ALL RUNTIME SAFETY TESTS PASSED" << '\n';
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "RUNTIME SAFETY TEST FAILED: " << exception.what() << '\n';
        return 1;
    }
    catch (...)
    {
        std::cerr << "RUNTIME SAFETY TEST FAILED: unexpected non-standard exception.\n";
        return 2;
    }
}
