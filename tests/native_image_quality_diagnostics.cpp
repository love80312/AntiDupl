#define NOMINMAX

#include <Windows.h>

#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <limits>
#include <map>
#include <stdexcept>
#include <string>
#include <utility>
#include <vector>

#include "AntiDupl.h"
#include "adBlockinessMetrics.h"

namespace
{
    using CreateWFunction = adEngineHandle(__cdecl*)(const adCharW*);
    using ReleaseFunction = adError(__cdecl*)(adEngineHandle);
    using DiagnosticsFunction = adError(__cdecl*)(
        adEngineHandle, const adCharW*, double*, double*, double*,
        double*, double*, double*, double*, double*, double*);

    constexpr double kBlurCandidateThreshold = 4.0;

    struct Api
    {
        HMODULE module = nullptr;
        CreateWFunction createW = nullptr;
        ReleaseFunction release = nullptr;
        DiagnosticsFunction diagnostics = nullptr;

        explicit Api(const std::filesystem::path& dllDirectory)
        {
            const std::filesystem::path dllPath = dllDirectory / L"AntiDupl.dll";
            if (!std::filesystem::is_regular_file(dllPath))
                throw std::runtime_error("AntiDupl.dll was not found: " + dllPath.string());
            if (!SetDllDirectoryW(dllDirectory.c_str()))
                throw std::runtime_error("SetDllDirectoryW failed; Win32 error=" + std::to_string(GetLastError()));
            module = LoadLibraryW(dllPath.c_str());
            if (module == nullptr)
                throw std::runtime_error("LoadLibraryW failed; Win32 error=" + std::to_string(GetLastError()));

            try
            {
                createW = Resolve<CreateWFunction>("adCreateW");
                release = Resolve<ReleaseFunction>("adRelease");
                diagnostics = Resolve<DiagnosticsFunction>("adLoadImageQualityDiagnosticsW");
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
        adEngineHandle handle = nullptr;

        EngineGuard(Api& apiValue, const std::filesystem::path& userDirectory)
            : api(apiValue)
        {
            std::error_code error;
            std::filesystem::create_directories(userDirectory, error);
            if (error)
                throw std::runtime_error("Could not create engine user directory: " + error.message());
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

    struct DatasetRow
    {
        std::string caseId;
        std::string category;
        std::string relativeFile;
        std::string format;
        std::string blurTruth;
        std::string blockinessTruth;
        std::string containerTruth;
        std::string transformation;
        std::string strength;
        std::string source;
    };

    struct Observation
    {
        DatasetRow row;
        adError status = AD_ERROR_UNKNOWN;
        double spatialBlur = 0.0;
        double spatialBlurStrongestTile = 0.0;
        double spatialBlurMedianTile = 0.0;
        double phase4Horizontal = 0.0;
        double phase4Vertical = 0.0;
        double phase8Horizontal = 0.0;
        double phase8Vertical = 0.0;
        double phase16Horizontal = 0.0;
        double phase16Vertical = 0.0;
        double elapsedMs = 0.0;
    };

    struct ConfusionMatrix
    {
        std::size_t truePositive = 0;
        std::size_t falsePositive = 0;
        std::size_t trueNegative = 0;
        std::size_t falseNegative = 0;
        std::size_t observed = 0;

        void Add(const std::string& truth, bool predicted)
        {
            if (truth == "positive")
            {
                if (predicted) ++truePositive;
                else ++falseNegative;
            }
            else if (truth == "negative")
            {
                if (predicted) ++falsePositive;
                else ++trueNegative;
            }
            else
            {
                ++observed;
            }
        }

        double Recall() const
        {
            const std::size_t denominator = truePositive + falseNegative;
            return denominator == 0 ? 0.0 : static_cast<double>(truePositive) / denominator;
        }

        double Specificity() const
        {
            const std::size_t denominator = trueNegative + falsePositive;
            return denominator == 0 ? 0.0 : static_cast<double>(trueNegative) / denominator;
        }
    };

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    void VerifyAdjacentPhaseMetricArithmetic()
    {
        std::vector<std::uint32_t> uniform(512u, 100u);
        Require(ad::detail::ComputeAdjacentPhaseBlockinessScore(uniform, 4u) == 0.0 &&
            ad::detail::ComputeAdjacentPhaseBlockinessScore(uniform, 8u) == 0.0 &&
            ad::detail::ComputeAdjacentPhaseBlockinessScore(uniform, 16u) == 0.0,
            "Adjacent-phase metric must return zero for uniform phase energy.");
        Require(ad::detail::ComputeAdjacentPhaseBlockinessScore(uniform, 3u) == 0.0 &&
            ad::detail::ComputeAdjacentPhaseBlockinessScore(
                uniform, (std::numeric_limits<std::size_t>::max)()) == 0.0,
            "Adjacent-phase metric must reject unsupported or overflow-sized periods.");

        std::vector<std::uint32_t> periodic(512u, 10u);
        for (std::size_t index = 0; index < periodic.size(); ++index)
        {
            if ((index % 8u) == 0u)
                periodic[index] = 1000u;
        }
        const double periodicScore = ad::detail::ComputeAdjacentPhaseBlockinessScore(periodic, 8u);
        Require(std::isfinite(periodicScore) && periodicScore > 50.0,
            "Adjacent-phase metric failed its controlled 8-pixel periodic stimulus.");

        std::vector<std::uint32_t> maximum(32768u,
            (std::numeric_limits<std::uint32_t>::max)());
        const double overflowScore = ad::detail::ComputeAdjacentPhaseBlockinessScore(maximum, 16u);
        Require(std::isfinite(overflowScore) && overflowScore == 0.0,
            "Adjacent-phase metric overflowed on maximum 32-bit edge sums.");
    }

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
        Require(!quoted, "The image-quality manifest contains an unterminated CSV quote.");
        fields.push_back(field);
        return fields;
    }

    std::vector<DatasetRow> ReadValidManifestRows(const std::filesystem::path& datasetRoot)
    {
        const std::filesystem::path manifestPath = datasetRoot / L"manifest.csv";
        std::ifstream input(manifestPath, std::ios::binary);
        Require(input.is_open(), "Could not open image-quality manifest: " + manifestPath.string());

        std::string line;
        Require(static_cast<bool>(std::getline(input, line)), "The image-quality manifest is empty.");
        if (line.size() >= 3u && static_cast<unsigned char>(line[0]) == 0xEFu &&
            static_cast<unsigned char>(line[1]) == 0xBBu && static_cast<unsigned char>(line[2]) == 0xBFu)
            line.erase(0, 3);

        const std::vector<std::string> header = ParseCsvRecord(line);
        Require(header.size() == 11u && header[0] == "case_id" && header[2] == "filename" &&
            header[4] == "blur_truth" && header[5] == "blockiness_truth" &&
            header[6] == "container_truth", "Unexpected image-quality manifest schema.");

        std::vector<DatasetRow> rows;
        std::map<std::string, bool> uniqueIds;
        while (std::getline(input, line))
        {
            if (!line.empty() && line.back() == '\r')
                line.pop_back();
            if (line.empty())
                continue;

            const std::vector<std::string> fields = ParseCsvRecord(line);
            Require(fields.size() == 11u, "An image-quality manifest row does not contain 11 columns.");
            DatasetRow row;
            row.caseId = fields[0];
            row.category = fields[1];
            row.relativeFile = fields[2];
            row.format = fields[3];
            row.blurTruth = fields[4];
            row.blockinessTruth = fields[5];
            row.containerTruth = fields[6];
            row.transformation = fields[8];
            row.strength = fields[9];
            row.source = fields[10];

            Require(!row.caseId.empty() && !row.relativeFile.empty(), "Manifest case ID and filename must not be empty.");
            Require(uniqueIds.insert(std::make_pair(row.caseId, true)).second,
                "Duplicate image-quality case ID: " + row.caseId);
            const std::filesystem::path relative(row.relativeFile);
            Require(!relative.is_absolute(), "Manifest paths must be relative: " + row.relativeFile);
            for (const auto& part : relative)
                Require(part != L"..", "Manifest path escapes the dataset directory: " + row.relativeFile);
            Require(row.blurTruth == "positive" || row.blurTruth == "negative" || row.blurTruth == "observe",
                "Unknown blur truth value in case " + row.caseId);
            Require(row.blockinessTruth == "positive" || row.blockinessTruth == "negative" || row.blockinessTruth == "observe",
                "Unknown blockiness truth value in case " + row.caseId);
            Require(row.containerTruth == "valid" || row.containerTruth == "invalid" || row.containerTruth == "observe",
                "Unknown container truth value in case " + row.caseId);

            if (row.containerTruth == "valid")
                rows.push_back(row);
        }
        Require(!input.bad(), "An I/O error occurred while reading the image-quality manifest.");
        Require(!rows.empty(), "The image-quality manifest has no valid-container fixtures.");
        return rows;
    }

    Observation InspectFixture(Api& api, adEngineHandle engine,
        const std::filesystem::path& datasetRoot, const DatasetRow& row)
    {
        Observation observation;
        observation.row = row;
        const std::filesystem::path filePath = datasetRoot / std::filesystem::path(row.relativeFile);
        Require(std::filesystem::is_regular_file(filePath), "Manifest fixture does not exist: " + filePath.string());

        const auto started = std::chrono::steady_clock::now();
        observation.status = api.diagnostics(engine, filePath.c_str(),
            &observation.spatialBlur, &observation.spatialBlurStrongestTile,
            &observation.spatialBlurMedianTile,
            &observation.phase4Horizontal, &observation.phase4Vertical,
            &observation.phase8Horizontal, &observation.phase8Vertical,
            &observation.phase16Horizontal, &observation.phase16Vertical);
        const auto finished = std::chrono::steady_clock::now();
        observation.elapsedMs = std::chrono::duration<double, std::milli>(finished - started).count();

        Require(observation.status == AD_OK,
            "Experimental diagnostics failed for valid fixture " + row.caseId +
            ", error=" + std::to_string(static_cast<int>(observation.status)));
        Require(std::isfinite(observation.spatialBlur) && observation.spatialBlur >= 0.0,
            "Spatial blur candidate returned an invalid score: " + row.caseId);
        const double phaseScores[] = {
            observation.phase4Horizontal, observation.phase4Vertical,
            observation.phase8Horizontal, observation.phase8Vertical,
            observation.phase16Horizontal, observation.phase16Vertical
        };
        for (double score : phaseScores)
            Require(std::isfinite(score) && score >= 0.0,
                "Adjacent-phase blockiness returned an invalid score: " + row.caseId);
        Require(std::isfinite(observation.spatialBlurStrongestTile) && observation.spatialBlurStrongestTile >= 0.0 &&
            std::isfinite(observation.spatialBlurMedianTile) && observation.spatialBlurMedianTile >= 0.0,
            "Spatial blur regional scores are invalid: " + row.caseId);
        Require(std::isfinite(observation.elapsedMs) && observation.elapsedMs >= 0.0,
            "Experimental diagnostics returned an invalid duration: " + row.caseId);
        return observation;
    }

    std::string CsvEscape(const std::string& value)
    {
        if (value.find_first_of(",\"\r\n") == std::string::npos)
            return value;
        std::string escaped = "\"";
        for (char character : value)
        {
            if (character == '"') escaped.push_back('"');
            escaped.push_back(character);
        }
        escaped.push_back('"');
        return escaped;
    }

    void WriteReport(const std::filesystem::path& outputPath,
        const std::vector<Observation>& observations)
    {
        std::ofstream output(outputPath, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create experimental diagnostics report: " + outputPath.string());
        output << "case_id,category,filename,format,blur_truth,spatial_blur_candidate_score,"
            "spatial_blur_strongest_tile_score,spatial_blur_median_tile_score,"
            "spatial_blur_candidate_prediction,blockiness_truth,"
            "phase4_horizontal_boundary_score,phase4_vertical_boundary_score,phase4_conservative_min_score,"
            "phase8_horizontal_boundary_score,phase8_vertical_boundary_score,phase8_conservative_min_score,"
            "phase16_horizontal_boundary_score,phase16_vertical_boundary_score,phase16_conservative_min_score,"
            "elapsed_ms,decode_status,transformation,strength,source\n";
        for (const Observation& item : observations)
        {
            const bool candidatePrediction = item.spatialBlur > kBlurCandidateThreshold;
            output << CsvEscape(item.row.caseId) << ',' << CsvEscape(item.row.category) << ','
                << CsvEscape(item.row.relativeFile) << ',' << CsvEscape(item.row.format) << ','
                << item.row.blurTruth << ',' << item.spatialBlur << ','
                << item.spatialBlurStrongestTile << ',' << item.spatialBlurMedianTile << ','
                << (candidatePrediction ? 1 : 0) << ',' << item.row.blockinessTruth << ','
                << item.phase4Horizontal << ',' << item.phase4Vertical << ','
                << (std::min)(item.phase4Horizontal, item.phase4Vertical) << ','
                << item.phase8Horizontal << ',' << item.phase8Vertical << ','
                << (std::min)(item.phase8Horizontal, item.phase8Vertical) << ','
                << item.phase16Horizontal << ',' << item.phase16Vertical << ','
                << (std::min)(item.phase16Horizontal, item.phase16Vertical) << ','
                << item.elapsedMs << ',' << static_cast<int>(item.status) << ','
                << CsvEscape(item.row.transformation) << ',' << CsvEscape(item.row.strength) << ','
                << CsvEscape(item.row.source) << '\n';
        }
        Require(output.good(), "Could not finish writing experimental diagnostics report.");
    }

    double Median(std::vector<double> values)
    {
        if (values.empty())
            return 0.0;
        std::sort(values.begin(), values.end());
        const std::size_t middle = values.size() / 2u;
        if ((values.size() & 1u) != 0u)
            return values[middle];
        return (values[middle - 1u] + values[middle]) / 2.0;
    }

    void PrintDistribution(const char* label, const std::vector<double>& scores)
    {
        if (scores.empty())
        {
            std::cout << label << ": n=0\n";
            return;
        }
        std::cout << label << ": n=" << scores.size() << ", median=" << Median(scores)
            << ", min=" << *std::min_element(scores.begin(), scores.end())
            << ", max=" << *std::max_element(scores.begin(), scores.end()) << '\n';
    }

    int Run(const std::filesystem::path& dllDirectory,
        const std::filesystem::path& datasetRoot,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& reportPath)
    {
        VerifyAdjacentPhaseMetricArithmetic();
        std::cout << "PASS adjacent-phase arithmetic, period validation and 64-bit accumulation guards.\n";
        const std::vector<DatasetRow> rows = ReadValidManifestRows(datasetRoot);
        Api api(dllDirectory);
        EngineGuard engine(api, userDirectory);

        std::vector<Observation> observations;
        observations.reserve(rows.size());
        for (const DatasetRow& row : rows)
        {
            observations.push_back(InspectFixture(api, engine.handle, datasetRoot, row));
            const Observation& item = observations.back();
            std::cout << "DIAGNOSTIC " << item.row.caseId
                << " spatial_blur=" << item.spatialBlur
                << " tile_max=" << item.spatialBlurStrongestTile
                << " tile_median=" << item.spatialBlurMedianTile
                << " phase4_h=" << item.phase4Horizontal << " phase4_v=" << item.phase4Vertical
                << " phase8_h=" << item.phase8Horizontal << " phase8_v=" << item.phase8Vertical
                << " phase16_h=" << item.phase16Horizontal << " phase16_v=" << item.phase16Vertical
                << " elapsed_ms=" << item.elapsedMs << '\n';
        }

        ConfusionMatrix spatialBlurMatrix;
        std::map<std::string, ConfusionMatrix> blurByFormat;
        std::vector<double> phase4HorizontalPositive, phase4HorizontalNegative, phase4HorizontalObserve;
        std::vector<double> phase4VerticalPositive, phase4VerticalNegative, phase4VerticalObserve;
        std::vector<double> phase8HorizontalPositive, phase8HorizontalNegative, phase8HorizontalObserve;
        std::vector<double> phase8VerticalPositive, phase8VerticalNegative, phase8VerticalObserve;
        std::vector<double> phase16HorizontalPositive, phase16HorizontalNegative, phase16HorizontalObserve;
        std::vector<double> phase16VerticalPositive, phase16VerticalNegative, phase16VerticalObserve;
        std::vector<double> spatialBlurStrongest, spatialBlurMedian;
        std::vector<double> elapsed;
        for (const Observation& item : observations)
        {
            spatialBlurMatrix.Add(item.row.blurTruth, item.spatialBlur > kBlurCandidateThreshold);
            blurByFormat[item.row.format].Add(item.row.blurTruth, item.spatialBlur > kBlurCandidateThreshold);
            elapsed.push_back(item.elapsedMs);
            spatialBlurStrongest.push_back(item.spatialBlurStrongestTile);
            spatialBlurMedian.push_back(item.spatialBlurMedianTile);

            const bool positive = item.row.blockinessTruth == "positive";
            const bool negative = item.row.blockinessTruth == "negative";
            std::vector<double>* p4h = positive ? &phase4HorizontalPositive :
                (negative ? &phase4HorizontalNegative : &phase4HorizontalObserve);
            std::vector<double>* p4v = positive ? &phase4VerticalPositive :
                (negative ? &phase4VerticalNegative : &phase4VerticalObserve);
            std::vector<double>* p8h = positive ? &phase8HorizontalPositive :
                (negative ? &phase8HorizontalNegative : &phase8HorizontalObserve);
            std::vector<double>* p8v = positive ? &phase8VerticalPositive :
                (negative ? &phase8VerticalNegative : &phase8VerticalObserve);
            std::vector<double>* p16h = positive ? &phase16HorizontalPositive :
                (negative ? &phase16HorizontalNegative : &phase16HorizontalObserve);
            std::vector<double>* p16v = positive ? &phase16VerticalPositive :
                (negative ? &phase16VerticalNegative : &phase16VerticalObserve);
            p4h->push_back(item.phase4Horizontal);
            p4v->push_back(item.phase4Vertical);
            p8h->push_back(item.phase8Horizontal);
            p8v->push_back(item.phase8Vertical);
            p16h->push_back(item.phase16Horizontal);
            p16v->push_back(item.phase16Vertical);
        }

        WriteReport(reportPath, observations);
        std::cout << "EXPERIMENTAL IMAGE QUALITY DIAGNOSTICS: " << observations.size()
            << " valid-container fixtures.\n";
        std::cout << "SPATIAL BLUR CANDIDATE at diagnostic-only threshold " << kBlurCandidateThreshold
            << ": TP=" << spatialBlurMatrix.truePositive
            << ", FP=" << spatialBlurMatrix.falsePositive
            << ", TN=" << spatialBlurMatrix.trueNegative
            << ", FN=" << spatialBlurMatrix.falseNegative
            << ", observe=" << spatialBlurMatrix.observed
            << ", recall=" << spatialBlurMatrix.Recall()
            << ", specificity=" << spatialBlurMatrix.Specificity() << '\n';
        for (const auto& item : blurByFormat)
            std::cout << "SPATIAL BLUR " << item.first
                << ": TP=" << item.second.truePositive << ", FP=" << item.second.falsePositive
                << ", TN=" << item.second.trueNegative << ", FN=" << item.second.falseNegative << '\n';

        PrintDistribution("SPATIAL strongest tile", spatialBlurStrongest);
        PrintDistribution("SPATIAL median tile", spatialBlurMedian);
        PrintDistribution("PHASE4 horizontal positive", phase4HorizontalPositive);
        PrintDistribution("PHASE4 horizontal negative", phase4HorizontalNegative);
        PrintDistribution("PHASE4 horizontal observe", phase4HorizontalObserve);
        PrintDistribution("PHASE4 vertical positive", phase4VerticalPositive);
        PrintDistribution("PHASE4 vertical negative", phase4VerticalNegative);
        PrintDistribution("PHASE4 vertical observe", phase4VerticalObserve);
        PrintDistribution("PHASE8 horizontal positive", phase8HorizontalPositive);
        PrintDistribution("PHASE8 horizontal negative", phase8HorizontalNegative);
        PrintDistribution("PHASE8 horizontal observe", phase8HorizontalObserve);
        PrintDistribution("PHASE8 vertical positive", phase8VerticalPositive);
        PrintDistribution("PHASE8 vertical negative", phase8VerticalNegative);
        PrintDistribution("PHASE8 vertical observe", phase8VerticalObserve);
        PrintDistribution("PHASE16 horizontal positive", phase16HorizontalPositive);
        PrintDistribution("PHASE16 horizontal negative", phase16HorizontalNegative);
        PrintDistribution("PHASE16 horizontal observe", phase16HorizontalObserve);
        PrintDistribution("PHASE16 vertical positive", phase16VerticalPositive);
        PrintDistribution("PHASE16 vertical negative", phase16VerticalNegative);
        PrintDistribution("PHASE16 vertical observe", phase16VerticalObserve);
        PrintDistribution("DIAGNOSTIC elapsed_ms", elapsed);
        std::cout << "NOTE: Spatial blur and adjacent-phase blockiness are experimental measurements only. "
            << "They do not change normal AntiDupl search results or defect thresholds.\n";
        std::cout << "WROTE " << reportPath.string() << '\n';
        std::cout << "ALL EXPERIMENTAL IMAGE QUALITY DIAGNOSTICS COMPLETED" << std::endl;
        return 0;
    }
}

int wmain(int argc, wchar_t** argv)
{
    if (argc != 5)
    {
        std::wcerr << L"Usage: AntiDuplImageQualityDiagnostics.exe <dll-directory> <dataset-root> <user-directory> <report-csv>" << std::endl;
        return EXIT_FAILURE;
    }

    try
    {
        return Run(std::filesystem::path(argv[1]), std::filesystem::path(argv[2]),
            std::filesystem::path(argv[3]), std::filesystem::path(argv[4]));
    }
    catch (const std::exception& error)
    {
        std::cerr << "FAIL: " << error.what() << std::endl;
        return EXIT_FAILURE;
    }
}
