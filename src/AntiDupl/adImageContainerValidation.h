#pragma once

#include <array>
#include <algorithm>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <limits>

namespace ad
{
    namespace detail
    {
        enum JpegContainerStatus
        {
            JPEG_CONTAINER_VALID,
            JPEG_CONTAINER_MISSING_EOI,
            JPEG_CONTAINER_INVALID
        };

        inline std::uint32_t ReadBigEndianUInt32(const std::uint8_t *data)
        {
            return (std::uint32_t(data[0]) << 24) | (std::uint32_t(data[1]) << 16) |
                (std::uint32_t(data[2]) << 8) | std::uint32_t(data[3]);
        }

        inline std::uint32_t ReadLittleEndianUInt32(const std::uint8_t *data)
        {
            return std::uint32_t(data[0]) | (std::uint32_t(data[1]) << 8) |
                (std::uint32_t(data[2]) << 16) | (std::uint32_t(data[3]) << 24);
        }

        // Parse JPEG markers and segment lengths. Searching the entire file for
        // FF D9 is unsafe: those bytes may occur in APP metadata of a truncated
        // JPEG, and JP2 files do not use JPEG marker syntax at all.
        inline JpegContainerStatus ValidateJpegContainer(const std::uint8_t *data, std::size_t size)
        {
            if (data == NULL || size < 4 || data[0] != 0xFF || data[1] != 0xD8)
                return JPEG_CONTAINER_INVALID;

            std::size_t position = 2;
            bool inEntropyData = false;
            bool sawStartOfScan = false;
            while (position < size)
            {
                if (inEntropyData)
                {
                    while (position < size && data[position] != 0xFF)
                        ++position;
                    if (position >= size)
                        return sawStartOfScan ? JPEG_CONTAINER_MISSING_EOI : JPEG_CONTAINER_INVALID;

                    const std::size_t markerStart = position;
                    while (position < size && data[position] == 0xFF)
                        ++position;
                    if (position >= size)
                        return JPEG_CONTAINER_MISSING_EOI;

                    const std::uint8_t marker = data[position++];
                    if (marker == 0x00 || (marker >= 0xD0 && marker <= 0xD7) || marker == 0x01)
                        continue;
                    if (marker == 0xD9)
                        return sawStartOfScan ? JPEG_CONTAINER_VALID : JPEG_CONTAINER_INVALID;
                    if (marker == 0xDC)
                    {
                        // DNL is permitted inside an entropy-coded scan and
                        // does not terminate that scan.
                        if (size - position < 2)
                            return JPEG_CONTAINER_INVALID;
                        const std::size_t segmentLength =
                            (static_cast<std::size_t>(data[position]) << 8) |
                            static_cast<std::size_t>(data[position + 1]);
                        if (segmentLength < 2 || segmentLength > size - position)
                            return JPEG_CONTAINER_INVALID;
                        position += segmentLength;
                        continue;
                    }

                    // Progressive JPEGs can return to marker segments between scans.
                    inEntropyData = false;
                    position = markerStart;
                    continue;
                }

                if (data[position++] != 0xFF)
                    return JPEG_CONTAINER_INVALID;
                while (position < size && data[position] == 0xFF)
                    ++position;
                if (position >= size)
                    return JPEG_CONTAINER_INVALID;

                const std::uint8_t marker = data[position++];
                if (marker == 0xD9)
                    return sawStartOfScan ? JPEG_CONTAINER_VALID : JPEG_CONTAINER_INVALID;
                if (marker == 0xD8 || marker == 0x00 || (marker >= 0xD0 && marker <= 0xD7))
                    return JPEG_CONTAINER_INVALID;
                if (marker == 0x01)
                    continue; // TEM is a standalone marker.
                if (size - position < 2)
                    return JPEG_CONTAINER_INVALID;

                const std::size_t segmentLength = (static_cast<std::size_t>(data[position]) << 8) |
                    static_cast<std::size_t>(data[position + 1]);
                if (segmentLength < 2 || segmentLength > size - position)
                    return JPEG_CONTAINER_INVALID;

                position += segmentLength;
                if (marker == 0xDA)
                {
                    sawStartOfScan = true;
                    inEntropyData = true;
                }
            }

            return sawStartOfScan ? JPEG_CONTAINER_MISSING_EOI : JPEG_CONTAINER_INVALID;
        }

        inline std::uint32_t ComputePngCrc32(const std::uint8_t *data, std::size_t size)
        {
            // Thread-safe, one-time table initialization; this avoids eight
            // bit-steps per byte when checking large IDAT chunks.
            static const std::array<std::uint32_t, 256> table = []() -> std::array<std::uint32_t, 256>
            {
                std::array<std::uint32_t, 256> values = {};
                for (std::size_t i = 0; i < values.size(); ++i)
                {
                    std::uint32_t value = static_cast<std::uint32_t>(i);
                    for (unsigned int bit = 0; bit < 8; ++bit)
                        value = (value >> 1) ^ (0xEDB88320u & (0u - (value & 1u)));
                    values[i] = value;
                }
                return values;
            }();

            std::uint32_t crc = 0xFFFFFFFFu;
            for (std::size_t i = 0; i < size; ++i)
                crc = table[(crc ^ data[i]) & 0xFFu] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }

        inline bool IsPngBitDepthValid(std::uint8_t colorType, std::uint8_t bitDepth)
        {
            switch (colorType)
            {
            case 0: return bitDepth == 1 || bitDepth == 2 || bitDepth == 4 || bitDepth == 8 || bitDepth == 16;
            case 2: return bitDepth == 8 || bitDepth == 16;
            case 3: return bitDepth == 1 || bitDepth == 2 || bitDepth == 4 || bitDepth == 8;
            case 4: return bitDepth == 8 || bitDepth == 16;
            case 6: return bitDepth == 8 || bitDepth == 16;
            default: return false;
            }
        }

        inline bool ValidatePngContainer(const std::uint8_t *data, std::size_t size)
        {
            static const std::uint8_t signature[8] = { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (data == NULL || size < 8 + 12 + 13 ||
                std::memcmp(data, signature, sizeof(signature)) != 0)
                return false;

            std::size_t position = 8;
            bool sawHeader = false;
            bool sawPalette = false;
            bool sawImageData = false;
            bool imageDataEnded = false;
            std::uint8_t colorType = 0;
            std::uint8_t bitDepth = 0;

            while (position <= size && size - position >= 12)
            {
                const std::uint32_t chunkLength32 = ReadBigEndianUInt32(data + position);
                const std::size_t chunkLength = static_cast<std::size_t>(chunkLength32);
                if (chunkLength > size - position - 12)
                    return false;

                if (chunkLength > (std::numeric_limits<std::size_t>::max)() - 4)
                    return false;
                const std::uint8_t *chunkType = data + position + 4;
                const std::uint8_t *chunkData = data + position + 8;
                const std::uint32_t expectedCrc = ReadBigEndianUInt32(chunkData + chunkLength);
                const std::uint32_t actualCrc = ComputePngCrc32(chunkType, chunkLength + 4);
                if (expectedCrc != actualCrc)
                    return false;

                // Chunk names are four ASCII letters. The reserved bit in the
                // third letter must be zero (uppercase) under the PNG spec.
                for (std::size_t i = 0; i < 4; ++i)
                {
                    const std::uint8_t value = chunkType[i];
                    if (!((value >= 'A' && value <= 'Z') || (value >= 'a' && value <= 'z')))
                        return false;
                }
                if ((chunkType[2] & 0x20u) != 0)
                    return false;

                const bool isHeader = std::memcmp(chunkType, "IHDR", 4) == 0;
                const bool isPalette = std::memcmp(chunkType, "PLTE", 4) == 0;
                const bool isImageData = std::memcmp(chunkType, "IDAT", 4) == 0;
                const bool isEnd = std::memcmp(chunkType, "IEND", 4) == 0;
                const bool knownCritical = isHeader || isPalette || isImageData || isEnd;
                if ((chunkType[0] & 0x20u) == 0 && !knownCritical)
                    return false;

                if (!sawHeader)
                {
                    if (!isHeader || chunkLength != 13)
                        return false;
                    const std::uint32_t width = ReadBigEndianUInt32(chunkData);
                    const std::uint32_t height = ReadBigEndianUInt32(chunkData + 4);
                    bitDepth = chunkData[8];
                    colorType = chunkData[9];
                    if (width == 0 || height == 0 ||
                        !IsPngBitDepthValid(colorType, bitDepth) ||
                        chunkData[10] != 0 || chunkData[11] != 0 || chunkData[12] > 1)
                        return false;
                    sawHeader = true;
                }
                else if (isHeader)
                {
                    return false;
                }

                if (isPalette)
                {
                    if (!sawHeader || sawPalette || sawImageData || chunkLength == 0 ||
                        chunkLength > 768 || chunkLength % 3 != 0 || colorType == 0 || colorType == 4)
                        return false;
                    if (colorType == 3 && chunkLength / 3 > (static_cast<std::size_t>(1) << bitDepth))
                        return false;
                    sawPalette = true;
                }

                if (sawImageData && !isImageData && !isEnd)
                    imageDataEnded = true;
                if (isImageData)
                {
                    if (imageDataEnded || (colorType == 3 && !sawPalette))
                        return false;
                    sawImageData = true;
                }

                if (isEnd)
                {
                    // IEND is the final chunk. Reject both non-empty IEND and
                    // arbitrary trailing bytes so the file boundary is clear.
                    return chunkLength == 0 && sawHeader && sawImageData &&
                        (colorType != 3 || sawPalette) && position + 12 == size;
                }

                position += chunkLength + 12;
            }
            return false;
        }

        inline bool ValidateWebpContainer(const std::uint8_t *data, std::size_t size)
        {
            if (data == NULL || size < 12 || std::memcmp(data, "RIFF", 4) != 0 ||
                std::memcmp(data + 8, "WEBP", 4) != 0)
                return false;

            const std::uint64_t riffEnd64 = static_cast<std::uint64_t>(ReadLittleEndianUInt32(data + 4)) + 8u;
            if (riffEnd64 < 12u || riffEnd64 != static_cast<std::uint64_t>(size))
                return false;

            const std::size_t riffEnd = static_cast<std::size_t>(riffEnd64);
            std::size_t position = 12;
            bool sawImageChunk = false;
            while (position < riffEnd)
            {
                if (riffEnd - position < 8)
                    return false;
                const std::uint32_t chunkLength32 = ReadLittleEndianUInt32(data + position + 4);
                const std::size_t chunkLength = static_cast<std::size_t>(chunkLength32);
                const std::size_t padding = chunkLength & 1u;
                if (chunkLength > (std::numeric_limits<std::size_t>::max)() - padding)
                    return false;
                const std::size_t paddedLength = chunkLength + padding;
                if (paddedLength > riffEnd - position - 8)
                    return false;

                if (std::memcmp(data + position, "VP8 ", 4) == 0 ||
                    std::memcmp(data + position, "VP8L", 4) == 0 ||
                    std::memcmp(data + position, "ANMF", 4) == 0)
                    sawImageChunk = true;
                position += 8 + paddedLength;
            }
            return position == riffEnd && sawImageChunk;
        }
    }
}
