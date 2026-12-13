#define NOMINMAX

#include <Windows.h>

#include <algorithm>
#include <cmath>
#include <cstring>
#include <cstdint>
#include <cstdlib>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <map>
#include <memory>
#include <sstream>
#include <stdexcept>
#include <string>
#include <utility>
#include <vector>

#include "AntiDupl.h"
#include "adImageContainerValidation.h"

namespace
{
    using CreateWFunction = adEngineHandle(__cdecl*)(const adCharW*);
    using ReleaseFunction = adError(__cdecl*)(adEngineHandle);
    using LoadBitmapLetterboxMetricsWFunction = adError(__cdecl*)(
        adEngineHandle, const adCharW*, adUInt32, adUInt32, adBitmapPtr,
        adUInt32*, adUInt32*, double*, double*);

    constexpr adUInt32 kMetricCanvasSide = 256;
    constexpr double kDefaultBlurThreshold = 4.0;
    constexpr double kDefaultBlockinessThreshold = 10.0;

    struct Api
    {
        HMODULE module = nullptr;
        CreateWFunction createW = nullptr;
        ReleaseFunction release = nullptr;
        LoadBitmapLetterboxMetricsWFunction loadMetrics = nullptr;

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
                loadMetrics = Resolve<LoadBitmapLetterboxMetricsWFunction>("adLoadBitmapLetterboxMetricsW");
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
        std::string contentDamageTruth;
        std::string transformation;
        std::string strength;
        std::string source;
    };

    struct Observation
    {
        DatasetRow row;
        adError decodeStatus = AD_ERROR_UNKNOWN;
        adUInt32 width = 0;
        adUInt32 height = 0;
        double blur = 0.0;
        double blockiness = 0.0;
        std::string containerResult = "not_checked";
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

        std::size_t Total() const
        {
            return truePositive + falsePositive + trueNegative + falseNegative;
        }

        double Precision() const
        {
            const std::size_t denominator = truePositive + falsePositive;
            return denominator == 0 ? 0.0 : static_cast<double>(truePositive) / denominator;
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

        double FalsePositiveRate() const
        {
            const std::size_t denominator = trueNegative + falsePositive;
            return denominator == 0 ? 0.0 : static_cast<double>(falsePositive) / denominator;
        }

        double FalseNegativeRate() const
        {
            const std::size_t denominator = truePositive + falseNegative;
            return denominator == 0 ? 0.0 : static_cast<double>(falseNegative) / denominator;
        }
    };

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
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

    std::vector<DatasetRow> ReadManifest(const std::filesystem::path& datasetRoot)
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
            header[4] == "blur_truth" && header[5] == "blockiness_truth" && header[6] == "container_truth",
            "The image-quality manifest header does not match the expected 11-column schema.");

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
            row.contentDamageTruth = fields[7];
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
            rows.push_back(row);
        }
        Require(!input.bad(), "An I/O error occurred while reading the image-quality manifest.");
        Require(rows.size() >= 30u, "The image-quality dataset unexpectedly contains fewer than 30 fixtures.");
        return rows;
    }

    std::vector<std::uint8_t> ReadBytes(const std::filesystem::path& path)
    {
        std::ifstream input(path, std::ios::binary | std::ios::ate);
        Require(input.is_open(), "Could not open fixture: " + path.string());
        const std::streamoff size = input.tellg();
        Require(size >= 0 && size <= 256LL * 1024LL * 1024LL,
            "Fixture has an invalid or excessive byte size: " + path.string());
        std::vector<std::uint8_t> bytes(static_cast<std::size_t>(size));
        input.seekg(0, std::ios::beg);
        if (!bytes.empty())
        {
            input.read(reinterpret_cast<char*>(bytes.data()), static_cast<std::streamsize>(bytes.size()));
            Require(input.gcount() == static_cast<std::streamsize>(bytes.size()),
                "Could not read the complete fixture: " + path.string());
        }
        return bytes;
    }

    bool ValidateContainer(const DatasetRow& row, const std::filesystem::path& filePath, std::string& result)
    {
        const std::vector<std::uint8_t> bytes = ReadBytes(filePath);
        if (row.format == "jpeg" || row.format == "jpg")
        {
            const ad::detail::JpegContainerStatus status =
                ad::detail::ValidateJpegContainer(bytes.data(), bytes.size());
            result = status == ad::detail::JPEG_CONTAINER_VALID ? "valid" :
                (status == ad::detail::JPEG_CONTAINER_MISSING_EOI ? "missing_eoi" : "invalid");
            return status == ad::detail::JPEG_CONTAINER_VALID;
        }
        if (row.format == "png")
        {
            const bool valid = ad::detail::ValidatePngContainer(bytes.data(), bytes.size());
            result = valid ? "valid" : "invalid";
            return valid;
        }
        if (row.format == "webp")
        {
            const bool valid = ad::detail::ValidateWebpContainer(bytes.data(), bytes.size());
            result = valid ? "valid" : "invalid";
            return valid;
        }
        result = "not_supported";
        return true;
    }

    Observation InspectFixture(Api& api, adEngineHandle engine,
        const std::filesystem::path& datasetRoot, const DatasetRow& row)
    {
        Observation observation;
        observation.row = row;
        const std::filesystem::path filePath = datasetRoot / std::filesystem::path(row.relativeFile);
        Require(std::filesystem::is_regular_file(filePath), "Manifest fixture does not exist: " + filePath.string());

        const bool containerValid = ValidateContainer(row, filePath, observation.containerResult);
        if (row.containerTruth == "valid")
            Require(containerValid, "A fixture labelled valid failed its container validator: " + row.caseId);
        else if (row.containerTruth == "invalid")
            Require(!containerValid, "A fixture labelled invalid passed its container validator: " + row.caseId);

        std::vector<std::uint8_t> canvas(static_cast<std::size_t>(kMetricCanvasSide) * kMetricCanvasSide * 4u, 0u);
        adBitmap bitmap{};
        bitmap.width = kMetricCanvasSide;
        bitmap.height = kMetricCanvasSide;
        bitmap.stride = static_cast<adInt32>(kMetricCanvasSide * 4u);
        bitmap.format = AD_PIXEL_FORMAT_ARGB32;
        bitmap.data = canvas.data();
        observation.decodeStatus = api.loadMetrics(engine, filePath.c_str(), kMetricCanvasSide, kMetricCanvasSide,
            &bitmap, &observation.width, &observation.height, &observation.blur, &observation.blockiness);

        if (row.containerTruth == "valid")
            Require(observation.decodeStatus == AD_OK,
                "AntiDupl could not decode a valid test fixture: " + row.caseId +
                ", error=" + std::to_string(static_cast<int>(observation.decodeStatus)));

        if (observation.decodeStatus == AD_OK)
        {
            Require(observation.width > 0u && observation.height > 0u,
                "Decoded fixture returned zero native dimensions: " + row.caseId);
            Require(std::isfinite(observation.blur) && observation.blur >= 0.0,
                "Blur detector returned a non-finite or negative score: " + row.caseId);
            Require(std::isfinite(observation.blockiness) && observation.blockiness >= 0.0,
                "Blockiness detector returned a non-finite or negative score: " + row.caseId);
        }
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
        Require(output.is_open(), "Could not create image-quality measurement report: " + outputPath.string());
        output << "case_id,category,filename,format,blur_truth,blur_score,blur_prediction,"
            "blockiness_truth,blockiness_score,blockiness_prediction,container_truth,container_result,"
            "decode_status,width,height,content_damage_truth,transformation,strength,source\n";
        for (const Observation& item : observations)
        {
            const bool blurPrediction = item.decodeStatus == AD_OK && item.blur > kDefaultBlurThreshold;
            const bool blockPrediction = item.decodeStatus == AD_OK && item.blockiness > kDefaultBlockinessThreshold;
            output << CsvEscape(item.row.caseId) << ',' << CsvEscape(item.row.category) << ','
                << CsvEscape(item.row.relativeFile) << ',' << CsvEscape(item.row.format) << ','
                << item.row.blurTruth << ',' << item.blur << ',' << (blurPrediction ? 1 : 0) << ','
                << item.row.blockinessTruth << ',' << item.blockiness << ',' << (blockPrediction ? 1 : 0) << ','
                << item.row.containerTruth << ',' << item.containerResult << ','
                << static_cast<int>(item.decodeStatus) << ',' << item.width << ',' << item.height << ','
                << item.row.contentDamageTruth << ','
                << CsvEscape(item.row.transformation) << ',' << CsvEscape(item.row.strength) << ','
                << CsvEscape(item.row.source) << '\n';
        }
        Require(output.good(), "Could not finish writing image-quality measurement report.");
    }

    void PrintMatrix(const char* label, const ConfusionMatrix& matrix)
    {
        std::cout << label << " (threshold kept at existing default): "
            << "TP=" << matrix.truePositive << ", FP=" << matrix.falsePositive
            << ", TN=" << matrix.trueNegative << ", FN=" << matrix.falseNegative
            << ", observed=" << matrix.observed << ", labelled=" << matrix.Total()
            << ", precision=" << matrix.Precision()
            << ", recall=" << matrix.Recall()
            << ", specificity=" << matrix.Specificity()
            << ", FPR=" << matrix.FalsePositiveRate()
            << ", FNR=" << matrix.FalseNegativeRate() << '\n';
    }

    int Run(const std::filesystem::path& dllDirectory,
        const std::filesystem::path& datasetRoot,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& reportPath)
    {
        const std::vector<DatasetRow> rows = ReadManifest(datasetRoot);
        Api api(dllDirectory);
        EngineGuard engine(api, userDirectory);

        std::vector<Observation> observations;
        observations.reserve(rows.size());
        for (const DatasetRow& row : rows)
        {
            observations.push_back(InspectFixture(api, engine.handle, datasetRoot, row));
            const Observation& item = observations.back();
            std::cout << "MEASURE " << item.row.caseId
                << " blur=" << item.blur
                << " blockiness=" << item.blockiness
                << " container=" << item.containerResult
                << " decode=" << static_cast<int>(item.decodeStatus) << '\n';
        }

        ConfusionMatrix blurMatrix;
        ConfusionMatrix blockinessMatrix;
        std::map<std::string, ConfusionMatrix> blurByFormat;
        std::map<std::string, ConfusionMatrix> blockinessByFormat;
        std::map<std::string, std::pair<std::size_t, std::size_t>> containersByFormat;
        std::size_t validContainerCount = 0;
        std::size_t invalidContainerCount = 0;
        for (const Observation& item : observations)
        {
            if (item.decodeStatus == AD_OK)
            {
                const bool blurPrediction = item.blur > kDefaultBlurThreshold;
                const bool blockinessPrediction = item.blockiness > kDefaultBlockinessThreshold;
                blurMatrix.Add(item.row.blurTruth, blurPrediction);
                blockinessMatrix.Add(item.row.blockinessTruth, blockinessPrediction);
                blurByFormat[item.row.format].Add(item.row.blurTruth, blurPrediction);
                blockinessByFormat[item.row.format].Add(item.row.blockinessTruth, blockinessPrediction);
            }
            if (item.row.containerTruth == "valid")
            {
                ++validContainerCount;
                ++containersByFormat[item.row.format].first;
            }
            if (item.row.containerTruth == "invalid")
            {
                ++invalidContainerCount;
                ++containersByFormat[item.row.format].second;
            }
        }

        WriteReport(reportPath, observations);
        std::cout << "IMAGE QUALITY DATASET: " << observations.size() << " fixtures; "
            << validContainerCount << " valid-container cases; "
            << invalidContainerCount << " invalid-container cases.\n";
        PrintMatrix("BLUR ALL FORMATS", blurMatrix);
        PrintMatrix("BLOCKINESS ALL FORMATS", blockinessMatrix);
        for (const auto& item : blurByFormat)
            PrintMatrix(("BLUR " + item.first).c_str(), item.second);
        for (const auto& item : blockinessByFormat)
            PrintMatrix(("BLOCKINESS " + item.first).c_str(), item.second);
        for (const auto& item : containersByFormat)
            std::cout << "CONTAINER " << item.first << ": valid=" << item.second.first
                << ", invalid=" << item.second.second << '\n';
        std::cout << "NOTE: Blur/blockiness truth labels are an initial synthetic calibration set. "
            << "Their confusion matrices are observational and do not fail CI until thresholds and fixture labels are calibrated.\n";
        std::cout << "WROTE " << reportPath.string() << '\n';
        std::cout << "ALL IMAGE QUALITY DATASET MEASUREMENTS COMPLETED" << std::endl;
        return 0;
    }
}

int wmain(int argc, wchar_t** argv)
{
    if (argc != 5)
    {
        std::wcerr << L"Usage: AntiDuplImageQualityDataset.exe <dll-directory> <dataset-root> <user-directory> <report-csv>" << std::endl;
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
