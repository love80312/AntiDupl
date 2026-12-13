// Reuse the existing native orientation-test helpers without changing the
// established synthetic regression suite. The original entry point is renamed
// so this translation unit can provide a dataset-specific wmain.
#define wmain AntiDuplSyntheticTransformOrientationMain
#include "native_transform_orientation.cpp"
#undef wmain

#include <map>
#include <set>

namespace
{
    struct DatasetRow
    {
        std::string folder;
        std::string fileName;
        int expectedClockwiseDegrees = -1;
    };

    struct PairObservation
    {
        bool duplicateFound = false;
        adTransformType transform = AD_TRANSFORM_UNCERTAIN;
        double difference = 0.0;
    };

    std::vector<std::string> ParseCsvRecord(const std::string& line)
    {
        std::vector<std::string> fields;
        std::string field;
        bool quoted = false;

        for (std::size_t index = 0; index < line.size(); ++index)
        {
            const char character = line[index];
            if (character == '"')
            {
                if (quoted && index + 1u < line.size() && line[index + 1u] == '"')
                {
                    field.push_back('"');
                    ++index;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (character == ',' && !quoted)
            {
                fields.push_back(field);
                field.clear();
            }
            else
            {
                field.push_back(character);
            }
        }

        Require(!quoted, "The rotation dataset manifest contains an unterminated CSV quote.");
        fields.push_back(field);
        return fields;
    }

    int ParseIntegerField(const std::string& value, const std::string& fieldName)
    {
        Require(!value.empty(), "The rotation dataset manifest has an empty " + fieldName + " field.");
        std::size_t parsedCharacters = 0;
        const int parsedValue = std::stoi(value, &parsedCharacters, 10);
        Require(parsedCharacters == value.size(),
            "The rotation dataset manifest has an invalid " + fieldName + " value: " + value);
        return parsedValue;
    }

    std::vector<DatasetRow> ReadDatasetManifest(const std::filesystem::path& datasetRoot)
    {
        const std::filesystem::path manifestPath = datasetRoot / L"manifest.csv";
        std::ifstream input(manifestPath, std::ios::binary);
        Require(input.is_open(), "Could not open rotation dataset manifest: " + manifestPath.string());

        std::string line;
        Require(static_cast<bool>(std::getline(input, line)), "The rotation dataset manifest is empty.");
        if (line.size() >= 3u &&
            static_cast<unsigned char>(line[0]) == 0xEFu &&
            static_cast<unsigned char>(line[1]) == 0xBBu &&
            static_cast<unsigned char>(line[2]) == 0xBFu)
        {
            line.erase(0, 3);
        }
        Require(ParseCsvRecord(line).size() == 8u,
            "The rotation dataset manifest header must contain exactly eight columns.");

        std::vector<DatasetRow> rows;
        std::set<std::string> groups;
        std::set<std::string> uniquePaths;
        std::map<std::string, unsigned int> referenceCounts;
        std::size_t totalRows = 0;

        while (std::getline(input, line))
        {
            if (!line.empty() && line.back() == '\r')
                line.pop_back();
            if (line.empty())
                continue;

            const std::vector<std::string> fields = ParseCsvRecord(line);
            Require(fields.size() == 8u,
                "A rotation dataset manifest row does not contain exactly eight columns.");

            const std::string& folder = fields[0];
            const std::string& fileName = fields[1];
            Require(!folder.empty() && !fileName.empty(),
                "The rotation dataset manifest contains an empty folder or file name.");
            Require(folder.find('/') == std::string::npos && folder.find('\\') == std::string::npos &&
                folder.find("..") == std::string::npos,
                "Unsafe relative folder in rotation dataset manifest: " + folder);
            Require(fileName.find('/') == std::string::npos && fileName.find('\\') == std::string::npos &&
                fileName.find("..") == std::string::npos,
                "Unsafe relative file name in rotation dataset manifest: " + fileName);

            const std::string relativePath = folder + "/" + fileName;
            Require(uniquePaths.insert(relativePath).second,
                "Duplicate path in rotation dataset manifest: " + relativePath);
            groups.insert(folder);
            ++totalRows;

            const int width = ParseIntegerField(fields[6], "width");
            const int height = ParseIntegerField(fields[7], "height");
            Require(width > 0 && height > 0,
                "The rotation dataset manifest contains invalid dimensions: " + relativePath);

            if (fileName == "00_reference.png")
            {
                ++referenceCounts[folder];
                continue;
            }

            DatasetRow row;
            row.folder = folder;
            row.fileName = fileName;
            if (!fields[4].empty())
            {
                row.expectedClockwiseDegrees = ParseIntegerField(fields[4], "expected clockwise degrees");
                Require(row.expectedClockwiseDegrees >= 0 && row.expectedClockwiseDegrees < 360,
                    "The rotation dataset manifest contains an out-of-range expected angle: " + relativePath);
            }
            rows.push_back(row);
        }

        Require(!input.bad(), "An I/O error occurred while reading the rotation dataset manifest.");
        Require(totalRows == 58u && rows.size() == 50u,
            "Expected 58 manifest rows (8 references plus 50 variants), got " +
            std::to_string(totalRows) + " rows and " + std::to_string(rows.size()) + " variants.");
        Require(groups.size() == 8u, "Expected exactly eight rotation dataset groups.");
        Require(referenceCounts.size() == groups.size(),
            "Every rotation dataset group must contain exactly one reference image.");
        for (const std::string& group : groups)
        {
            const auto found = referenceCounts.find(group);
            Require(found != referenceCounts.end() && found->second == 1u,
                "Rotation dataset group must have exactly one 00_reference.png: " + group);
        }

        return rows;
    }

    std::string TransformName(adTransformType transform)
    {
        switch (transform)
        {
        case AD_TRANSFORM_UNCERTAIN: return "UNCERTAIN";
        case AD_TRANSFORM_TURN_0: return "TURN_0";
        case AD_TRANSFORM_TURN_90: return "TURN_90";
        case AD_TRANSFORM_TURN_180: return "TURN_180";
        case AD_TRANSFORM_TURN_270: return "TURN_270";
        case AD_TRANSFORM_MIRROR_TURN_0: return "MIRROR_TURN_0";
        case AD_TRANSFORM_MIRROR_TURN_90: return "MIRROR_TURN_90";
        case AD_TRANSFORM_MIRROR_TURN_180: return "MIRROR_TURN_180";
        case AD_TRANSFORM_MIRROR_TURN_270: return "MIRROR_TURN_270";
        default: return "UNKNOWN_TRANSFORM";
        }
    }

    bool IsNoRotationOrUncertain(adTransformType transform)
    {
        return transform == AD_TRANSFORM_TURN_0 || transform == AD_TRANSFORM_UNCERTAIN;
    }

    bool IsMirrorTransform(adTransformType transform)
    {
        return transform >= AD_TRANSFORM_MIRROR_TURN_0 && transform <= AD_TRANSFORM_MIRROR_TURN_270;
    }

    PairObservation InspectDatasetPair(Api& api,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& searchDirectory,
        double threshold,
        const std::string& label)
    {
        EngineGuard engine(api, userDirectory);
        ConfigureEngine(api, engine.handle, searchDirectory,
            AD_COMPARING_BLOCK_SSIM, threshold, true);

        // WEBP is explicitly enabled here because the existing transform test
        // configuration disables it. EXIF is a separate image-file type in
        // adSearchOptions; JPEG EXIF Orientation tags are still read via JPEG=TRUE.
        adSearchOptions searchOptions{};
        Require(api.optionsGet(engine.handle, AD_OPTIONS_SEARCH, &searchOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_SEARCH) failed for dataset case " + label);
        searchOptions.WEBP = TRUE;
        searchOptions.EXIF = FALSE;
        Require(api.optionsSet(engine.handle, AD_OPTIONS_SEARCH, &searchOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_SEARCH) failed for dataset case " + label);

        Require(api.search(engine.handle) == AD_OK, "adSearch failed for dataset case " + label);

        adStatistic statistics{};
        Require(api.statisticGet(engine.handle, &statistics) == AD_OK,
            "adStatisticGet failed for dataset case " + label);
        Require(statistics.searchedImageNumber == 2,
            "Expected exactly two scanned images for " + label + ", got " +
            std::to_string(statistics.searchedImageNumber) +
            ". Check the JPEG/PNG/WEBP format filters and dataset file paths.");
        Require(statistics.duplImagePairNumber <= 1,
            "A two-image dataset case produced more than one duplicate pair: " + label);

        PairObservation observation;
        if (statistics.duplImagePairNumber == 0)
            return observation;

        adSize start = 0;
        adSize count = 1;
        std::unique_ptr<adResultW> result(new adResultW{});
        Require(api.resultGetW(engine.handle, &start, result.get(), &count) == AD_OK,
            "adResultGetW failed for dataset case " + label);
        Require(count == 1 && result->type == AD_RESULT_DUPL_IMAGE_PAIR,
            "Could not retrieve exactly one duplicate pair for dataset case " + label);

        const std::wstring firstPath(result->first.path);
        const std::wstring secondPath(result->second.path);
        Require(firstPath < secondPath,
            "Dataset pair result ordering is not path-canonical for " + label);

        observation.duplicateFound = true;
        observation.transform = result->transform;
        observation.difference = result->difference;
        return observation;
    }

    void CopyDatasetPair(const std::filesystem::path& referenceSource,
        const std::filesystem::path& variantSource,
        const std::filesystem::path& caseRoot)
    {
        const std::filesystem::path referenceTarget = caseRoot / L"folder-a" / L"00_reference.png";
        const std::filesystem::path variantTarget = caseRoot / L"folder-b" / variantSource.filename();
        std::error_code error;
        std::filesystem::create_directories(referenceTarget.parent_path(), error);
        Require(!error, "Could not create dataset reference folder: " + error.message());
        std::filesystem::create_directories(variantTarget.parent_path(), error);
        Require(!error, "Could not create dataset variant folder: " + error.message());
        std::filesystem::copy_file(referenceSource, referenceTarget,
            std::filesystem::copy_options::overwrite_existing, error);
        Require(!error, "Could not copy dataset reference image: " + referenceSource.string() +
            " (" + error.message() + ")");
        std::filesystem::copy_file(variantSource, variantTarget,
            std::filesystem::copy_options::overwrite_existing, error);
        Require(!error, "Could not copy dataset variant image: " + variantSource.string() +
            " (" + error.message() + ")");
    }

    Pixel HybridShiftTexturePixel(std::uint32_t x, std::uint32_t y)
    {
        const std::uint32_t pattern = (x * 37u + y * 53u + x * y * 7u +
            (x / 8u) * 19u + (y / 8u) * 31u) % 65u;
        const std::uint8_t value = static_cast<std::uint8_t>(90u + pattern);
        return Pixel{ value, value, value };
    }

    Pixel HybridShiftedPixel(std::uint32_t x, std::uint32_t y, bool alterChroma)
    {
        constexpr std::uint32_t shiftX = 8u;
        if (x < shiftX)
            return Pixel{ 128u, 128u, 128u };

        Pixel pixel = HybridShiftTexturePixel(x - shiftX, y);
        if (alterChroma && x >= 40u && x < 56u && y >= 48u && y < 64u)
        {
            // Nearly preserve luminance while changing two RGB channels. The
            // gray SSIM gate should still pass; Hybrid's local RGB validation
            // must reject this translated false positive.
            pixel.red = static_cast<std::uint8_t>(pixel.red + 59u);
            pixel.green = static_cast<std::uint8_t>(pixel.green - 30u);
        }
        return pixel;
    }

    struct HybridAlphaPixel
    {
        Pixel color;
        std::uint8_t alpha = 255u;
    };

    template <typename PixelFactory>
    void WriteHybridAlphaPng(const std::filesystem::path& path,
        std::uint32_t width, std::uint32_t height, PixelFactory pixelFactory)
    {
        std::error_code error;
        std::filesystem::create_directories(path.parent_path(), error);
        Require(!error, "Could not create Hybrid alpha fixture directory: " + error.message());

        Gdiplus::Bitmap bitmap(static_cast<INT>(width), static_cast<INT>(height),
            PixelFormat32bppARGB);
        Require(bitmap.GetLastStatus() == Gdiplus::Ok,
            "Could not create the Hybrid alpha fixture bitmap.");

        for (std::uint32_t y = 0; y < height; ++y)
        {
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const HybridAlphaPixel pixel = pixelFactory(x, y);
                const Gdiplus::Color color(pixel.alpha, pixel.color.red,
                    pixel.color.green, pixel.color.blue);
                Require(bitmap.SetPixel(static_cast<INT>(x), static_cast<INT>(y), color) == Gdiplus::Ok,
                    "Could not write a pixel into the Hybrid alpha fixture.");
            }
        }

        const CLSID pngEncoder = GetPngEncoderClsid();
        Require(bitmap.Save(path.c_str(), &pngEncoder, nullptr) == Gdiplus::Ok,
            "Could not save the Hybrid alpha PNG fixture: " + path.string());
    }

    HybridAlphaPixel HybridShiftedAlphaPixel(std::uint32_t x, std::uint32_t y,
        bool alterAlpha)
    {
        constexpr std::uint32_t shiftX = 4u;
        if (x < shiftX)
            return HybridAlphaPixel{ Pixel{ 128u, 128u, 128u }, 255u };

        HybridAlphaPixel pixel{ HybridShiftTexturePixel(x - shiftX, y), 255u };
        if (alterAlpha && y == 40u && (x == 40u || x == 41u))
        {
            // Two thumbnail pixels are changed by 20 alpha levels. Their
            // composited RGB error remains under the 2-percent local color
            // threshold, while the aligned 4x4 alpha metric exceeds it.
            pixel.alpha = 235u;
        }
        return pixel;
    }

    PairObservation InspectHybridShiftPair(Api& api,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& searchDirectory,
        bool shiftedImage,
        adSize expectedPairs,
        const std::string& label)
    {
        EngineGuard engine(api, userDirectory);
        ConfigureEngine(api, engine.handle, searchDirectory,
            AD_COMPARING_HYBRID, 2.0, false);

        adCompareOptions compareOptions{};
        Require(api.optionsGet(engine.handle, AD_OPTIONS_COMPARE, &compareOptions) == AD_OK,
            "adOptionsGet(AD_OPTIONS_COMPARE) failed for Hybrid shift case " + label);
        compareOptions.shiftedImage = shiftedImage ? TRUE : FALSE;
        compareOptions.transformedImage = FALSE;
        Require(api.optionsSet(engine.handle, AD_OPTIONS_COMPARE, &compareOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_COMPARE) failed for Hybrid shift case " + label);

        Require(api.search(engine.handle) == AD_OK, "adSearch failed for Hybrid shift case " + label);
        adStatistic statistics{};
        Require(api.statisticGet(engine.handle, &statistics) == AD_OK,
            "adStatisticGet failed for Hybrid shift case " + label);
        Require(statistics.searchedImageNumber == 2,
            "Expected exactly two scanned images for Hybrid shift case " + label + ", got " +
            std::to_string(statistics.searchedImageNumber));
        Require(statistics.duplImagePairNumber == expectedPairs,
            "Unexpected duplicate-pair count for Hybrid shift case " + label + ": expected " +
            std::to_string(expectedPairs) + ", got " + std::to_string(statistics.duplImagePairNumber));

        PairObservation observation;
        if (statistics.duplImagePairNumber == 0)
        {
            std::cout << "PASS " << label << ": duplicatePairs=0\n";
            return observation;
        }

        adSize start = 0;
        adSize count = 1;
        std::unique_ptr<adResultW> result(new adResultW{});
        Require(api.resultGetW(engine.handle, &start, result.get(), &count) == AD_OK,
            "adResultGetW failed for Hybrid shift case " + label);
        Require(count == 1 && result->type == AD_RESULT_DUPL_IMAGE_PAIR,
            "Could not retrieve exactly one Hybrid shifted duplicate pair for " + label);
        Require(std::wstring(result->first.path) < std::wstring(result->second.path),
            "Hybrid shifted result ordering is not path-canonical for " + label);

        observation.duplicateFound = true;
        observation.transform = result->transform;
        observation.difference = result->difference;
        std::cout << "PASS " << label << ": transform=" << TransformName(observation.transform)
            << ", difference=" << observation.difference << '\n';
        return observation;
    }

    void RunHybridShiftRegression(Api& api, const std::filesystem::path& fixtureRoot)
    {
        const std::filesystem::path baseRoot = fixtureRoot / L"hybrid-shift-regression";
        const std::filesystem::path positiveRoot = baseRoot / L"positive";
        WriteBitmap(positiveRoot / L"folder-a" / L"reference.bmp", 128u, 128u,
            [](std::uint32_t x, std::uint32_t y) { return HybridShiftTexturePixel(x, y); });
        WriteBitmap(positiveRoot / L"folder-b" / L"translated.bmp", 128u, 128u,
            [](std::uint32_t x, std::uint32_t y) { return HybridShiftedPixel(x, y, false); });

        const PairObservation shifted = InspectHybridShiftPair(api,
            baseRoot / L"user-shift-enabled", positiveRoot, true, 1,
            "Hybrid accepts an 8-pixel horizontal translation after aligned SSIM/RGB validation");
        Require(shifted.duplicateFound && shifted.transform == AD_TRANSFORM_TURN_0,
            "A translated Hybrid pair must remain a no-rotation result.");

        const PairObservation unshifted = InspectHybridShiftPair(api,
            baseRoot / L"user-shift-disabled", positiveRoot, false, 0,
            "Hybrid keeps shifted matching disabled when the option is off");
        Require(!unshifted.duplicateFound,
            "Hybrid unexpectedly accepted a translated pair while shifted matching was disabled.");

        const std::filesystem::path chromaRoot = baseRoot / L"chroma-negative";
        WriteBitmap(chromaRoot / L"folder-a" / L"reference.bmp", 128u, 128u,
            [](std::uint32_t x, std::uint32_t y) { return HybridShiftTexturePixel(x, y); });
        WriteBitmap(chromaRoot / L"folder-b" / L"translated-chroma-change.bmp", 128u, 128u,
            [](std::uint32_t x, std::uint32_t y) { return HybridShiftedPixel(x, y, true); });

        const PairObservation chromaNegative = InspectHybridShiftPair(api,
            baseRoot / L"user-chroma-negative", chromaRoot, true, 0,
            "Hybrid rejects a translated local chroma change despite near-matched luminance");
        Require(!chromaNegative.duplicateFound,
            "Hybrid accepted a translated RGB-changed image after grayscale alignment.");

        const std::filesystem::path alphaRoot = baseRoot / L"alpha-negative";
        WriteHybridAlphaPng(alphaRoot / L"folder-a" / L"reference.png", 64u, 64u,
            [](std::uint32_t x, std::uint32_t y)
            {
                return HybridAlphaPixel{ HybridShiftTexturePixel(x, y), 255u };
            });
        WriteHybridAlphaPng(alphaRoot / L"folder-b" / L"translated-alpha-change.png", 64u, 64u,
            [](std::uint32_t x, std::uint32_t y)
            {
                return HybridShiftedAlphaPixel(x, y, true);
            });

        const PairObservation alphaNegative = InspectHybridShiftPair(api,
            baseRoot / L"user-alpha-negative", alphaRoot, true, 0,
            "Hybrid rejects a translated local alpha change that remains below the RGB block threshold");
        Require(!alphaNegative.duplicateFound,
            "Hybrid accepted a translated image whose aligned alpha plane differs.");
    }

    void RunRotationDataset(Api& api,
        const std::filesystem::path& datasetRoot,
        const std::filesystem::path& fixtureRoot)
    {
        const std::vector<DatasetRow> rows = ReadDatasetManifest(datasetRoot);
        std::size_t exactRotationCount = 0;
        std::size_t noRotationGuardCount = 0;
        std::size_t exifGuardCount = 0;
        std::size_t mirrorObservationCount = 0;
        std::size_t diagnosticCount = 0;

        for (const DatasetRow& row : rows)
        {
            const std::string label = row.folder + "/" + row.fileName;
            const std::filesystem::path groupRoot = datasetRoot / row.folder;
            const std::filesystem::path referenceSource = groupRoot / L"00_reference.png";
            const std::filesystem::path variantSource = groupRoot / row.fileName;
            Require(std::filesystem::is_regular_file(referenceSource),
                "Missing dataset reference image: " + referenceSource.string());
            Require(std::filesystem::is_regular_file(variantSource),
                "Missing dataset variant image: " + variantSource.string());

            const std::string caseName = row.folder + "_" + row.fileName;
            const std::filesystem::path caseRoot = fixtureRoot / L"pairs" / caseName;
            const std::filesystem::path userDirectory = fixtureRoot / L"user-data" / caseName;
            CopyDatasetPair(referenceSource, variantSource, caseRoot);

            const bool exactQuarterTurnGroup = row.folder == "02_exact_quarter_turns";
            const bool combinedExactQuarterTurn = row.folder == "06_rotation_plus_other_changes" &&
                (row.expectedClockwiseDegrees == 90 || row.expectedClockwiseDegrees == 180 ||
                    row.expectedClockwiseDegrees == 270);
            const bool exactQuarterTurn = exactQuarterTurnGroup || combinedExactQuarterTurn;
            const double threshold = exactQuarterTurnGroup ? 5.0 : 20.0;
            const PairObservation observation = InspectDatasetPair(api, userDirectory,
                caseRoot, threshold, label);

            if (exactQuarterTurn)
            {
                Require(row.expectedClockwiseDegrees == 90 || row.expectedClockwiseDegrees == 180 ||
                    row.expectedClockwiseDegrees == 270,
                    "An exact quarter-turn test row has no valid expected angle: " + label);
                Require(observation.duplicateFound,
                    "BlockSSIM did not recognize the expected rotated duplicate: " + label);
                const adTransformType expected = ExpectedTransform(
                    static_cast<unsigned int>(row.expectedClockwiseDegrees), true);
                Require(observation.transform == expected,
                    "Wrong BlockSSIM direction for " + label + ": expected " +
                    TransformName(expected) + ", got " + TransformName(observation.transform));
                ++exactRotationCount;
                std::cout << "PASS exact rotation " << label << ": " <<
                    TransformName(observation.transform) << ", difference=" <<
                    observation.difference << '\n';
                continue;
            }

            if (!observation.duplicateFound)
            {
                if (row.folder == "07_exif_orientation_metadata")
                {
                    throw std::runtime_error("BlockSSIM did not match the EXIF-only JPEG variant: " + label);
                }
                if (row.folder == "04_mirror_controls")
                {
                    throw std::runtime_error("BlockSSIM did not match the exact mirror-control variant: " + label);
                }
                if (row.folder == "01_same_orientation_no_rotation" &&
                    row.fileName == "01_exact_copy.png")
                {
                    throw std::runtime_error("BlockSSIM did not match the exact-copy no-rotation control.");
                }
                std::cout << "INFO no duplicate pair at threshold " << threshold << ": " << label
                    << " (orientation assertion skipped because no pair was reported)\n";
                if (row.folder == "03_arbitrary_angle_rotations" ||
                    row.folder == "06_rotation_plus_other_changes" ||
                    row.folder == "04_mirror_controls")
                    ++diagnosticCount;
                continue;
            }

            if (row.folder == "01_same_orientation_no_rotation" &&
                row.fileName == "01_exact_copy.png")
            {
                Require(observation.transform == AD_TRANSFORM_TURN_0,
                    "The exact-copy control must be classified as TURN_0, got " +
                    TransformName(observation.transform));
                ++noRotationGuardCount;
                std::cout << "PASS exact-copy orientation baseline: TURN_0\n";
                continue;
            }

            if (row.folder == "01_same_orientation_no_rotation" ||
                row.folder == "05_crop_scale_padding" ||
                row.folder == "07_exif_orientation_metadata" ||
                row.folder == "08_content_change_controls")
            {
                Require(row.expectedClockwiseDegrees == 0,
                    "A no-rotation guard row must declare expected angle 0: " + label);
                Require(IsNoRotationOrUncertain(observation.transform),
                    "False rotation/mirror classification for a no-rotation control " + label +
                    ": got " + TransformName(observation.transform));
                ++noRotationGuardCount;
                if (row.folder == "07_exif_orientation_metadata")
                    ++exifGuardCount;
                std::cout << "PASS no-rotation guard " << label << ": "
                    << TransformName(observation.transform) << ", difference="
                    << observation.difference << '\n';
                continue;
            }

            if (row.folder == "04_mirror_controls")
            {
                if (row.fileName == "03_flip_both_axes.png")
                {
                    Require(observation.transform == AD_TRANSFORM_TURN_180 ||
                        observation.transform == AD_TRANSFORM_UNCERTAIN ||
                        IsMirrorTransform(observation.transform),
                        "A double-axis flip must not be reported as an unrelated transform: " +
                        TransformName(observation.transform));
                }
                else
                {
                    Require(IsMirrorTransform(observation.transform) ||
                        observation.transform == AD_TRANSFORM_UNCERTAIN,
                        "A single-axis mirror must not be mislabeled as a pure rotation: " + label +
                        " (got " + TransformName(observation.transform) + ")");
                }
                ++mirrorObservationCount;
                std::cout << "PASS mirror control " << label << ": "
                    << TransformName(observation.transform) << '\n';
                continue;
            }

            // Arbitrary-angle images do not have a corresponding exact enum in
            // adTransformType. Record the classifier's result, but do not turn
            // an approximate angle into a false exact-angle pass/fail gate.
            ++diagnosticCount;
            std::cout << "OBSERVE arbitrary-angle/combined case " << label << ": "
                << TransformName(observation.transform) << ", difference="
                << observation.difference << '\n';
        }

        Require(exactRotationCount == 6u,
            "Expected six hard-gated exact rotations (three quarter-turns plus three combined cases), got " +
            std::to_string(exactRotationCount));
        Require(exifGuardCount == 4u,
            "Expected all four EXIF-only JPEG cases to match and retain pixel orientation 0 degrees; got " +
            std::to_string(exifGuardCount));

        std::cout << "Rotation dataset summary: " << rows.size() << " variants, "
            << exactRotationCount << " exact-rotation gates, "
            << noRotationGuardCount << " no-rotation guards, "
            << exifGuardCount << " EXIF metadata guards, "
            << mirrorObservationCount << " mirror observations, "
            << diagnosticCount << " diagnostic-only cases.\n";
    }
}

int wmain(int argc, wchar_t* argv[])
{
    try
    {
        Require(argc >= 4,
            "Usage: AntiDuplRotationDataset.exe <portable-package-directory> <dataset-root> <fixture-root>");

        const std::filesystem::path dllDirectory(argv[1]);
        const std::filesystem::path datasetRoot(argv[2]);
        const std::filesystem::path fixtureRoot(argv[3]);
        Require(std::filesystem::is_directory(datasetRoot),
            "Rotation dataset directory does not exist: " + datasetRoot.string());

        std::error_code error;
        std::filesystem::remove_all(fixtureRoot, error);
        Require(!error, "Could not clear previous rotation dataset fixtures: " + error.message());
        std::filesystem::create_directories(fixtureRoot, error);
        Require(!error, "Could not create rotation dataset fixture directory: " + error.message());

        GdiplusSession gdiplus;
        Api api(dllDirectory);
        RunHybridShiftRegression(api, fixtureRoot);
        RunRotationDataset(api, datasetRoot, fixtureRoot);
        std::cout << "ALL ROTATION DATASET AND HYBRID SHIFT REGRESSION TESTS PASSED\n";
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "ROTATION DATASET REGRESSION TEST FAILED: "
            << exception.what() << '\n';
        return 1;
    }
    catch (...)
    {
        std::cerr << "ROTATION DATASET REGRESSION TEST FAILED: unexpected error\n";
        return 1;
    }
}
