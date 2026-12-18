#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <Windows.h>

#include <algorithm>
#include <cstdint>
#include <cstring>
#include <cwchar>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <iterator>
#include <memory>
#include <stdexcept>
#include <string>
#include <vector>

#include "AntiDupl.h"

namespace
{
    using CreateWFunction = adEngineHandle(__cdecl*)(const adCharW*);
    using ReleaseFunction = adError(__cdecl*)(adEngineHandle);
    using SearchFunction = adError(__cdecl*)(adEngineHandle);
    using LoadWFunction = adError(__cdecl*)(adEngineHandle, adFileType, const adCharW*, adBool);
    using SaveWFunction = adError(__cdecl*)(adEngineHandle, adFileType, const adCharW*);
    using ClearFunction = adError(__cdecl*)(adEngineHandle, adFileType);
    using PathSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathPtrW, adSize);
    using PathWithSubFolderSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathWSFPtr, adSize);
    using OptionsGetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using OptionsSetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using StatisticGetFunction = adError(__cdecl*)(adEngineHandle, adStatisticPtr);

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    struct Api
    {
        HMODULE module = nullptr;
        CreateWFunction createW = nullptr;
        ReleaseFunction release = nullptr;
        SearchFunction search = nullptr;
        LoadWFunction loadW = nullptr;
        SaveWFunction saveW = nullptr;
        ClearFunction clear = nullptr;
        PathSetWFunction pathSetW = nullptr;
        PathWithSubFolderSetWFunction pathWithSubFolderSetW = nullptr;
        OptionsGetFunction optionsGet = nullptr;
        OptionsSetFunction optionsSet = nullptr;
        StatisticGetFunction statisticGet = nullptr;

        explicit Api(const std::filesystem::path& dllDirectory)
        {
            const std::filesystem::path dllPath = dllDirectory / L"AntiDupl.dll";
            Require(std::filesystem::is_regular_file(dllPath),
                "AntiDupl.dll was not found in the portable package.");
            Require(SetDllDirectoryW(dllDirectory.c_str()) != FALSE,
                "SetDllDirectoryW failed; Win32 error=" + std::to_string(GetLastError()));

            module = LoadLibraryW(dllPath.c_str());
            Require(module != nullptr,
                "LoadLibraryW failed; Win32 error=" + std::to_string(GetLastError()));

            try
            {
                createW = Resolve<CreateWFunction>("adCreateW");
                release = Resolve<ReleaseFunction>("adRelease");
                search = Resolve<SearchFunction>("adSearch");
                loadW = Resolve<LoadWFunction>("adLoadW");
                saveW = Resolve<SaveWFunction>("adSaveW");
                clear = Resolve<ClearFunction>("adClear");
                pathSetW = Resolve<PathSetWFunction>("adPathSetW");
                pathWithSubFolderSetW = Resolve<PathWithSubFolderSetWFunction>("adPathWithSubFolderSetW");
                optionsGet = Resolve<OptionsGetFunction>("adOptionsGet");
                optionsSet = Resolve<OptionsSetFunction>("adOptionsSet");
                statisticGet = Resolve<StatisticGetFunction>("adStatisticGet");
            }
            catch (...)
            {
                FreeLibrary(module);
                module = nullptr;
                SetDllDirectoryW(nullptr);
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

            static_assert(sizeof(Function) == sizeof(FARPROC),
                "Unexpected Windows function-pointer size.");
            Function function = nullptr;
            std::memcpy(&function, &address, sizeof(function));
            return function;
        }
    };

    class Engine
    {
    public:
        Engine(Api& api, const std::filesystem::path& userDirectory)
            : m_api(api), m_handle(api.createW(userDirectory.c_str()))
        {
            Require(m_handle != nullptr, "adCreateW failed for the cache regression test.");
        }

        Engine(const Engine&) = delete;
        Engine& operator=(const Engine&) = delete;

        ~Engine()
        {
            if (m_handle != nullptr)
                (void)m_api.release(m_handle);
        }

        adEngineHandle Get() const { return m_handle; }

    private:
        Api& m_api;
        adEngineHandle m_handle;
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

    void CreateDirectory(const std::filesystem::path& path)
    {
        std::error_code error;
        std::filesystem::create_directories(path, error);
        Require(!error, "Could not create directory: " + path.string() +
            " (" + error.message() + ")");
    }

    void WriteBitmap(const std::filesystem::path& path, std::uint32_t pattern)
    {
        constexpr std::uint32_t width = 128u;
        constexpr std::uint32_t height = 128u;
        const std::uint32_t rowBytes = (width * 3u + 3u) & ~3u;
        const std::uint32_t pixelBytes = rowBytes * height;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42u;
        fileHeader.fileSize = static_cast<std::uint32_t>(sizeof(BitmapFileHeader) +
            sizeof(BitmapInfoHeader)) + pixelBytes;
        fileHeader.pixelOffset = static_cast<std::uint32_t>(sizeof(BitmapFileHeader) +
            sizeof(BitmapInfoHeader));

        BitmapInfoHeader infoHeader{};
        infoHeader.headerSize = static_cast<std::uint32_t>(sizeof(BitmapInfoHeader));
        infoHeader.width = static_cast<std::int32_t>(width);
        infoHeader.height = static_cast<std::int32_t>(height);
        infoHeader.planes = 1u;
        infoHeader.bitsPerPixel = 24u;
        infoHeader.compression = 0u;
        infoHeader.imageSize = pixelBytes;
        infoHeader.horizontalResolution = 2835;
        infoHeader.verticalResolution = 2835;

        std::vector<unsigned char> pixels(pixelBytes, 0u);
        for (std::uint32_t y = 0; y < height; ++y)
        {
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const std::size_t offset = static_cast<std::size_t>(y) * rowBytes +
                    static_cast<std::size_t>(x) * 3u;
                pixels[offset] = static_cast<unsigned char>((x * 13u + y * 17u + pattern * 19u) & 0xFFu);
                pixels[offset + 1u] = static_cast<unsigned char>((x * 7u + y * 11u + pattern * 31u) & 0xFFu);
                pixels[offset + 2u] = static_cast<unsigned char>((x * 3u + y * 5u + pattern * 47u) & 0xFFu);
            }
        }

        CreateDirectory(path.parent_path());
        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create BMP fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader),
            static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(&infoHeader),
            static_cast<std::streamsize>(sizeof(infoHeader)));
        output.write(reinterpret_cast<const char*>(pixels.data()),
            static_cast<std::streamsize>(pixels.size()));
        Require(output.good(), "Could not finish BMP fixture: " + path.string());
    }

    void ConfigureEngine(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& searchDirectory)
    {
        CreateDirectory(userDirectory);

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
        compareOptions.sizeControl = FALSE;
        compareOptions.typeControl = FALSE;
        compareOptions.ratioControl = FALSE;
        compareOptions.compareInsideOneFolder = TRUE;
        compareOptions.compareInsideOneSearchPath = TRUE;
        compareOptions.algorithmComparing = AD_COMPARING_SSIM;
        compareOptions.thresholdDifference = 1.0;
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
        advancedOptions.compareThreadCount = 2;
        advancedOptions.reducedImageSize = 32;
        Require(api.optionsSet(engine, AD_OPTIONS_ADVANCED, &advancedOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_ADVANCED) failed.");

        Require(api.pathSetW(engine, AD_PATH_IGNORE, nullptr, 0) == AD_OK,
            "Could not clear the ignored paths.");

        const std::wstring searchPath = searchDirectory.wstring();
        Require(!searchPath.empty() && searchPath.size() + 1u <= MAX_PATH_EX,
            "Search path is empty or too long.");
        // The cache loader filters records using the path's subfolder setting.
        // Supply that setting explicitly instead of relying on the legacy
        // adPathSetW interface, which carries no subfolder flag.
        adPathWSF searchPaths[1]{};
        std::wmemcpy(searchPaths[0], searchPath.c_str(), searchPath.size() + 1u);
        searchPaths[0][MAX_PATH_EX] = TRUE;
        Require(api.pathWithSubFolderSetW(engine, AD_PATH_SEARCH, searchPaths, 1) == AD_OK,
            "Could not set the cache-test search path and subfolder setting.");
    }

    // searchedImageNumber counts every accepted file. collectedImageNumber only
    // counts files that actually enter TCollectManager; valid cache hits bypass
    // collection and must not be mistaken for missing scan results.
    void RunSearch(Api& api, adEngineHandle engine,
        adSize expectedScannedImages, adSize expectedCollectedImages)
    {
        Require(api.clear(engine, AD_FILE_RESULT) == AD_OK,
            "Could not clear results before the cache-test search.");
        Require(api.clear(engine, AD_FILE_TEMPORARY) == AD_OK,
            "Could not clear temporary data before the cache-test search.");
        Require(api.search(engine) == AD_OK, "adSearch failed in the cache regression test.");

        adStatistic statistics{};
        Require(api.statisticGet(engine, &statistics) == AD_OK,
            "adStatisticGet failed after the cache-test search.");
        Require(statistics.searchedImageNumber == expectedScannedImages,
            "Unexpected number of images scanned: " +
            std::to_string(statistics.searchedImageNumber) + " (expected " +
            std::to_string(expectedScannedImages) + ").");
        Require(statistics.collectedImageNumber == expectedCollectedImages,
            "Unexpected number of images collected: " +
            std::to_string(statistics.collectedImageNumber) + " (expected " +
            std::to_string(expectedCollectedImages) + ").");
    }

    void RequireCacheFiles(const std::filesystem::path& cacheDirectory)
    {
        const std::filesystem::path primary = cacheDirectory / L"index.adi";
        const std::filesystem::path backup = cacheDirectory / L"backup.adi";
        Require(std::filesystem::is_regular_file(primary), "Primary cache index is missing.");
        Require(std::filesystem::is_regular_file(backup), "Backup cache index is missing.");
        Require(std::filesystem::file_size(primary) >= 16u, "Primary cache index is unexpectedly short.");
        Require(std::filesystem::file_size(backup) >= 16u, "Backup cache index is unexpectedly short.");
    }

    std::vector<unsigned char> ReadFile(const std::filesystem::path& path)
    {
        std::ifstream input(path, std::ios::binary);
        Require(input.is_open(), "Could not open file: " + path.string());
        return std::vector<unsigned char>(std::istreambuf_iterator<char>(input),
            std::istreambuf_iterator<char>());
    }

    void WriteCorruptFile(const std::filesystem::path& path)
    {
        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not corrupt test file: " + path.string());
        const char corruptBytes[] = "INTENTIONALLY CORRUPTED CACHE FILE";
        output.write(corruptBytes, static_cast<std::streamsize>(sizeof(corruptBytes) - 1u));
        Require(output.good(), "Could not write corrupted test file: " + path.string());
    }

    bool IsImageDataFileName(const std::filesystem::path& path)
    {
        if (path.extension() != L".adi")
            return false;

        const std::wstring stem = path.stem().wstring();
        if (stem.size() != 4u)
            return false;

        return std::all_of(stem.begin(), stem.end(), [](wchar_t character)
        {
            return (character >= L'0' && character <= L'9') ||
                (character >= L'a' && character <= L'f') ||
                (character >= L'A' && character <= L'F');
        });
    }

    void CorruptAllDataFiles(const std::filesystem::path& cacheDirectory)
    {
        std::size_t corruptedCount = 0;
        for (const std::filesystem::directory_entry& entry :
            std::filesystem::directory_iterator(cacheDirectory))
        {
            if (!entry.is_regular_file())
                continue;

            const std::filesystem::path path = entry.path();
            if (!IsImageDataFileName(path))
                continue;

            WriteCorruptFile(path);
            ++corruptedCount;
        }

        Require(corruptedCount > 0u,
            "No four-digit image-data .adi files were created in the cache directory.");
        std::cout << "Corrupted " << corruptedCount
            << " image-data file(s), including every file that either index can reference.\n";
    }

    std::unique_ptr<Engine> CreateConfiguredEngine(Api& api,
        const std::filesystem::path& root, const std::wstring& name,
        const std::filesystem::path& searchDirectory)
    {
        const std::filesystem::path userDirectory = root / name;
        std::unique_ptr<Engine> engine(new Engine(api, userDirectory));
        ConfigureEngine(api, engine->Get(), userDirectory, searchDirectory);
        return engine;
    }

    void RunCacheRegression(Api& api, const std::filesystem::path& root)
    {
        const std::filesystem::path searchDirectory = root / L"images";
        const std::filesystem::path cacheDirectory = root / L"cache";
        CreateDirectory(searchDirectory);
        CreateDirectory(cacheDirectory);
        WriteBitmap(searchDirectory / L"image-a.bmp", 1u);
        WriteBitmap(searchDirectory / L"image-b.bmp", 1u);

        // First-run: an empty but existing directory is not a cache database.
        {
            std::unique_ptr<Engine> engine = CreateConfiguredEngine(api, root, L"engine-first-run", searchDirectory);
            Require(api.loadW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str(), FALSE) != AD_OK,
                "An empty cache directory unexpectedly loaded as a database.");
            Require(api.clear(engine->Get(), AD_FILE_IMAGE_DATA_BASE) == AD_OK,
                "Could not clear memory after an empty-cache load attempt.");
            RunSearch(api, engine->Get(), 2u, 2u);
            Require(api.saveW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str()) == AD_OK,
                "The first cache save failed after scanning source images.");
        }
        RequireCacheFiles(cacheDirectory);
        const std::filesystem::path primaryIndex = cacheDirectory / L"index.adi";
        const std::filesystem::path backupIndex = cacheDirectory / L"backup.adi";

        // A corrupted primary index must recover from a fully valid backup.
        {
            WriteCorruptFile(primaryIndex);
            std::unique_ptr<Engine> engine = CreateConfiguredEngine(api, root, L"engine-backup-recovery", searchDirectory);
            Require(api.loadW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str(), FALSE) == AD_OK,
                "A valid backup index was not used after primary-index corruption.");
            Require(api.saveW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str()) == AD_OK,
                "The recovered backup cache could not be committed as the new primary.");
        }
        RequireCacheFiles(cacheDirectory);
        Require(ReadFile(primaryIndex) == ReadFile(backupIndex),
            "Primary and backup indexes differ after backup recovery was saved.");
        std::cout << "PASS primary-index corruption recovers from backup and rewrites both generations.\n";

        // Check=true is the native cache refresh path; it must preserve a valid
        // database while removing only records that no longer pass file checks.
        {
            std::unique_ptr<Engine> engine = CreateConfiguredEngine(api, root, L"engine-refresh", searchDirectory);
            Require(api.loadW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str(), TRUE) == AD_OK,
                "Native cache validation/refresh failed on a valid cache.");
        }
        RequireCacheFiles(cacheDirectory);
        std::cout << "PASS native cache refresh keeps the committed index and backup.\n";

        // If both indexes are corrupt, the UI's clear-and-rebuild sequence must
        // permit a fresh scan and a new pair of valid index files.
        {
            WriteCorruptFile(primaryIndex);
            WriteCorruptFile(backupIndex);
            std::unique_ptr<Engine> engine = CreateConfiguredEngine(api, root, L"engine-index-rebuild", searchDirectory);
            Require(api.loadW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str(), FALSE) != AD_OK,
                "Two corrupted indexes unexpectedly loaded.");
            Require(api.clear(engine->Get(), AD_FILE_IMAGE_DATA_BASE) == AD_OK,
                "Could not clear partial memory after both indexes failed.");
            RunSearch(api, engine->Get(), 2u, 2u);
            Require(api.saveW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str()) == AD_OK,
                "A fresh cache could not be rebuilt after both indexes were corrupt.");
        }
        RequireCacheFiles(cacheDirectory);
        std::cout << "PASS both corrupt indexes are discarded and rebuilt from source images.\n";

        // Corrupt every data file, not an arbitrary .adi file discovered by
        // directory enumeration. Old, unreferenced data files can remain after
        // a full rebuild, so selecting the first .adi file may miss both indexes.
        // Every four-hex-digit data filename is corrupted while both index files
        // remain intact; therefore every primary/backup reference is invalid.
        {
            CorruptAllDataFiles(cacheDirectory);
            std::unique_ptr<Engine> engine = CreateConfiguredEngine(api, root, L"engine-data-rebuild", searchDirectory);
            // Load every index record regardless of the current search-path filter;
            // otherwise an out-of-scope record could be skipped and hide corruption.
            Require(api.loadW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str(), TRUE) != AD_OK,
                "A cache with corrupted referenced data files unexpectedly loaded.");
            Require(api.clear(engine->Get(), AD_FILE_IMAGE_DATA_BASE) == AD_OK,
                "Could not clear partial records after the referenced data files failed.");
            RunSearch(api, engine->Get(), 2u, 2u);
            Require(api.saveW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str()) == AD_OK,
                "A fresh cache could not be rebuilt after data-file corruption.");
        }
        RequireCacheFiles(cacheDirectory);
        std::cout << "PASS corrupted referenced data files invalidate both generations and permit a clean cache rebuild.\n";

        // Two consecutive backup-commit failures create different primary and
        // backup generations. A retry must reserve the old backup's data-file
        // keys instead of overwriting them before the backup replacement works.
        {
            std::unique_ptr<Engine> engine = CreateConfiguredEngine(api, root, L"engine-save-retry", searchDirectory);
            Require(api.loadW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str(), FALSE) == AD_OK,
                "Could not load the rebuilt cache before the save-retry test.");

            const std::filesystem::path backupTemp = cacheDirectory / L"backup.tmp.adi";
            CreateDirectory(backupTemp);

            WriteBitmap(searchDirectory / L"image-c.bmp", 2u);
            // Two earlier images are valid cache hits; only image-c is newly collected.
            RunSearch(api, engine->Get(), 3u, 1u);
            Require(api.saveW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str()) != AD_OK,
                "A backup-index write failure was incorrectly reported as success.");
            Require(std::filesystem::is_regular_file(primaryIndex),
                "The primary index was lost after the first backup-commit failure.");

            // Keep the backup blocker in place while another generation is
            // written. Without cross-generation key reservation, the next save
            // reuses key 0000 and silently destroys the still-valid backup.
            WriteBitmap(searchDirectory / L"image-d.bmp", 3u);
            // The first failed save updated the primary generation in memory/on disk;
            // image-a, image-b and image-c are cache hits, so only image-d is collected.
            RunSearch(api, engine->Get(), 4u, 1u);
            Require(api.saveW(engine->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str()) != AD_OK,
                "The second backup-index write failure was incorrectly reported as success.");

            // Destroy the primary on purpose: loading must recover from the
            // original backup generation, whose data files must remain intact.
            WriteCorruptFile(primaryIndex);
            std::unique_ptr<Engine> recovery = CreateConfiguredEngine(
                api, root, L"engine-backup-key-reservation", searchDirectory);
            Require(api.loadW(recovery->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str(), FALSE) == AD_OK,
                "A second save overwrote a backup-only data-file key; backup recovery failed.");
            // The original backup contains only image-a and image-b. The newer
            // image-c and image-d records must be recollected from source files.
            RunSearch(api, recovery->Get(), 4u, 2u);

            std::error_code removeError;
            std::filesystem::remove_all(backupTemp, removeError);
            Require(!removeError, "Could not remove the intentional backup-write blocker.");
            Require(api.saveW(recovery->Get(), AD_FILE_IMAGE_DATA_BASE,
                cacheDirectory.c_str()) == AD_OK,
                "A later save could not rebuild the primary and backup after recovery.");
        }
        RequireCacheFiles(cacheDirectory);
        Require(ReadFile(primaryIndex) == ReadFile(backupIndex),
            "Primary and backup indexes differ after the backup-key recovery save.");
        std::cout << "PASS repeated backup commit failures preserve backup-only data keys and permit recovery.\n";
    }
}

int wmain(int argc, wchar_t* argv[])
{
    try
    {
        Require(argc >= 3,
            "Usage: AntiDuplImageCacheRegression.exe <portable-package-directory> <fixture-root>");
        const std::filesystem::path dllDirectory(argv[1]);
        const std::filesystem::path fixtureRoot(argv[2]);

        std::error_code cleanupError;
        std::filesystem::remove_all(fixtureRoot, cleanupError);
        Require(!cleanupError, "Could not clear the previous cache fixture directory.");
        CreateDirectory(fixtureRoot);

        Api api(dllDirectory);
        RunCacheRegression(api, fixtureRoot);

        std::filesystem::remove_all(fixtureRoot, cleanupError);
        Require(!cleanupError, "Could not clean the cache regression fixture directory.");
        std::cout << "ALL NATIVE IMAGE CACHE REGRESSION TESTS PASSED\n";
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "NATIVE IMAGE CACHE REGRESSION TEST FAILED: " << exception.what() << '\n';
        return 1;
    }
    catch (...)
    {
        std::cerr << "NATIVE IMAGE CACHE REGRESSION TEST FAILED: unexpected non-standard exception.\n";
        return 2;
    }
}
