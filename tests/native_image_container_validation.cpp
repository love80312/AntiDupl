#include <cstdint>
#include <cstdlib>
#include <iostream>
#include <limits>
#include <string>
#include <vector>

#include "adImageContainerValidation.h"
#include "adBlockinessMetrics.h"
#include "adBlurHistogramMetrics.h"

namespace
{
    bool Check(bool condition, const char *name)
    {
        if (!condition)
        {
            std::cerr << "FAIL: " << name << std::endl;
            return false;
        }
        std::cout << "PASS: " << name << std::endl;
        return true;
    }

    void AppendBigEndian(std::vector<std::uint8_t> & bytes, std::uint32_t value)
    {
        bytes.push_back(static_cast<std::uint8_t>((value >> 24) & 0xFFu));
        bytes.push_back(static_cast<std::uint8_t>((value >> 16) & 0xFFu));
        bytes.push_back(static_cast<std::uint8_t>((value >> 8) & 0xFFu));
        bytes.push_back(static_cast<std::uint8_t>(value & 0xFFu));
    }

    void AppendLittleEndian(std::vector<std::uint8_t> & bytes, std::uint32_t value)
    {
        bytes.push_back(static_cast<std::uint8_t>(value & 0xFFu));
        bytes.push_back(static_cast<std::uint8_t>((value >> 8) & 0xFFu));
        bytes.push_back(static_cast<std::uint8_t>((value >> 16) & 0xFFu));
        bytes.push_back(static_cast<std::uint8_t>((value >> 24) & 0xFFu));
    }

    void AppendPngChunk(std::vector<std::uint8_t> & png, const char type[4],
        const std::vector<std::uint8_t> & payload)
    {
        AppendBigEndian(png, static_cast<std::uint32_t>(payload.size()));
        const std::size_t crcStart = png.size();
        for (std::size_t i = 0; i < 4; ++i)
            png.push_back(static_cast<std::uint8_t>(type[i]));
        png.insert(png.end(), payload.begin(), payload.end());
        const std::uint32_t crc = ad::detail::ComputePngCrc32(
            png.data() + crcStart, 4 + payload.size());
        AppendBigEndian(png, crc);
    }

    std::vector<std::uint8_t> MakeValidJpeg()
    {
        // The APP payload deliberately contains FF D9. It must not be treated
        // as EOI; only the marker after the entropy-coded scan is the terminator.
        return std::vector<std::uint8_t>{
            0xFF, 0xD8,
            0xFF, 0xE0, 0x00, 0x04, 0xFF, 0xD9,
            0xFF, 0xDA, 0x00, 0x02,
            0x33, 0xFF, 0x00, 0x44,
            0xFF, 0xD9
        };
    }

    std::vector<std::uint8_t> MakeValidPng()
    {
        const std::uint8_t signature[] = { 137, 80, 78, 71, 13, 10, 26, 10 };
        std::vector<std::uint8_t> png(signature, signature + sizeof(signature));
        std::vector<std::uint8_t> ihdr(13, 0);
        ihdr[3] = 1; // Width 1.
        ihdr[7] = 1; // Height 1.
        ihdr[8] = 8; // Bit depth.
        ihdr[9] = 2; // Truecolour.
        AppendPngChunk(png, "IHDR", ihdr);
        AppendPngChunk(png, "IDAT", std::vector<std::uint8_t>{ 0x78 });
        AppendPngChunk(png, "IEND", std::vector<std::uint8_t>());
        return png;
    }

    std::vector<std::uint8_t> MakeValidWebp()
    {
        std::vector<std::uint8_t> webp{ 'R', 'I', 'F', 'F' };
        AppendLittleEndian(webp, 14); // 4-byte WEBP form type + one 10-byte chunk.
        webp.insert(webp.end(), { 'W', 'E', 'B', 'P', 'V', 'P', '8', ' ' });
        AppendLittleEndian(webp, 1);
        webp.push_back(0x2A);
        webp.push_back(0); // RIFF odd-length chunk pad byte.
        return webp;
    }
}

int main()
{
    bool passed = true;

    const std::vector<std::uint8_t> jpeg = MakeValidJpeg();
    passed &= Check(ad::detail::ValidateJpegContainer(jpeg.data(), jpeg.size()) ==
        ad::detail::JPEG_CONTAINER_VALID, "JPEG marker parser skips FF D9 inside APP payload");

    std::vector<std::uint8_t> missingEoi = jpeg;
    missingEoi.resize(missingEoi.size() - 2);
    passed &= Check(ad::detail::ValidateJpegContainer(missingEoi.data(), missingEoi.size()) ==
        ad::detail::JPEG_CONTAINER_MISSING_EOI, "JPEG missing EOI is distinguished from malformed segments");

    std::vector<std::uint8_t> malformedJpeg = jpeg;
    malformedJpeg[4] = 0x00;
    malformedJpeg[5] = 0x40;
    passed &= Check(ad::detail::ValidateJpegContainer(malformedJpeg.data(), malformedJpeg.size()) ==
        ad::detail::JPEG_CONTAINER_INVALID, "JPEG segment length overrun is rejected");

    std::vector<std::uint8_t> png = MakeValidPng();
    passed &= Check(ad::detail::ValidatePngContainer(png.data(), png.size()),
        "PNG signature, IHDR, IDAT, IEND and CRCs are accepted");

    std::vector<std::uint8_t> damagedPng = png;
    damagedPng[45] ^= 0x01;
    passed &= Check(!ad::detail::ValidatePngContainer(damagedPng.data(), damagedPng.size()),
        "PNG corrupt IDAT CRC is rejected");

    std::vector<std::uint8_t> indexedPng = png;
    indexedPng[25] = 3; // Indexed colour requires a PLTE chunk.
    const std::uint32_t indexedHeaderCrc = ad::detail::ComputePngCrc32(indexedPng.data() + 12, 17);
    indexedPng[29] = static_cast<std::uint8_t>((indexedHeaderCrc >> 24) & 0xFFu);
    indexedPng[30] = static_cast<std::uint8_t>((indexedHeaderCrc >> 16) & 0xFFu);
    indexedPng[31] = static_cast<std::uint8_t>((indexedHeaderCrc >> 8) & 0xFFu);
    indexedPng[32] = static_cast<std::uint8_t>(indexedHeaderCrc & 0xFFu);
    passed &= Check(!ad::detail::ValidatePngContainer(indexedPng.data(), indexedPng.size()),
        "PNG indexed colour without a palette is rejected");

    std::vector<std::uint8_t> trailingPng = png;
    trailingPng.push_back(0xAA);
    passed &= Check(!ad::detail::ValidatePngContainer(trailingPng.data(), trailingPng.size()),
        "PNG data after the terminal IEND chunk is rejected");

    std::vector<std::uint8_t> truncatedPng = png;
    truncatedPng.resize(truncatedPng.size() - 12);
    passed &= Check(!ad::detail::ValidatePngContainer(truncatedPng.data(), truncatedPng.size()),
        "PNG without IEND is rejected");

    const std::vector<std::uint8_t> webp = MakeValidWebp();
    passed &= Check(ad::detail::ValidateWebpContainer(webp.data(), webp.size()),
        "WebP RIFF size and padded VP8 chunk are accepted");

    std::vector<std::uint8_t> trailingWebp = webp;
    trailingWebp.push_back(0xAA);
    passed &= Check(!ad::detail::ValidateWebpContainer(trailingWebp.data(), trailingWebp.size()),
        "WebP data beyond the declared RIFF boundary is rejected");

    std::vector<std::uint8_t> truncatedWebp = webp;
    truncatedWebp.pop_back();
    passed &= Check(!ad::detail::ValidateWebpContainer(truncatedWebp.data(), truncatedWebp.size()),
        "WebP truncated RIFF chunk is rejected");

    std::vector<std::uint8_t> invalidWebp = webp;
    invalidWebp[16] = 0xFF;
    invalidWebp[17] = 0xFF;
    invalidWebp[18] = 0xFF;
    invalidWebp[19] = 0x7F;
    passed &= Check(!ad::detail::ValidateWebpContainer(invalidWebp.data(), invalidWebp.size()),
        "WebP chunk length beyond RIFF boundary is rejected");

    const std::string crcText = "123456789";
    passed &= Check(ad::detail::ComputePngCrc32(
        reinterpret_cast<const std::uint8_t*>(crcText.data()), crcText.size()) == 0xCBF43926u,
        "PNG CRC32 matches the standard check vector");

    const std::uint32_t emptyHistogram[256] = {};
    passed &= Check(ad::detail::ComputeHistogramQuantile(emptyHistogram, 256, 0.999) == 0.0,
        "Blur quantile returns a neutral value for an empty histogram");
    std::uint32_t singleBinHistogram[256] = {};
    singleBinHistogram[42] = 100;
    const double singleBinQuantile = ad::detail::ComputeHistogramQuantile(singleBinHistogram, 256, 0.999);
    passed &= Check(singleBinQuantile > 42.9 && singleBinQuantile <= 43.0,
        "Blur quantile remains finite for a single occupied histogram bin");
    std::uint32_t maximumBinHistogram[256] = {};
    maximumBinHistogram[255] = 100;
    passed &= Check(ad::detail::ComputeHistogramQuantile(maximumBinHistogram, 256, 1.0) == 255.0,
        "Blur quantile at 100 percent never exceeds the highest histogram bin");
    passed &= Check(!ad::detail::HasSufficientBlurEvidence(15.99, 16.0) &&
        ad::detail::HasSufficientBlurEvidence(16.0, 16.0),
        "Blur evidence gate preserves the established minimum dynamic range");
    passed &= Check(!ad::detail::HasSufficientBlurEvidence(std::numeric_limits<double>::quiet_NaN(), 16.0),
        "Blur evidence gate rejects non-finite range values");

    const std::vector<std::uint32_t> emptySums;
    passed &= Check(ad::detail::ComputeBlockinessPhaseScore(emptySums, 8) == 0.0,
        "Blockiness phase score handles empty input");

    std::vector<std::uint32_t> largeSums(8192, 0);
    for (std::size_t i = 0; i < largeSums.size(); ++i)
    {
        if (i % 8 == 0)
            largeSums[i] = 10000000u;
        else if (i % 8 == 1)
            largeSums[i] = 5000000u;
    }
    const double blockiness = ad::detail::ComputeBlockinessPhaseScore(largeSums, 8);
    passed &= Check(blockiness > 33.0 && blockiness < 34.0,
        "Blockiness phase accumulation remains correct above UINT32_MAX");

    if (!passed)
        return EXIT_FAILURE;
    std::cout << "ALL NATIVE IMAGE CONTAINER AND BLOCKINESS TESTS PASSED" << std::endl;
    return EXIT_SUCCESS;
}
