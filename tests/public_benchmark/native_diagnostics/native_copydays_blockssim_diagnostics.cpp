// Diagnostic-only executable. It compiles the production comparer translation
// unit into this executable so the region scores call the exact static Native
// SSIM-region routine used by TImageComparer_BlockSSIM.
#include <windows.h>
#include <algorithm>
#include <array>
#include <cctype>
#include <cmath>
#include <cstdint>
#include <filesystem>
#include <fstream>
#include <iomanip>
#include <iostream>
#include <limits>
#include <map>
#include <memory>
#include <set>
#include <sstream>
#include <stdexcept>
#include <string>
#include <utility>
#include <vector>

#include "../../../src/AntiDupl/adConfig.h"
#include "../../../src/AntiDupl/adEngine.h"
#include "../../../src/AntiDupl/adOptions.h"
#include "../../../src/AntiDupl/adDataCollector.h"
#include "../../../src/AntiDupl/adImageData.h"
#include "../../../src/AntiDupl/adImageInfo.h"
#include "../../../src/AntiDupl/adFileUtils.h"
#include "../../../src/AntiDupl/adPixelData.h"

// Deliberately include the production .cpp in this translation unit. This
// exposes its internal static region scorer without copying or reimplementing it.
// The project excludes adImageComparer.cpp from its normal source wildcard to
// avoid compiling the same translation unit twice.
#include "../../../src/AntiDupl/adImageComparer.cpp"

namespace fs = std::filesystem;

namespace ad
{
    class TNativeBlockSSIMDiagnosticAccess : public TImageComparer_BlockSSIM
    {
    public:
        explicit TNativeBlockSSIMDiagnosticAccess(TEngine *engine)
            : TImageComparer_BlockSSIM(engine)
        {
        }

        double ApplyPixelDifference(TImageDataPtr first, TImageDataPtr second, double metric)
        {
            return PixelDifference(first, second, metric);
        }

        bool ApplyNativeBlockSSIM(TImageDataPtr first, TImageDataPtr second, double *difference)
        {
            return IsDuplPair(first, second, difference);
        }
    };
}

namespace
{
    struct PairInput
    {
        std::string pairId;
        std::string imageA;
        std::string imageB;
        std::string groupA;
        std::string groupB;
        std::string splitA;
        std::string splitB;
        std::string truth;
        std::string labels;
        std::string referenceA;
        std::string referenceB;
        std::string nativeReportedDifference;
        std::string nativeThresholdScore;
        std::string nativeTransformEnum;
        std::string nativeTransformName;
        bool nativeCandidate = false;
    };

    struct ImageRecord
    {
        std::string relativePath;
        std::string groupId;
        std::string splitType;
        std::string originalReference;
        std::unique_ptr<ad::TImageData> image;
    };

    struct OrientationMetric
    {
        int transformEnum = 0;
        std::string transform;
        std::array<double, 16> blocks{};
        double weightedMean = 0.0;
        double worstBlock = 0.0;
        double aggregate = 0.0;
        double pixelDifference = 0.0;
        double finalDifference = 0.0;
        bool passesNativeThreshold50 = false;
    };

    const std::array<const char*, 8> kTransformNames = {{
        "TURN_0", "TURN_90_CCW", "TURN_180", "TURN_270_CCW",
        "MIRROR_TURN_0", "MIRROR_TURN_90_CCW",
        "MIRROR_TURN_180", "MIRROR_TURN_270_CCW"
    }};

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    void StripCarriageReturn(std::string& line)
    {
        if (!line.empty() && line.back() == '\r')
            line.pop_back();
    }

    std::vector<std::string> ParseCsvRecord(const std::string& line)
    {
        std::vector<std::string> fields;
        std::string field;
        bool quoted = false;
        for (std::size_t i = 0; i < line.size(); ++i)
        {
            const char c = line[i];
            if (c == '"')
            {
                if (quoted && i + 1 < line.size() && line[i + 1] == '"')
                {
                    field.push_back('"');
                    ++i;
                }
                else
                {
                    quoted = !quoted;
                }
            }
            else if (c == ',' && !quoted)
            {
                fields.push_back(field);
                field.clear();
            }
            else
            {
                field.push_back(c);
            }
        }
        Require(!quoted, "CSV contains an unterminated quoted field.");
        fields.push_back(field);
        return fields;
    }

    std::string CsvEscape(const std::string& value)
    {
        if (value.find_first_of(",\"\r\n") == std::string::npos)
            return value;
        std::string escaped = "\"";
        for (char c : value)
        {
            if (c == '"')
                escaped.push_back('"');
            escaped.push_back(c);
        }
        escaped.push_back('"');
        return escaped;
    }

    std::string Number(double value)
    {
        std::ostringstream stream;
        stream << std::setprecision(17) << value;
        return stream.str();
    }

    std::string LowerAscii(std::string value)
    {
        std::transform(value.begin(), value.end(), value.begin(),
            [](unsigned char c) { return static_cast<char>(std::tolower(c)); });
        return value;
    }

    std::string ImageKey(const std::string& value)
    {
        std::string normalized = value;
        std::replace(normalized.begin(), normalized.end(), '\\', '/');
        return LowerAscii(normalized);
    }

    std::map<std::string, std::size_t> ReadHeader(const std::vector<std::string>& fields)
    {
        std::map<std::string, std::size_t> index;
        for (std::size_t i = 0; i < fields.size(); ++i)
            Require(index.emplace(fields[i], i).second, "CSV header contains duplicate field: " + fields[i]);
        return index;
    }

    const std::string& Field(const std::vector<std::string>& row,
        const std::map<std::string, std::size_t>& index, const std::string& name)
    {
        const auto it = index.find(name);
        Require(it != index.end(), "Missing CSV field: " + name);
        Require(it->second < row.size(), "CSV row is missing field: " + name);
        return row[it->second];
    }

    std::vector<PairInput> ReadPairs(const fs::path& path)
    {
        std::ifstream input(path, std::ios::binary);
        Require(input.is_open(), "Could not open selected pair CSV: " + path.string());
        std::string line;
        Require(static_cast<bool>(std::getline(input, line)), "Selected pair CSV is empty.");
        StripCarriageReturn(line);
        if (line.size() >= 3 && static_cast<unsigned char>(line[0]) == 0xEF &&
            static_cast<unsigned char>(line[1]) == 0xBB && static_cast<unsigned char>(line[2]) == 0xBF)
            line.erase(0, 3);
        const auto header = ReadHeader(ParseCsvRecord(line));

        const std::array<std::string, 16> required = {{
            "pair_id", "image_a", "image_b", "group_a", "group_b", "split_a", "split_b",
            "truth", "pair_labels", "original_reference_a", "original_reference_b",
            "native_reported_difference", "native_threshold_score", "native_transform_enum",
            "native_transform_name", "native_candidate"
        }};
        for (const auto& field : required)
            Require(header.find(field) != header.end(), "Selected pair CSV missing field: " + field);

        std::vector<PairInput> pairs;
        std::set<std::string> pairIds;
        std::set<std::pair<std::string, std::string>> pairKeys;
        std::size_t nativeCandidateCount = 0;
        std::size_t nativePositiveCandidateCount = 0;
        std::size_t nativeNegativeCandidateCount = 0;
        std::size_t originalStrongCount = 0;
        std::size_t strongStrongCount = 0;
        std::size_t falsePositiveAtMaxF1Count = 0;
        std::size_t positivePairCount = 0;
        std::size_t negativePairCount = 0;
        while (std::getline(input, line))
        {
            StripCarriageReturn(line);
            if (line.empty())
                continue;
            const auto fields = ParseCsvRecord(line);
            PairInput item;
            item.pairId = Field(fields, header, "pair_id");
            item.imageA = Field(fields, header, "image_a");
            item.imageB = Field(fields, header, "image_b");
            item.groupA = Field(fields, header, "group_a");
            item.groupB = Field(fields, header, "group_b");
            item.splitA = Field(fields, header, "split_a");
            item.splitB = Field(fields, header, "split_b");
            item.truth = Field(fields, header, "truth");
            item.labels = Field(fields, header, "pair_labels");
            item.referenceA = Field(fields, header, "original_reference_a");
            item.referenceB = Field(fields, header, "original_reference_b");
            item.nativeReportedDifference = Field(fields, header, "native_reported_difference");
            item.nativeThresholdScore = Field(fields, header, "native_threshold_score");
            item.nativeTransformEnum = Field(fields, header, "native_transform_enum");
            item.nativeTransformName = Field(fields, header, "native_transform_name");
            item.nativeCandidate = Field(fields, header, "native_candidate") == "1";
            Require(!item.imageA.empty() && !item.imageB.empty() && item.imageA != item.imageB,
                "Selected pair contains an empty path or self-pair.");
            Require(item.truth == "positive" || item.truth == "negative", "Invalid truth label in pair CSV.");
            Require((item.groupA == item.groupB) == (item.truth == "positive"),
                "Truth label disagrees with source group IDs for pair " + item.pairId);
            Require(!item.splitA.empty() && !item.splitB.empty(),
                "Selected pair is missing a split type: " + item.pairId);
            Require(pairIds.insert(item.pairId).second, "Duplicate pair ID: " + item.pairId);
            std::string keyA = LowerAscii(item.imageA);
            std::string keyB = LowerAscii(item.imageB);
            std::replace(keyA.begin(), keyA.end(), '\\', '/');
            std::replace(keyB.begin(), keyB.end(), '\\', '/');
            const auto pairKey = keyA < keyB ? std::make_pair(keyA, keyB) : std::make_pair(keyB, keyA);
            Require(pairKeys.insert(pairKey).second, "Duplicate pair identity: " + item.imageA + ", " + item.imageB);
            if (item.nativeCandidate)
            {
                ++nativeCandidateCount;
                if (item.truth == "positive")
                    ++nativePositiveCandidateCount;
                else
                    ++nativeNegativeCandidateCount;
            }
            if (item.labels.find("OriginalStrong_ground_truth_positive") != std::string::npos)
                ++originalStrongCount;
            if (item.labels.find("StrongStrong_ground_truth_positive") != std::string::npos)
                ++strongStrongCount;
            if (item.labels.find("false_positive_at_maxF1") != std::string::npos)
                ++falsePositiveAtMaxF1Count;
            if (item.truth == "positive")
                ++positivePairCount;
            else
                ++negativePairCount;
            pairs.push_back(std::move(item));
        }
        Require(!input.bad(), "I/O error reading selected pair CSV.");
        Require(pairs.size() == 327, "Expected exactly 327 diagnostic pairs; got " + std::to_string(pairs.size()));
        Require(nativeCandidateCount == 36 && nativePositiveCandidateCount == 23 &&
            nativeNegativeCandidateCount == 13,
            "Expected 36 source Native candidates (23 positive / 13 negative); got total=" +
            std::to_string(nativeCandidateCount) + ", positive=" +
            std::to_string(nativePositiveCandidateCount) + ", negative=" +
            std::to_string(nativeNegativeCandidateCount));
        Require(originalStrongCount == 229,
            "Expected exactly 229 Original-Strong ground-truth pairs; got " + std::to_string(originalStrongCount));
        Require(strongStrongCount == 85,
            "Expected exactly 85 Strong-Strong ground-truth pairs; got " + std::to_string(strongStrongCount));
        Require(positivePairCount == 314 && negativePairCount == 13,
            "Expected 314 positive pairs and 13 Native-scan negative candidates; got positive=" +
            std::to_string(positivePairCount) + ", negative=" + std::to_string(negativePairCount));
        Require(falsePositiveAtMaxF1Count == 12,
            "Expected exactly 12 negative candidates below the existing maximum-F1 threshold; got " +
            std::to_string(falsePositiveAtMaxF1Count));
        return pairs;
    }

    std::unique_ptr<ad::TImageData> LoadNativeImage(const fs::path& datasetRoot,
        const std::string& relativePath, ad::TEngine& engine, ad::TDataCollector& collector)
    {
        const fs::path relative = fs::u8path(relativePath);
        Require(!relative.is_absolute() && !relative.has_root_name() && !relative.has_root_directory(),
            "Image path must be relative: " + relativePath);
        for (const auto& component : relative)
            Require(component != L"..", "Image path escapes the Copydays root: " + relativePath);
        const fs::path fullPath = (datasetRoot / relative).lexically_normal();
        Require(fs::is_regular_file(fullPath), "Copydays image does not exist: " + fullPath.string());

        ad::TImageInfo info(fullPath.wstring());
        Require(info.size > 0, "Could not read image file metadata: " + fullPath.string());
        const std::size_t side = static_cast<std::size_t>(engine.Options()->advanced.reducedImageSize);
        auto image = std::make_unique<ad::TImageData>(info, side);
        image->hGlobal = ad::LoadFileToMemory(image->path.Original().c_str(), &image->hGlobalSize);
        Require(image->hGlobal != NULL && image->hGlobalSize > 0,
            "Native file-to-memory load failed: " + fullPath.string());

        // This is the production collector: decoder selection, grayscale SIMD,
        // area resize, three 2x reductions, and final native 32x32 reduction.
        collector.Fill(image.get());
        Require(image->type != AD_IMAGE_NONE && image->data != NULL && image->data->filled,
            "Native TDataCollector did not produce pixel data: " + fullPath.string());
        Require(image->data->side == 32,
            "Native diagnostic expected the benchmark's 32x32 thumbnail; got " +
            std::to_string(image->data->side) + " for " + fullPath.string());
        return image;
    }

    OrientationMetric MeasureOrientation(ad::TImageData& first,
        ad::TImageData& transformedSecond, int transformEnum,
        ad::TNativeBlockSSIMDiagnosticAccess& comparer)
    {
        const int side = static_cast<int>(first.data->side);
        Require(side == 32 && transformedSecond.data->side == first.data->side,
            "BlockSSIM diagnostic requires matching native 32x32 thumbnails.");

        OrientationMetric result;
        result.transformEnum = transformEnum;
        result.transform = kTransformNames[static_cast<std::size_t>(transformEnum)];
        double weighted = 0.0;
        double totalArea = 0.0;
        double worst = 0.0;
        std::size_t blockIndex = 0;

        for (int by = 0; by < 4; ++by)
        {
            const int top = side * by / 4;
            const int bottom = side * (by + 1) / 4;
            for (int bx = 0; bx < 4; ++bx)
            {
                const int left = side * bx / 4;
                const int right = side * (bx + 1) / 4;
                const int width = right - left;
                const int height = bottom - top;
                const double area = static_cast<double>(width) * height;
                const double score = ad::CalculateSsimRegionDifference(
                    &first, &transformedSecond, left, top, width, height);
                result.blocks[blockIndex++] = score;
                weighted += score * area;
                totalArea += area;
                worst = (std::max)(worst, score);
            }
        }

        Require(blockIndex == 16 && totalArea == 1024.0, "Unexpected native 4x4 block geometry.");
        result.weightedMean = weighted / totalArea;
        result.worstBlock = worst;
        result.aggregate = 0.8 * result.weightedMean + 0.2 * result.worstBlock;

        // Cross-check the hand-collected 16 values against the exact production
        // aggregate helper. They must agree to floating-point round-off only.
        const double productionAggregate = ad::CalculateBlockSsimDifference(
            &first, &transformedSecond, 0, 0, side, side);
        Require(std::abs(result.aggregate - productionAggregate) <= 1e-10,
            "16-region aggregation does not match the production BlockSSIM function.");

        result.pixelDifference = comparer.ApplyPixelDifference(&first, &transformedSecond, productionAggregate);
        result.finalDifference = result.pixelDifference;
        if (first.crc32c != transformedSecond.crc32c)
            result.finalDifference += ad::ADDITIONAL_DIFFERENCE_FOR_DIFFERENT_CRC32;

        // Also execute the complete production BlockSSIM IsDuplPair path at
        // the same broad-scan threshold (50). This independently checks the
        // native threshold gate and CRC-adjusted reported score.
        double nativeReported = 0.0;
        result.passesNativeThreshold50 = comparer.ApplyNativeBlockSSIM(
            &first, &transformedSecond, &nativeReported);
        if (result.passesNativeThreshold50)
        {
            Require(std::abs(nativeReported - result.finalDifference) <= 1e-10,
                "Native IsDuplPair score disagrees with the region diagnostic score.");
        }
        else
        {
            Require(result.pixelDifference > 50.0,
                "Native BlockSSIM rejected a pair that did not exceed the broad-scan threshold; check diagnostic controls.");
        }
        return result;
    }

    std::vector<OrientationMetric> MeasureAllOrientations(ad::TImageData& first,
        ad::TImageData& second, ad::TNativeBlockSSIMDiagnosticAccess& comparer)
    {
        ad::TImageData transformed(second);
        std::vector<OrientationMetric> result;
        result.reserve(8);
        result.push_back(MeasureOrientation(first, transformed, 0, comparer));
        for (int transform = 1; transform < 8; ++transform)
        {
            // Keep the exact same sequential Turn/Mirror order used by
            // TImageComparer::Accept, rather than rebuilding orientations with
            // a separate image-processing library.
            transformed.Turn(NULL);
            if (transform == 4)
                transformed.Mirror(NULL);
            result.push_back(MeasureOrientation(first, transformed, transform, comparer));
        }
        return result;
    }

    void WriteRegions(const fs::path& path, const std::vector<PairInput>& pairs,
        const std::map<std::string, std::vector<OrientationMetric>>& metricsByPair)
    {
        std::ofstream out(path, std::ios::binary | std::ios::trunc);
        Require(out.is_open(), "Could not create native region CSV: " + path.string());
        out << "pair_id,image_a,image_b,group_a,group_b,split_a,split_b,truth,pair_labels,"
               "transform_enum,transform,weighted_mean,worst_block,blockssim_aggregate,"
               "pixel_difference,final_difference,would_pass_native_threshold50,native_reported_difference,native_transform_enum";
        for (int i = 0; i < 16; ++i)
            out << ",block_" << std::setw(2) << std::setfill('0') << i;
        out << '\n';

        for (const PairInput& pair : pairs)
        {
            const auto& metrics = metricsByPair.at(pair.pairId);
            for (const auto& metric : metrics)
            {
                out << CsvEscape(pair.pairId) << ',' << CsvEscape(pair.imageA) << ',' << CsvEscape(pair.imageB) << ','
                    << CsvEscape(pair.groupA) << ',' << CsvEscape(pair.groupB) << ','
                    << CsvEscape(pair.splitA) << ',' << CsvEscape(pair.splitB) << ','
                    << pair.truth << ',' << CsvEscape(pair.labels) << ','
                    << metric.transformEnum << ',' << metric.transform << ','
                    << Number(metric.weightedMean) << ',' << Number(metric.worstBlock) << ','
                    << Number(metric.aggregate) << ',' << Number(metric.pixelDifference) << ','
                    << Number(metric.finalDifference) << ','
                    << (metric.passesNativeThreshold50 ? "1" : "0") << ','
                    << pair.nativeReportedDifference << ',' << pair.nativeTransformEnum;
                for (double value : metric.blocks)
                    out << ',' << Number(value);
                out << '\n';
            }
        }
        Require(static_cast<bool>(out), "Failed while writing native region CSV.");
    }

    void WriteSummary(const fs::path& path, const std::vector<PairInput>& pairs,
        const std::map<std::string, std::vector<OrientationMetric>>& metricsByPair)
    {
        std::ofstream out(path, std::ios::binary | std::ios::trunc);
        Require(out.is_open(), "Could not create native pair summary CSV: " + path.string());
        out << "pair_id,image_a,image_b,group_a,group_b,split_a,split_b,truth,pair_labels,"
               "original_reference_a,original_reference_b,native_candidate,native_reported_difference,"
               "native_threshold_score,native_transform_enum,native_transform_name,best_transform_enum,"
               "best_transform,best_blockssim_aggregate,best_final_difference,best_passes_threshold50,"
               "passing_orientation_count,second_transform_enum,second_transform,second_final_difference,"
               "best_second_margin,native_score_abs_delta\n";
        for (const PairInput& pair : pairs)
        {
            auto ranked = metricsByPair.at(pair.pairId);
            std::sort(ranked.begin(), ranked.end(), [](const OrientationMetric& a, const OrientationMetric& b)
            {
                if (a.finalDifference != b.finalDifference)
                    return a.finalDifference < b.finalDifference;
                return a.transformEnum < b.transformEnum;
            });
            const auto& best = ranked[0];
            const auto& second = ranked[1];
            const std::size_t passingOrientations = static_cast<std::size_t>(std::count_if(
                ranked.begin(), ranked.end(), [](const OrientationMetric& metric)
                {
                    return metric.passesNativeThreshold50;
                }));
            if (pair.nativeCandidate)
                Require(passingOrientations > 0,
                    "A pair returned by the source Native scan does not pass IsDuplPair at threshold 50: " + pair.pairId);
            std::string nativeDelta;
            if (pair.nativeCandidate && !pair.nativeReportedDifference.empty())
            {
                const double native = std::stod(pair.nativeReportedDifference);
                double delta = std::numeric_limits<double>::max();
                for (const auto& metric : ranked)
                    delta = (std::min)(delta, std::abs(metric.finalDifference - native));
                nativeDelta = Number(delta);
            }

            out << CsvEscape(pair.pairId) << ',' << CsvEscape(pair.imageA) << ',' << CsvEscape(pair.imageB) << ','
                << CsvEscape(pair.groupA) << ',' << CsvEscape(pair.groupB) << ','
                << CsvEscape(pair.splitA) << ',' << CsvEscape(pair.splitB) << ','
                << pair.truth << ',' << CsvEscape(pair.labels) << ','
                << CsvEscape(pair.referenceA) << ',' << CsvEscape(pair.referenceB) << ','
                << (pair.nativeCandidate ? "1" : "0") << ','
                << pair.nativeReportedDifference << ',' << pair.nativeThresholdScore << ','
                << pair.nativeTransformEnum << ',' << pair.nativeTransformName << ','
                << best.transformEnum << ',' << best.transform << ','
                << Number(best.aggregate) << ',' << Number(best.finalDifference) << ','
                << (best.passesNativeThreshold50 ? "1" : "0") << ',' << passingOrientations << ','
                << second.transformEnum << ',' << second.transform << ','
                << Number(second.finalDifference) << ','
                << Number(second.finalDifference - best.finalDifference) << ','
                << nativeDelta << '\n';
        }
        Require(static_cast<bool>(out), "Failed while writing native pair summary CSV.");
    }

    void WriteImageIndex(const fs::path& path, const std::map<std::string, std::unique_ptr<ImageRecord>>& images)
    {
        std::ofstream out(path, std::ios::binary | std::ios::trunc);
        Require(out.is_open(), "Could not create native image index CSV: " + path.string());
        out << "relative_path,group_id,split_type,original_reference_path,width,height,image_format,"
               "native_thumbnail_side,native_pixel_hash,file_crc32c\n";
        for (const auto& item : images)
        {
            const ImageRecord& record = *item.second;
            const ad::TImageData& image = *record.image;
            out << CsvEscape(record.relativePath) << ',' << CsvEscape(record.groupId) << ','
                << CsvEscape(record.splitType) << ',' << CsvEscape(record.originalReference) << ','
                << image.width << ',' << image.height << ',' << static_cast<int>(image.type) << ','
                << image.data->side << ',' << image.data->pixelHash << ',' << image.crc32c << '\n';
        }
        Require(static_cast<bool>(out), "Failed while writing native image index CSV.");
    }

    void WriteValidation(const fs::path& path, const std::vector<PairInput>& pairs,
        const std::map<std::string, std::vector<OrientationMetric>>& metricsByPair,
        std::size_t imageCount, std::size_t rowCount, std::size_t reducedSide)
    {
        std::vector<double> deltas;
        std::size_t nativeCandidatesPassing = 0;
        std::size_t nativePositiveCandidates = 0;
        std::size_t nativeNegativeCandidates = 0;
        std::size_t originalStrongPairs = 0;
        std::size_t originalStrongPairsPassing = 0;
        std::size_t originalStrongPairsNotPassing = 0;
        std::size_t strongStrongPairs = 0;
        std::size_t strongStrongPairsPassing = 0;
        std::size_t strongStrongPairsNotPassing = 0;
        std::size_t positivePairs = 0;
        std::size_t positivePairsPassing = 0;
        std::size_t positivePairsNotPassing = 0;
        std::size_t negativePairs = 0;
        std::size_t negativePairsPassing = 0;
        std::size_t negativePairsNotPassing = 0;
        std::size_t falsePositiveAtMaxF1Pairs = 0;
        std::size_t falsePositiveAtMaxF1PairsPassing = 0;
        for (const PairInput& pair : pairs)
        {
            const auto& metrics = metricsByPair.at(pair.pairId);
            const bool anyPass = std::any_of(metrics.begin(), metrics.end(),
                [](const OrientationMetric& metric) { return metric.passesNativeThreshold50; });
            if (pair.nativeCandidate)
            {
                if (anyPass)
                    ++nativeCandidatesPassing;
                if (pair.truth == "positive")
                    ++nativePositiveCandidates;
                else
                    ++nativeNegativeCandidates;
            }
            if (pair.truth == "positive")
            {
                ++positivePairs;
                if (anyPass)
                    ++positivePairsPassing;
                else
                    ++positivePairsNotPassing;
            }
            else
            {
                ++negativePairs;
                if (anyPass)
                    ++negativePairsPassing;
                else
                    ++negativePairsNotPassing;
            }
            if (pair.labels.find("OriginalStrong_ground_truth_positive") != std::string::npos)
            {
                ++originalStrongPairs;
                if (anyPass)
                    ++originalStrongPairsPassing;
                else
                    ++originalStrongPairsNotPassing;
            }
            if (pair.labels.find("StrongStrong_ground_truth_positive") != std::string::npos)
            {
                ++strongStrongPairs;
                if (anyPass)
                    ++strongStrongPairsPassing;
                else
                    ++strongStrongPairsNotPassing;
            }
            if (pair.labels.find("false_positive_at_maxF1") != std::string::npos)
            {
                ++falsePositiveAtMaxF1Pairs;
                if (anyPass)
                    ++falsePositiveAtMaxF1PairsPassing;
            }
            if (!pair.nativeCandidate || pair.nativeReportedDifference.empty())
                continue;
            const double native = std::stod(pair.nativeReportedDifference);
            double delta = std::numeric_limits<double>::max();
            for (const auto& metric : metrics)
                delta = (std::min)(delta, std::abs(metric.finalDifference - native));
            deltas.push_back(delta);
        }
        std::sort(deltas.begin(), deltas.end());
        double mean = 0.0;
        for (double delta : deltas)
            mean += delta;
        if (!deltas.empty())
            mean /= static_cast<double>(deltas.size());
        const double p95 = deltas.empty() ? 0.0 : deltas[static_cast<std::size_t>(std::ceil(0.95 * deltas.size()) - 1)];
        const double maximum = deltas.empty() ? 0.0 : deltas.back();
        const std::size_t exact = static_cast<std::size_t>(std::count_if(deltas.begin(), deltas.end(),
            [](double value) { return value <= 1e-8; }));

        std::ofstream out(path, std::ios::binary | std::ios::trunc);
        Require(out.is_open(), "Could not create native validation CSV: " + path.string());
        out << "metric,value,interpretation\n";
        out << "manifest_selected_image_count," << imageCount << ",Unique images actually decoded by native TDataCollector.\n";
        out << "diagnostic_pair_count," << pairs.size() << ",Union of all 314 same-source positive pairs and all 13 negative Native scan candidates.\n";
        out << "native_orientation_rows," << rowCount << ",Eight sequential native transform orientations for each pair.\n";
        out << "thumbnail_side," << reducedSide << ",Read directly from TPixelData::main after production collection.\n";
        out << "native_calibration_pair_count," << deltas.size() << ",Pairs returned by the original Native BlockSSIM broad scan.\n";
        out << "native_candidates_with_any_threshold50_pass," << nativeCandidatesPassing << ",All source candidates should pass at least one of the eight IsDuplPair directions.\n";
        out << "native_positive_candidate_count," << nativePositiveCandidates << ",Positive pairs present in the original Native broad-scan result.\n";
        out << "native_negative_candidate_count," << nativeNegativeCandidates << ",Negative pairs present in the original Native broad-scan result.\n";
        out << "positive_pair_count," << positivePairs << ",All same-source Original-Strong and Strong-Strong ground-truth positive pairs.\n";
        out << "positive_pairs_with_any_threshold50_pass," << positivePairsPassing << ",At least one of eight orientations passes the complete Native IsDuplPair threshold gate.\n";
        out << "positive_pairs_without_threshold50_pass," << positivePairsNotPassing << ",No orientation passes the complete Native IsDuplPair threshold gate.\n";
        out << "originalstrong_positive_pair_count," << originalStrongPairs << ",All same-source Original reference versus Strong pairs, including those absent from the broad Native scan.\n";
        out << "originalstrong_pairs_with_any_threshold50_pass," << originalStrongPairsPassing << ",At least one orientation passes the complete Native IsDuplPair threshold gate.\n";
        out << "originalstrong_pairs_without_threshold50_pass," << originalStrongPairsNotPassing << ",No orientation passes the complete Native IsDuplPair threshold gate.\n";
        out << "strongstrong_positive_pair_count," << strongStrongPairs << ",Same-source Strong versus Strong ground-truth pairs.\n";
        out << "strongstrong_pairs_with_any_threshold50_pass," << strongStrongPairsPassing << ",At least one orientation passes the complete Native IsDuplPair threshold gate.\n";
        out << "strongstrong_pairs_without_threshold50_pass," << strongStrongPairsNotPassing << ",No orientation passes the complete Native IsDuplPair threshold gate.\n";
        out << "negative_native_candidate_pair_count," << negativePairs << ",Only negative pairs returned by the existing threshold-50 Native scan are included; this is not a full negative population.\n";
        out << "negative_native_candidates_with_any_threshold50_pass," << negativePairsPassing << ",Expected to match the negative Native candidate count because these were returned by the source scan.\n";
        out << "negative_native_candidates_without_threshold50_pass," << negativePairsNotPassing << ",A nonzero value indicates a source/native diagnostic mismatch.\n";
        out << "false_positive_at_maxF1_pair_count," << falsePositiveAtMaxF1Pairs << ",Negative Native candidates below the existing maximum-F1 operating-point threshold.\n";
        out << "false_positive_at_maxF1_with_any_threshold50_pass," << falsePositiveAtMaxF1PairsPassing << ",Native threshold-50 pass count among maximum-F1 false positives.\n";
        out << "native_calibration_delta_within_1e-8," << exact << ",Count whose minimum native final score matches reported_difference within 1e-8.\n";
        out << "native_calibration_mean_abs_delta," << Number(mean) << ",Minimum absolute difference across eight directions versus original Native reported_difference.\n";
        out << "native_calibration_p95_abs_delta," << Number(p95) << ",95th percentile of the direction-invariant Native score delta.\n";
        out << "native_calibration_max_abs_delta," << Number(maximum) << ",Maximum direction-invariant Native score delta.\n";
        out << "production_aggregate_crosscheck," << "passed" << ",Per-block sum was checked against CalculateBlockSsimDifference for every orientation.\n";
        out << "image_retention," << "none" << ",Only numeric CSV data was written; no image pixels or previews are included.\n";
        Require(static_cast<bool>(out), "Failed while writing native validation CSV.");
    }

    int Run(const fs::path& datasetRoot, const fs::path& pairCsv,
        const fs::path& userRoot, const fs::path& outputRoot)
    {
        fs::create_directories(userRoot);
        fs::create_directories(outputRoot);
        const std::vector<PairInput> pairs = ReadPairs(pairCsv);

        ad::TEngine engine(userRoot.wstring());
        ad::TOptions* options = engine.Options();
        options->compare.checkOnEquality = TRUE;
        options->compare.transformedImage = TRUE;
        options->compare.shiftedImage = FALSE;
        options->compare.sizeControl = FALSE;
        options->compare.typeControl = FALSE;
        options->compare.ratioControl = FALSE;
        options->compare.thresholdDifference = 50.0;
        options->compare.compareInsideOneFolder = TRUE;
        options->compare.compareInsideOneSearchPath = TRUE;
        options->compare.algorithmComparing = AD_COMPARING_BLOCK_SSIM;
        options->compare.skipHardlinks = FALSE;
        options->compare.compareSameFileName = FALSE;
        options->advanced.reducedImageSize = 32;
        options->advanced.ignoreFrameWidth = 0;
        options->defect.checkOnDefect = FALSE;
        options->defect.checkOnBlockiness = FALSE;
        options->defect.checkOnBlurring = FALSE;
        options->Validate();
        Require(options->advanced.reducedImageSize == 32 && options->GetIgnoreWidthFrame() == 0 &&
            options->compare.algorithmComparing == AD_COMPARING_BLOCK_SSIM &&
            options->compare.thresholdDifference == 50.0 &&
            options->compare.ratioControl == FALSE && options->compare.sizeControl == FALSE &&
            options->compare.typeControl == FALSE,
            "Native diagnostic options do not match the 32x32 BlockSSIM broad-scan setup.");

        ad::TDataCollector collector(&engine);
        ad::TNativeBlockSSIMDiagnosticAccess comparer(&engine);

        std::map<std::string, std::unique_ptr<ImageRecord>> images;
        for (const PairInput& pair : pairs)
        {
            const std::array<std::pair<std::string, std::string>, 2> sides = {{
                std::make_pair(pair.imageA, pair.groupA),
                std::make_pair(pair.imageB, pair.groupB)
            }};
            for (const auto& side : sides)
            {
                const std::string k = ImageKey(side.first);
                auto it = images.find(k);
                if (it == images.end())
                {
                    auto record = std::make_unique<ImageRecord>();
                    record->relativePath = side.first;
                    record->groupId = side.second;
                    record->splitType.clear();
                    record->image = LoadNativeImage(datasetRoot, side.first, engine, collector);
                    it = images.emplace(k, std::move(record)).first;
                }
                else
                {
                    Require(it->second->groupId == side.second,
                        "The selected pair CSV assigns one image path to multiple source groups.");
                }
            }
        }

        // Restore split/reference metadata from the pair rows after unique image loading.
        for (const PairInput& pair : pairs)
        {
            const auto a = images.find(ImageKey(pair.imageA));
            const auto b = images.find(ImageKey(pair.imageB));
            Require(a != images.end() && b != images.end(), "Internal image cache is incomplete.");
            if (a->second->splitType.empty())
            {
                a->second->splitType = pair.splitA;
                a->second->originalReference = pair.referenceA;
            }
            else
            {
                Require(a->second->splitType == pair.splitA, "Conflicting split type for image " + pair.imageA);
                Require(a->second->originalReference == pair.referenceA,
                    "Conflicting Original reference path for image " + pair.imageA);
            }
            if (b->second->splitType.empty())
            {
                b->second->splitType = pair.splitB;
                b->second->originalReference = pair.referenceB;
            }
            else
            {
                Require(b->second->splitType == pair.splitB, "Conflicting split type for image " + pair.imageB);
                Require(b->second->originalReference == pair.referenceB,
                    "Conflicting Original reference path for image " + pair.imageB);
            }
        }

        std::map<std::string, std::vector<OrientationMetric>> metricsByPair;
        std::size_t rowCount = 0;
        for (const PairInput& pair : pairs)
        {
            ad::TImageData& first = *images.at(ImageKey(pair.imageA))->image;
            ad::TImageData& second = *images.at(ImageKey(pair.imageB))->image;
            auto metrics = MeasureAllOrientations(first, second, comparer);
            Require(metrics.size() == 8, "Native transform sweep did not produce eight orientations.");
            rowCount += metrics.size();
            metricsByPair.emplace(pair.pairId, std::move(metrics));
        }

        WriteRegions(outputRoot / L"copydays_blockssim_native_regions.csv", pairs, metricsByPair);
        WriteSummary(outputRoot / L"copydays_blockssim_native_pair_summary.csv", pairs, metricsByPair);
        WriteImageIndex(outputRoot / L"copydays_blockssim_native_image_index.csv", images);
        WriteValidation(outputRoot / L"copydays_blockssim_native_validation.csv",
            pairs, metricsByPair, images.size(), rowCount,
            static_cast<std::size_t>(options->advanced.reducedImageSize));

        std::ofstream readme(outputRoot / L"README_Native_BlockSSIM_Diagnostics.txt", std::ios::binary | std::ios::trunc);
        Require(readme.is_open(), "Could not create Native diagnostic README.");
        readme << "AntiDupl Native Copydays BlockSSIM diagnostics\n\n"
            << "Pairs: " << pairs.size() << "\n"
            << "Unique images decoded by production TDataCollector: " << images.size() << "\n"
            << "Orientation rows: " << rowCount << "\n"
            << "Source Native candidate pairs: 36 (23 positive, 13 negative)\n"
            << "Original-Strong positive pairs: 229\n"
            << "Strong-Strong positive pairs: 85\n"
            << "Total positive pairs: 314\n"
            << "Negative pairs included: 13 (all returned by the existing Native scan; not a full negative population)\n"
            << "Unique diagnostic pairs: 327\n"
            << "Expected orientation rows: 2616\n"
            << "Expected block scores: 41856\n"
            << "Native broad-scan threshold: 50\n"
            << "Native reduced thumbnail: 32x32 grayscale (TPixelData::main)\n"
            << "Each region score calls CalculateSsimRegionDifference from the production adImageComparer.cpp.\n"
            << "The aggregate is cross-checked against the production CalculateBlockSsimDifference helper.\n"
            << "Each orientation also executes the production TImageComparer_BlockSSIM::IsDuplPair threshold-50 path.\n"
            << "Rotations and mirror transforms use TImageData::Turn and TImageData::Mirror in TImageComparer::Accept order.\n\n"
            << "No Copydays image, thumbnail pixel array, contact sheet, or preview is written to this output directory.\n"
            << "The workflow removes downloaded and extracted source images before artifact upload.\n\n"
            << "Important: these are native scores for the 32x32 grayscale BlockSSIM path, with a diagnostic pass/fail flag at the existing broad-scan threshold 50. They do not change production thresholds, algorithms, or orientation decisions.\n";
        readme.close();

        std::cout << "NATIVE COPYDAYS BLOCKSSIM DIAGNOSTICS COMPLETE\n"
            << "diagnostic_pairs=" << pairs.size() << '\n'
            << "unique_images=" << images.size() << '\n'
            << "orientation_rows=" << rowCount << '\n'
            << "block_scores=" << rowCount * 16u << '\n'
            << "native_thumbnail_side=" << options->advanced.reducedImageSize << '\n'
            << "output_root=" << outputRoot.string() << '\n';
        return 0;
    }
}

int wmain(int argc, wchar_t** argv)
{
    if (argc != 5)
    {
        std::wcerr << L"Usage: AntiDuplCopydaysNativeDiagnostics.exe <CopydaysRoot> <SelectedPairs.csv> <UserRoot> <OutputRoot>\n";
        return 2;
    }
    try
    {
        return Run(fs::path(argv[1]), fs::path(argv[2]), fs::path(argv[3]), fs::path(argv[4]));
    }
    catch (const std::exception& error)
    {
        std::cerr << "ERROR: " << error.what() << '\n';
        return 1;
    }
}
