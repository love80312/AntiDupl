// Uses the same production DLL API and comparison-option setup as the existing
// native transform regression tests. This is an opt-in public-dataset benchmark;
// it does not modify thresholds or production code.
#define wmain AntiDuplSyntheticTransformOrientationMain
#include "../native_transform_orientation.cpp"
#undef wmain

#include <array>
#include <cmath>
#include <cwctype>
#include <iomanip>
#include <map>
#include <set>

namespace
{
    struct CopydaysImage
    {
        std::string imageId;
        std::string relativePath;
        std::string groupId;
        std::string splitType;
        std::string queryId;
        bool isReference = false;
    };

    struct AlgorithmCase
    {
        adAlgorithmComparing algorithm;
        double baselineThreshold;
        double scanThreshold;
        const char* name;
    };

    struct PairKey
    {
        std::size_t first = 0;
        std::size_t second = 0;

        bool operator<(const PairKey& other) const
        {
            return first < other.first || (first == other.first && second < other.second);
        }
    };

    struct PairResult
    {
        PairKey key;
        double difference = 0.0;
        adTransformType transform = AD_TRANSFORM_UNCERTAIN;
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
        Require(!quoted, "Copydays CSV contains an unterminated quoted field.");
        fields.push_back(field);
        return fields;
    }

    std::string CsvEscape(const std::string& value)
    {
        if (value.find_first_of(",\"\r\n") == std::string::npos)
            return value;
        std::string escaped = "\"";
        for (const char character : value)
        {
            if (character == '"')
                escaped.push_back('"');
            escaped.push_back(character);
        }
        escaped.push_back('"');
        return escaped;
    }

    void StripTrailingCarriageReturn(std::string& line)
    {
        if (!line.empty() && line.back() == '\r')
            line.pop_back();
    }

    std::vector<CopydaysImage> ReadCopydaysManifest(const std::filesystem::path& datasetRoot)
    {
        const std::filesystem::path manifestPath = datasetRoot / L"images.csv";
        std::ifstream input(manifestPath, std::ios::binary);
        Require(input.is_open(), "Could not open Copydays manifest: " + manifestPath.string());

        std::string line;
        Require(static_cast<bool>(std::getline(input, line)), "Copydays images.csv is empty.");
        StripTrailingCarriageReturn(line);
        if (line.size() >= 3u && static_cast<unsigned char>(line[0]) == 0xEFu &&
            static_cast<unsigned char>(line[1]) == 0xBBu && static_cast<unsigned char>(line[2]) == 0xBFu)
            line.erase(0, 3);
        const std::vector<std::string> header = ParseCsvRecord(line);
        Require(header.size() == 6u && header[0] == "image_id" &&
            header[1] == "relative_path" && header[2] == "group_id" &&
            header[5] == "is_reference",
            "Copydays manifest header does not match the expected six-column schema.");

        std::vector<CopydaysImage> images;
        std::set<std::string> imageIds;
        std::set<std::string> relativePaths;
        std::map<std::string, unsigned int> referenceCount;
        while (std::getline(input, line))
        {
            StripTrailingCarriageReturn(line);
            if (line.empty())
                continue;
            const std::vector<std::string> fields = ParseCsvRecord(line);
            Require(fields.size() == 6u, "Copydays manifest row must contain six columns.");

            CopydaysImage item;
            item.imageId = fields[0];
            item.relativePath = fields[1];
            item.groupId = fields[2];
            item.splitType = fields[3];
            item.queryId = fields[4];
            Require(fields[5] == "0" || fields[5] == "1",
                "Invalid is_reference value in Copydays manifest: " + item.imageId);
            item.isReference = fields[5] == "1";
            Require(!item.imageId.empty() && !item.relativePath.empty() && !item.groupId.empty(),
                "Copydays manifest contains an empty image ID, path or group ID.");
            const std::filesystem::path relative(item.relativePath);
            Require(!relative.is_absolute(), "Copydays path must be relative: " + item.relativePath);
            for (const auto& component : relative)
                Require(component != L"..", "Copydays path escapes its dataset root: " + item.relativePath);
            Require(imageIds.insert(item.imageId).second, "Duplicate Copydays image ID: " + item.imageId);
            Require(relativePaths.insert(relative.generic_string()).second,
                "Duplicate Copydays relative path: " + item.relativePath);
            Require(std::filesystem::is_regular_file(datasetRoot / relative),
                "Copydays image does not exist: " + item.relativePath);
            if (item.isReference)
                ++referenceCount[item.groupId];
            images.push_back(std::move(item));
        }
        Require(!input.bad(), "I/O error while reading Copydays manifest.");
        Require(images.size() >= 2u, "Copydays manifest contains fewer than two images.");
        for (const CopydaysImage& image : images)
            Require(referenceCount[image.groupId] == 1u,
                "Each Copydays source group must contain exactly one reference: " + image.groupId);
        return images;
    }

    std::wstring NormalizePath(const std::filesystem::path& input)
    {
        std::error_code error;
        std::filesystem::path normalized = std::filesystem::weakly_canonical(input, error);
        if (error)
        {
            error.clear();
            normalized = std::filesystem::absolute(input, error).lexically_normal();
            Require(!error, "Could not normalize image path: " + input.string());
        }
        std::wstring value = normalized.native();
        std::transform(value.begin(), value.end(), value.begin(),
            [](wchar_t character) { return static_cast<wchar_t>(std::towlower(character)); });
        return value;
    }

    std::string AlgorithmName(adAlgorithmComparing algorithm)
    {
        switch (algorithm)
        {
        case AD_COMPARING_SQUARED_SUM: return "SquaredSum";
        case AD_COMPARING_SSIM: return "SSIM";
        case AD_COMPARING_LOCAL_COLOR: return "LocalColor";
        case AD_COMPARING_BLOCK_SSIM: return "BlockSSIM";
        case AD_COMPARING_HYBRID: return "Hybrid";
        default: return "Unknown";
        }
    }

    double SafeRatio(std::size_t numerator, std::size_t denominator)
    {
        return denominator == 0u ? 0.0 :
            static_cast<double>(numerator) / static_cast<double>(denominator);
    }

    std::vector<PairResult> RunAlgorithm(Api& api,
        const std::filesystem::path& datasetRoot,
        const std::filesystem::path& userRoot,
        const std::vector<CopydaysImage>& images,
        const AlgorithmCase& test,
        adSize& searchedImages,
        adSize& comparedImages,
        adSize& reportedPairs)
    {
        const std::filesystem::path userDirectory = userRoot / AlgorithmName(test.algorithm);
        EngineGuard engine(api, userDirectory);
        ConfigureEngine(api, engine.handle, datasetRoot, test.algorithm, test.scanThreshold, true);

        adAdvancedOptions advanced{};
        Require(api.optionsGet(engine.handle, AD_OPTIONS_ADVANCED, &advanced) == AD_OK,
            "adOptionsGet(AD_OPTIONS_ADVANCED) failed for " + AlgorithmName(test.algorithm));
        advanced.collectThreadCount = 1;
        advanced.compareThreadCount = 2;
        advanced.resultCountMax = 100000;
        Require(api.optionsSet(engine.handle, AD_OPTIONS_ADVANCED, &advanced) == AD_OK,
            "adOptionsSet(AD_OPTIONS_ADVANCED) failed for " + AlgorithmName(test.algorithm));

        Require(api.search(engine.handle) == AD_OK,
            "adSearch failed for " + AlgorithmName(test.algorithm));
        adStatistic statistics{};
        Require(api.statisticGet(engine.handle, &statistics) == AD_OK,
            "adStatisticGet failed for " + AlgorithmName(test.algorithm));
        Require(statistics.searchedImageNumber == static_cast<adSize>(images.size()),
            "AntiDupl did not scan every manifest image for " + AlgorithmName(test.algorithm) +
            "; expected=" + std::to_string(images.size()) + ", got=" +
            std::to_string(statistics.searchedImageNumber));
        Require(statistics.duplImagePairNumber < 100000,
            "The Copydays result count reached the configured cap; increase resultCountMax before trusting recall.");

        std::map<std::wstring, std::size_t> imageByPath;
        for (std::size_t index = 0; index < images.size(); ++index)
            imageByPath.emplace(NormalizePath(datasetRoot / images[index].relativePath), index);

        std::vector<PairResult> results;
        results.reserve(static_cast<std::size_t>(statistics.duplImagePairNumber));
        constexpr adSize pageCapacity = 128;
        adSize offset = 0;
        while (offset < statistics.duplImagePairNumber)
        {
            const adSize remaining = statistics.duplImagePairNumber - offset;
            const adSize capacity = (std::min)(pageCapacity, remaining);
            std::vector<adResultW> page(static_cast<std::size_t>(capacity));
            adSize pageStart = offset;
            adSize pageCount = capacity;
            Require(api.resultGetW(engine.handle, &pageStart, page.data(), &pageCount) == AD_OK,
                "adResultGetW failed while reading Copydays predictions for " + AlgorithmName(test.algorithm));
            Require(pageCount > 0 && pageCount <= capacity,
                "adResultGetW returned an invalid page size for " + AlgorithmName(test.algorithm));

            for (adSize index = 0; index < pageCount; ++index)
            {
                const adResultW& result = page[static_cast<std::size_t>(index)];
                if (result.type != AD_RESULT_DUPL_IMAGE_PAIR)
                    continue;
                const auto first = imageByPath.find(NormalizePath(std::filesystem::path(std::wstring(result.first.path))));
                const auto second = imageByPath.find(NormalizePath(std::filesystem::path(std::wstring(result.second.path))));
                Require(first != imageByPath.end() && second != imageByPath.end(),
                    "AntiDupl returned a pair path that is not present in the Copydays manifest.");
                Require(first->second != second->second, "AntiDupl returned a self-pair.");

                PairResult item;
                item.key.first = (std::min)(first->second, second->second);
                item.key.second = (std::max)(first->second, second->second);
                item.difference = result.difference;
                item.transform = result.transform;
                results.push_back(item);
            }
            offset += pageCount;
        }
        searchedImages = statistics.searchedImageNumber;
        comparedImages = statistics.comparedImageNumber;
        reportedPairs = statistics.duplImagePairNumber;
        Require(results.size() == static_cast<std::size_t>(reportedPairs),
            "Retrieved pair-result count does not match AntiDupl statistics for " + AlgorithmName(test.algorithm));
        std::sort(results.begin(), results.end(), [](const PairResult& first, const PairResult& second)
        {
            if (first.key < second.key) return true;
            if (second.key < first.key) return false;
            return first.difference < second.difference;
        });
        results.erase(std::unique(results.begin(), results.end(), [](const PairResult& first, const PairResult& second)
        {
            return !(first.key < second.key) && !(second.key < first.key);
        }), results.end());
        Require(results.size() == static_cast<std::size_t>(reportedPairs),
            "AntiDupl returned duplicate pair identities; benchmark cannot count them safely.");
        std::cout << "MEASURE " << AlgorithmName(test.algorithm)
            << " scanThreshold=" << test.scanThreshold
            << " images=" << searchedImages
            << " compared=" << comparedImages
            << " pairs=" << reportedPairs << '\n';
        return results;
    }

    int Run(const std::filesystem::path& dllDirectory,
        const std::filesystem::path& datasetRoot,
        const std::filesystem::path& userRoot,
        const std::filesystem::path& summaryPath,
        const std::filesystem::path& pairDetailsPath,
        const std::filesystem::path& candidatePairScoresPath)
    {
        const std::vector<CopydaysImage> images = ReadCopydaysManifest(datasetRoot);
        std::map<std::string, std::size_t> groupCounts;
        for (const CopydaysImage& image : images)
            ++groupCounts[image.groupId];

        std::size_t positivePairs = 0;
        for (const auto& group : groupCounts)
            positivePairs += group.second * (group.second - 1u) / 2u;
        const std::size_t totalPairs = images.size() * (images.size() - 1u) / 2u;
        Require(positivePairs <= totalPairs, "Copydays ground-truth pair count is invalid.");
        const std::size_t negativePairs = totalPairs - positivePairs;

        // The first value preserves the existing regression operating point.
        // The second value collects a broad score set for offline threshold
        // analysis only. SquaredSum is capped at 15 because TOptions::Import
        // normalizes larger values; the other algorithms support 50.
        const std::array<AlgorithmCase, 5> algorithms = {{
            { AD_COMPARING_SQUARED_SUM, 1.0, 15.0, "SquaredSum" },
            { AD_COMPARING_SSIM, 1.0, 50.0, "SSIM" },
            { AD_COMPARING_LOCAL_COLOR, 4.0, 50.0, "LocalColor" },
            { AD_COMPARING_BLOCK_SSIM, 1.0, 50.0, "BlockSSIM" },
            { AD_COMPARING_HYBRID, 4.0, 50.0, "Hybrid" },
        }};

        Api api(dllDirectory);
        std::filesystem::create_directories(userRoot);
        std::ofstream summary(summaryPath, std::ios::binary | std::ios::trunc);
        std::ofstream details(pairDetailsPath, std::ios::binary | std::ios::trunc);
        std::ofstream candidateScores(candidatePairScoresPath, std::ios::binary | std::ios::trunc);
        Require(summary.is_open() && details.is_open() && candidateScores.is_open(),
            "Could not create Copydays output CSV files.");
        summary << "algorithm,threshold,image_count,source_groups,expected_positive_pairs,expected_negative_pairs,"
            "anti_dupl_pairs,true_positive,false_positive,true_negative,false_negative,precision,recall,specificity,f1,"
            "searched_images,compared_images,scan_threshold,scan_pairs\n";
        details << "algorithm,threshold,image_a,image_b,group_a,group_b,truth,prediction,difference,transform\n";
        candidateScores << "algorithm,scan_threshold,image_a,image_b,group_a,group_b,split_a,split_b,truth,difference,transform\n";

        for (const AlgorithmCase& test : algorithms)
        {
            adSize searched = 0, compared = 0, reported = 0;
            const std::vector<PairResult> results = RunAlgorithm(api,
                datasetRoot, userRoot, images, test, searched, compared, reported);
            std::size_t truePositive = 0, falsePositive = 0, baselinePairs = 0;
            std::set<PairKey> predictedKeys;
            for (const PairResult& result : results)
            {
                const CopydaysImage& first = images[result.key.first];
                const CopydaysImage& second = images[result.key.second];
                const bool positive = first.groupId == second.groupId;

                // Keep every result returned by the broad scan. The Python
                // analyzer uses these scores to build a threshold score-event
                // curve over all pair results emitted by this broad scan.
                candidateScores << AlgorithmName(test.algorithm) << ',' << test.scanThreshold << ','
                    << CsvEscape(first.relativePath) << ',' << CsvEscape(second.relativePath) << ','
                    << first.groupId << ',' << second.groupId << ','
                    << first.splitType << ',' << second.splitType << ','
                    << (positive ? "positive" : "negative") << ','
                    << std::setprecision(17) << result.difference << ','
                    << static_cast<int>(result.transform) << '\n';

                // Reconstruct the original regression operating point in the
                // existing summary/details files. AntiDupl may add 1e-6 after
                // acceptance when pixel CRC32 differs; the public result does
                // not expose that flag, so the boundary has a 1e-6 ambiguity.
                if (result.difference > test.baselineThreshold + 0.000001)
                    continue;

                ++baselinePairs;
                predictedKeys.insert(result.key);
                if (positive) ++truePositive;
                else ++falsePositive;
                details << AlgorithmName(test.algorithm) << ',' << test.baselineThreshold << ','
                    << CsvEscape(first.relativePath) << ',' << CsvEscape(second.relativePath) << ','
                    << first.groupId << ',' << second.groupId << ','
                    << (positive ? "positive" : "negative") << ",matched,"
                    << std::setprecision(12) << result.difference << ','
                    << static_cast<int>(result.transform) << '\n';
            }
            // List every missed same-source pair so the report is actionable.
            // Difference/transform are blank because AntiDupl did not emit a result.
            for (std::size_t firstIndex = 0; firstIndex < images.size(); ++firstIndex)
            {
                for (std::size_t secondIndex = firstIndex + 1u; secondIndex < images.size(); ++secondIndex)
                {
                    if (images[firstIndex].groupId != images[secondIndex].groupId)
                        continue;
                    PairKey key{ firstIndex, secondIndex };
                    if (predictedKeys.find(key) != predictedKeys.end())
                        continue;
                    details << AlgorithmName(test.algorithm) << ',' << test.baselineThreshold << ','
                        << CsvEscape(images[firstIndex].relativePath) << ','
                        << CsvEscape(images[secondIndex].relativePath) << ','
                        << images[firstIndex].groupId << ',' << images[secondIndex].groupId
                        << ",positive,missed_positive,,\n";
                }
            }
            Require(falsePositive <= negativePairs,
                "False-positive count exceeds the possible number of negative Copydays pairs.");
            const std::size_t falseNegative = positivePairs - truePositive;
            const std::size_t trueNegative = negativePairs - falsePositive;
            const double precision = SafeRatio(truePositive, truePositive + falsePositive);
            const double recall = SafeRatio(truePositive, positivePairs);
            const double specificity = SafeRatio(trueNegative, negativePairs);
            const double f1 = (precision + recall) == 0.0 ? 0.0 :
                2.0 * precision * recall / (precision + recall);
            summary << AlgorithmName(test.algorithm) << ',' << test.baselineThreshold << ','
                << images.size() << ',' << groupCounts.size() << ',' << positivePairs << ',' << negativePairs << ','
                << baselinePairs << ',' << truePositive << ',' << falsePositive << ',' << trueNegative << ','
                << falseNegative << ',' << precision << ',' << recall << ',' << specificity << ',' << f1 << ','
                << searched << ',' << compared << ',' << test.scanThreshold << ',' << reported << '\n';
            std::cout << "SUMMARY " << AlgorithmName(test.algorithm)
                << " TP=" << truePositive << " FP=" << falsePositive
                << " TN=" << trueNegative << " FN=" << falseNegative
                << " precision=" << precision << " recall=" << recall
                << " specificity=" << specificity << " F1=" << f1
                << " baselineThreshold=" << test.baselineThreshold
                << " scanThreshold=" << test.scanThreshold << " scanPairs=" << reported << '\n';
        }
        Require(summary.good() && details.good() && candidateScores.good(),
            "Could not finish writing Copydays result CSV files.");
        std::cout << "COPYDAYS BENCHMARK COMPLETE: images=" << images.size()
            << ", groups=" << groupCounts.size()
            << ", expectedPositivePairs=" << positivePairs
            << ", expectedNegativePairs=" << negativePairs << '\n';
        std::cout << "NOTE: summary/details retain existing regression thresholds; broad scan scores are diagnostic only.\n";
        std::cout << "NOTE: SquaredSum scan maximum is 15; other algorithm scan maxima are 50.\n";
        std::cout << "WROTE " << summaryPath.string() << '\n';
        std::cout << "WROTE " << pairDetailsPath.string() << '\n';
        std::cout << "WROTE " << candidatePairScoresPath.string() << '\n';
        return 0;
    }
}

int wmain(int argc, wchar_t* argv[])
{
    try
    {
        Require(argc == 7,
            "Usage: AntiDuplCopydaysBenchmark.exe <dll-directory> <copydays-root> <user-directory> <summary-csv> <pair-details-csv> <candidate-pair-scores-csv>");
        return Run(std::filesystem::path(argv[1]), std::filesystem::path(argv[2]),
            std::filesystem::path(argv[3]), std::filesystem::path(argv[4]),
            std::filesystem::path(argv[5]), std::filesystem::path(argv[6]));
    }
    catch (const std::exception& exception)
    {
        std::cerr << "COPYDAYS BENCHMARK FAILED: " << exception.what() << '\n';
        return 1;
    }
    catch (...)
    {
        std::cerr << "COPYDAYS BENCHMARK FAILED: unexpected non-standard exception.\n";
        return 2;
    }
}
