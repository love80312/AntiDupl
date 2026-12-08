#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <Windows.h>

#include <algorithm>
#include <array>
#include <cstddef>
#include <cstdint>
#include <cstring>
#include <cwchar>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <stdexcept>
#include <string>
#include <vector>

#include "AntiDupl.h"

namespace
{
    using CreateWFunction = adEngineHandle(__cdecl*)(const adCharW*);
    using ReleaseFunction = adError(__cdecl*)(adEngineHandle);
    using SearchFunction = adError(__cdecl*)(adEngineHandle);
    using PathSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathPtrW, adSize);
    using PathWithSubFolderSetWFunction = adError(__cdecl*)(adEngineHandle, adPathType, adPathWSFPtr, adSize);
    using OptionsGetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using OptionsSetFunction = adError(__cdecl*)(adEngineHandle, adOptionsType, void*);
    using StatisticGetFunction = adError(__cdecl*)(adEngineHandle, adStatisticPtr);
    using ResultApplyFunction = adError(__cdecl*)(adEngineHandle, adGlobalActionType);
    using GroupGetFunction = adError(__cdecl*)(adEngineHandle, adSizePtr, adGroupPtr, adSizePtr);
    using ImageInfoGetWFunction = adError(__cdecl*)(adEngineHandle, adSize, adSizePtr, adImageInfoPtrW, adSizePtr);

    struct Api
    {
        HMODULE module = nullptr;
        CreateWFunction createW = nullptr;
        ReleaseFunction release = nullptr;
        SearchFunction search = nullptr;
        PathSetWFunction pathSetW = nullptr;
        PathWithSubFolderSetWFunction pathWithSubFolderSetW = nullptr;
        OptionsGetFunction optionsGet = nullptr;
        OptionsSetFunction optionsSet = nullptr;
        StatisticGetFunction statisticGet = nullptr;
        ResultApplyFunction resultApply = nullptr;
        GroupGetFunction groupGet = nullptr;
        ImageInfoGetWFunction imageInfoGetW = nullptr;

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
                pathSetW = Resolve<PathSetWFunction>("adPathSetW");
                pathWithSubFolderSetW = Resolve<PathWithSubFolderSetWFunction>("adPathWithSubFolderSetW");
                optionsGet = Resolve<OptionsGetFunction>("adOptionsGet");
                optionsSet = Resolve<OptionsSetFunction>("adOptionsSet");
                statisticGet = Resolve<StatisticGetFunction>("adStatisticGet");
                resultApply = Resolve<ResultApplyFunction>("adResultApply");
                groupGet = Resolve<GroupGetFunction>("adGroupGet");
                imageInfoGetW = Resolve<ImageInfoGetWFunction>("adImageInfoGetW");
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

    struct Pixel
    {
        std::uint8_t red;
        std::uint8_t green;
        std::uint8_t blue;
        std::uint8_t alpha = 255;
    };

    void Require(bool condition, const std::string& message)
    {
        if (!condition)
            throw std::runtime_error(message);
    }

    void CreateDirectory(const std::filesystem::path& path)
    {
        std::error_code error;
        std::filesystem::create_directories(path, error);
        Require(!error, "Could not create fixture directory: " + path.string() + " (" + error.message() + ")");
    }

    template <typename PixelFactory>
    void WriteBitmap(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, PixelFactory pixelFactory)
    {
        CreateDirectory(path.parent_path());

        const std::uint32_t rowBytes = (width * 3u + 3u) & ~3u;
        const std::size_t pixelBytes = static_cast<std::size_t>(rowBytes) * height;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42;
        fileHeader.fileSize = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader) + pixelBytes);
        fileHeader.pixelOffset = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader));

        BitmapInfoHeader infoHeader{};
        infoHeader.headerSize = static_cast<std::uint32_t>(sizeof(BitmapInfoHeader));
        infoHeader.width = static_cast<std::int32_t>(width);
        infoHeader.height = static_cast<std::int32_t>(height);
        infoHeader.planes = 1;
        infoHeader.bitsPerPixel = 24;
        infoHeader.compression = 0;
        infoHeader.imageSize = static_cast<std::uint32_t>(pixelBytes);
        infoHeader.horizontalResolution = 2835;
        infoHeader.verticalResolution = 2835;

        std::vector<std::uint8_t> pixels(pixelBytes, 0);
        for (std::uint32_t fileY = 0; fileY < height; ++fileY)
        {
            const std::uint32_t logicalY = height - 1u - fileY;
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const Pixel pixel = pixelFactory(x, logicalY);
                const std::size_t offset = static_cast<std::size_t>(fileY) * rowBytes +
                    static_cast<std::size_t>(x) * 3u;
                pixels[offset] = pixel.blue;
                pixels[offset + 1u] = pixel.green;
                pixels[offset + 2u] = pixel.red;
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create BMP fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader),
            static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(&infoHeader),
            static_cast<std::streamsize>(sizeof(infoHeader)));
        output.write(reinterpret_cast<const char*>(pixels.data()),
            static_cast<std::streamsize>(pixels.size()));
        Require(output.good(), "Could not finish writing BMP fixture: " + path.string());
    }


    template <typename PixelFactory>
    void WriteBitmap32BiRgb(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, PixelFactory pixelFactory)
    {
        CreateDirectory(path.parent_path());

        const std::uint32_t rowBytes = width * 4u;
        const std::size_t pixelBytes = static_cast<std::size_t>(rowBytes) * height;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42;
        fileHeader.fileSize = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader) + pixelBytes);
        fileHeader.pixelOffset = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader));

        BitmapInfoHeader infoHeader{};
        infoHeader.headerSize = static_cast<std::uint32_t>(sizeof(BitmapInfoHeader));
        infoHeader.width = static_cast<std::int32_t>(width);
        infoHeader.height = static_cast<std::int32_t>(height);
        infoHeader.planes = 1;
        infoHeader.bitsPerPixel = 32;
        infoHeader.compression = 0; // BI_RGB: the high byte is reserved, not alpha.
        infoHeader.imageSize = static_cast<std::uint32_t>(pixelBytes);
        infoHeader.horizontalResolution = 2835;
        infoHeader.verticalResolution = 2835;

        std::vector<std::uint8_t> pixels(pixelBytes, 0);
        for (std::uint32_t fileY = 0; fileY < height; ++fileY)
        {
            const std::uint32_t logicalY = height - 1u - fileY;
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const Pixel pixel = pixelFactory(x, logicalY);
                const std::size_t offset = static_cast<std::size_t>(fileY) * rowBytes +
                    static_cast<std::size_t>(x) * 4u;
                pixels[offset] = pixel.blue;
                pixels[offset + 1u] = pixel.green;
                pixels[offset + 2u] = pixel.red;
                pixels[offset + 3u] = pixel.alpha; // Deliberately non-constant reserved byte.
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create 32-bit BI_RGB BMP fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader),
            static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(&infoHeader),
            static_cast<std::streamsize>(sizeof(infoHeader)));
        output.write(reinterpret_cast<const char*>(pixels.data()),
            static_cast<std::streamsize>(pixels.size()));
        Require(output.good(), "Could not finish writing 32-bit BI_RGB BMP fixture: " + path.string());
    }


    template <typename PixelFactory>
    void WriteBitmap32RgbReserved(const std::filesystem::path& path,
        std::uint32_t width, std::uint32_t height, PixelFactory pixelFactory)
    {
        CreateDirectory(path.parent_path());
        const std::uint32_t rowBytes = width * 4u;
        const std::size_t pixelBytes = static_cast<std::size_t>(rowBytes) * height;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42;
        fileHeader.pixelOffset = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + sizeof(BitmapInfoHeader));
        fileHeader.fileSize = static_cast<std::uint32_t>(fileHeader.pixelOffset + pixelBytes);

        BitmapInfoHeader infoHeader{};
        infoHeader.headerSize = static_cast<std::uint32_t>(sizeof(BitmapInfoHeader));
        infoHeader.width = static_cast<std::int32_t>(width);
        infoHeader.height = static_cast<std::int32_t>(height);
        infoHeader.planes = 1;
        infoHeader.bitsPerPixel = 32;
        infoHeader.compression = 0; // BI_RGB: the high byte is reserved, not alpha.
        infoHeader.imageSize = static_cast<std::uint32_t>(pixelBytes);
        infoHeader.horizontalResolution = 2835;
        infoHeader.verticalResolution = 2835;

        std::vector<std::uint8_t> pixels(pixelBytes, 0);
        for (std::uint32_t fileY = 0; fileY < height; ++fileY)
        {
            const std::uint32_t logicalY = height - 1u - fileY;
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const Pixel pixel = pixelFactory(x, logicalY);
                const std::size_t offset = static_cast<std::size_t>(fileY) * rowBytes +
                    static_cast<std::size_t>(x) * 4u;
                pixels[offset] = pixel.blue;
                pixels[offset + 1u] = pixel.green;
                pixels[offset + 2u] = pixel.red;
                pixels[offset + 3u] = pixel.alpha;
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create 32-bit BI_RGB BMP fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader),
            static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(&infoHeader),
            static_cast<std::streamsize>(sizeof(infoHeader)));
        output.write(reinterpret_cast<const char*>(pixels.data()),
            static_cast<std::streamsize>(pixels.size()));
        Require(output.good(), "Could not finish writing 32-bit BI_RGB BMP fixture: " + path.string());
    }

    template <typename PixelFactory>
    void WriteBitmap32AlphaBitfields(const std::filesystem::path& path,
        std::uint32_t width, std::uint32_t height, PixelFactory pixelFactory)
    {
        CreateDirectory(path.parent_path());

        const std::uint32_t rowBytes = width * 4u;
        const std::size_t pixelBytes = static_cast<std::size_t>(rowBytes) * height;
        constexpr std::uint32_t dibHeaderSize = 108u;

        BitmapFileHeader fileHeader{};
        fileHeader.signature = 0x4D42;
        fileHeader.pixelOffset = static_cast<std::uint32_t>(
            sizeof(BitmapFileHeader) + dibHeaderSize);
        fileHeader.fileSize = static_cast<std::uint32_t>(fileHeader.pixelOffset + pixelBytes);

        // BITMAPV4HEADER with explicit RGBA masks. BI_BITFIELDS is valid here
        // because the fourth mask is embedded in the 108-byte V4 header.
        std::array<std::uint8_t, dibHeaderSize> dibHeader{};
        const auto writeU16 = [&](std::size_t offset, std::uint16_t value)
        {
            dibHeader[offset] = static_cast<std::uint8_t>(value & 0xFFu);
            dibHeader[offset + 1u] = static_cast<std::uint8_t>((value >> 8) & 0xFFu);
        };
        const auto writeU32 = [&](std::size_t offset, std::uint32_t value)
        {
            for (unsigned int byte = 0; byte < 4u; ++byte)
                dibHeader[offset + byte] = static_cast<std::uint8_t>((value >> (byte * 8u)) & 0xFFu);
        };

        writeU32(0u, dibHeaderSize);
        writeU32(4u, width);
        writeU32(8u, height);
        writeU16(12u, 1u);  // Planes.
        writeU16(14u, 32u); // Bits per pixel.
        writeU32(16u, 3u);  // BI_BITFIELDS.
        writeU32(20u, static_cast<std::uint32_t>(pixelBytes));
        writeU32(24u, 2835u);
        writeU32(28u, 2835u);
        writeU32(40u, 0x00FF0000u); // Red mask.
        writeU32(44u, 0x0000FF00u); // Green mask.
        writeU32(48u, 0x000000FFu); // Blue mask.
        writeU32(52u, 0xFF000000u); // Alpha mask.
        writeU32(56u, 0x73524742u); // LCS_sRGB.

        std::vector<std::uint8_t> pixels(pixelBytes, 0);
        for (std::uint32_t fileY = 0; fileY < height; ++fileY)
        {
            const std::uint32_t logicalY = height - 1u - fileY;
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const Pixel pixel = pixelFactory(x, logicalY);
                const std::size_t offset = static_cast<std::size_t>(fileY) * rowBytes +
                    static_cast<std::size_t>(x) * 4u;
                pixels[offset] = pixel.blue;
                pixels[offset + 1u] = pixel.green;
                pixels[offset + 2u] = pixel.red;
                pixels[offset + 3u] = pixel.alpha;
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create 32-bit BI_BITFIELDS BMP fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(&fileHeader),
            static_cast<std::streamsize>(sizeof(fileHeader)));
        output.write(reinterpret_cast<const char*>(dibHeader.data()),
            static_cast<std::streamsize>(dibHeader.size()));
        output.write(reinterpret_cast<const char*>(pixels.data()),
            static_cast<std::streamsize>(pixels.size()));
        Require(output.good(), "Could not finish writing 32-bit BI_BITFIELDS BMP fixture: " + path.string());
    }

    static void AppendLittleEndian16(std::vector<std::uint8_t>& target, std::uint16_t value)
    {
        target.push_back(static_cast<std::uint8_t>(value & 0xFFu));
        target.push_back(static_cast<std::uint8_t>((value >> 8) & 0xFFu));
    }

    static void AppendLittleEndian32(std::vector<std::uint8_t>& target, std::uint32_t value)
    {
        target.push_back(static_cast<std::uint8_t>(value & 0xFFu));
        target.push_back(static_cast<std::uint8_t>((value >> 8) & 0xFFu));
        target.push_back(static_cast<std::uint8_t>((value >> 16) & 0xFFu));
        target.push_back(static_cast<std::uint8_t>((value >> 24) & 0xFFu));
    }

    template <typename PixelFactory>
    void WriteTga32(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, PixelFactory pixelFactory,
        bool rightOrigin = false, unsigned int interleaveMode = 0u)
    {
        Require(width > 0 && width <= 65535u && height > 0 && height <= 65535u,
            "TGA fixture dimensions are outside the 16-bit format range.");
        Require(interleaveMode <= 2u, "TGA interleave mode must be none, two-way, or four-way.");
        CreateDirectory(path.parent_path());

        std::array<std::uint8_t, 18> header{};
        header[2] = 2; // Uncompressed true-color image.
        header[12] = static_cast<std::uint8_t>(width & 0xFFu);
        header[13] = static_cast<std::uint8_t>((width >> 8) & 0xFFu);
        header[14] = static_cast<std::uint8_t>(height & 0xFFu);
        header[15] = static_cast<std::uint8_t>((height >> 8) & 0xFFu);
        header[16] = 32;
        header[17] = static_cast<std::uint8_t>(
            0x28u | (rightOrigin ? 0x10u : 0u) | (interleaveMode << 6));

        std::vector<std::uint32_t> fileRows;
        const std::uint32_t interleaveStep = interleaveMode == 0u ? 1u :
            (interleaveMode == 1u ? 2u : 4u);
        for (std::uint32_t pass = 0; pass < interleaveStep; ++pass)
        {
            for (std::uint32_t y = pass; y < height; y += interleaveStep)
                fileRows.push_back(y);
        }
        Require(fileRows.size() == height, "TGA interleaved row map is invalid.");

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create TGA fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(header.data()),
            static_cast<std::streamsize>(header.size()));
        for (const std::uint32_t logicalY : fileRows)
        {
            for (std::uint32_t fileX = 0; fileX < width; ++fileX)
            {
                const std::uint32_t logicalX = rightOrigin ? width - 1u - fileX : fileX;
                const Pixel pixel = pixelFactory(logicalX, logicalY);
                const std::uint8_t bgra[4] = {
                    pixel.blue, pixel.green, pixel.red, pixel.alpha
                };
                output.write(reinterpret_cast<const char*>(bgra), 4);
            }
        }
        Require(output.good(), "Could not finish writing TGA fixture: " + path.string());
    }

    template <typename IsTransparent>
    void WriteTga16(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, IsTransparent isTransparent)
    {
        Require(width > 0 && width <= 65535u && height > 0 && height <= 65535u,
            "TGA 16-bit fixture dimensions are outside the 16-bit format range.");
        CreateDirectory(path.parent_path());

        std::array<std::uint8_t, 18> header{};
        header[2] = 2; // Uncompressed true-color image.
        header[12] = static_cast<std::uint8_t>(width & 0xFFu);
        header[13] = static_cast<std::uint8_t>((width >> 8) & 0xFFu);
        header[14] = static_cast<std::uint8_t>(height & 0xFFu);
        header[15] = static_cast<std::uint8_t>((height >> 8) & 0xFFu);
        header[16] = 16;
        header[17] = 0x21; // Top-left origin and one alpha bit.

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create 16-bit TGA fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(header.data()),
            static_cast<std::streamsize>(header.size()));
        for (std::uint32_t y = 0; y < height; ++y)
        {
            for (std::uint32_t x = 0; x < width; ++x)
            {
                // White RGB555. The high bit is one for opaque and zero for transparent.
                const std::uint16_t packed = static_cast<std::uint16_t>(
                    0x7FFFu | (isTransparent(x, y) ? 0u : 0x8000u));
                const std::uint8_t bytes[2] = {
                    static_cast<std::uint8_t>(packed & 0xFFu),
                    static_cast<std::uint8_t>((packed >> 8) & 0xFFu)
                };
                output.write(reinterpret_cast<const char*>(bytes), 2);
            }
        }
        Require(output.good(), "Could not finish writing 16-bit TGA fixture: " + path.string());
    }

    template <typename IsTransparent>
    void WriteTgaColorMapped16(const std::filesystem::path& path,
        std::uint32_t width, std::uint32_t height, IsTransparent isTransparent)
    {
        Require(width > 0 && width <= 65535u && height > 0 && height <= 65535u,
            "TGA color-map fixture dimensions are outside the 16-bit format range.");
        CreateDirectory(path.parent_path());

        std::array<std::uint8_t, 18> header{};
        header[1] = 1; // Color map present.
        header[2] = 1; // Uncompressed color-mapped image.
        header[3] = 10; // Nonzero first palette index tests index-base handling.
        header[4] = 0;
        header[5] = 2; // Two palette entries.
        header[6] = 0;
        header[7] = 32; // BGRA palette entries.
        header[12] = static_cast<std::uint8_t>(width & 0xFFu);
        header[13] = static_cast<std::uint8_t>((width >> 8) & 0xFFu);
        header[14] = static_cast<std::uint8_t>(height & 0xFFu);
        header[15] = static_cast<std::uint8_t>((height >> 8) & 0xFFu);
        header[16] = 16; // 16-bit palette indices.
        header[17] = 0x28; // Top-left origin and eight alpha bits.

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create TGA color-map fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(header.data()),
            static_cast<std::streamsize>(header.size()));

        const std::uint8_t transparentWhite[4] = { 255u, 255u, 255u, 0u };
        const std::uint8_t opaqueWhite[4] = { 255u, 255u, 255u, 255u };
        output.write(reinterpret_cast<const char*>(transparentWhite), 4);
        output.write(reinterpret_cast<const char*>(opaqueWhite), 4);

        for (std::uint32_t y = 0; y < height; ++y)
        {
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const std::uint16_t index = static_cast<std::uint16_t>(
                    isTransparent(x, y) ? 10u : 11u);
                const std::uint8_t bytes[2] = {
                    static_cast<std::uint8_t>(index & 0xFFu),
                    static_cast<std::uint8_t>((index >> 8) & 0xFFu)
                };
                output.write(reinterpret_cast<const char*>(bytes), 2);
            }
        }
        Require(output.good(), "Could not finish writing TGA color-map fixture: " + path.string());
    }

    template <typename PixelFactory>
    void WriteTga32Rle(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, PixelFactory pixelFactory, bool rawPackets = false)
    {
        Require(width > 0 && width <= 128u && height > 0 && height <= 65535u,
            "TGA RLE fixture dimensions are outside the supported test range.");
        CreateDirectory(path.parent_path());

        std::array<std::uint8_t, 18> header{};
        header[2] = 10; // RLE true-color image.
        header[12] = static_cast<std::uint8_t>(width & 0xFFu);
        header[13] = static_cast<std::uint8_t>((width >> 8) & 0xFFu);
        header[14] = static_cast<std::uint8_t>(height & 0xFFu);
        header[15] = static_cast<std::uint8_t>((height >> 8) & 0xFFu);
        header[16] = 32;
        header[17] = 0x28; // Top-left origin and eight attribute/alpha bits.

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create TGA RLE fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(header.data()),
            static_cast<std::streamsize>(header.size()));

        // One packet per row exercises both repeated and raw packet expansion.
        for (std::uint32_t y = 0; y < height; ++y)
        {
            const std::uint8_t packetHeader = static_cast<std::uint8_t>(
                (rawPackets ? 0x00u : 0x80u) | (width - 1u));
            output.put(static_cast<char>(packetHeader));
            if (rawPackets)
            {
                for (std::uint32_t x = 0; x < width; ++x)
                {
                    const Pixel pixel = pixelFactory(x, y);
                    const std::uint8_t bgra[4] = {
                        pixel.blue, pixel.green, pixel.red, pixel.alpha
                    };
                    output.write(reinterpret_cast<const char*>(bgra), 4);
                }
            }
            else
            {
                const Pixel pixel = pixelFactory(0, y);
                const std::uint8_t bgra[4] = {
                    pixel.blue, pixel.green, pixel.red, pixel.alpha
                };
                output.write(reinterpret_cast<const char*>(bgra), 4);
            }
        }
        Require(output.good(), "Could not finish writing TGA RLE fixture: " + path.string());
    }

    static void AppendDdsHeader(std::vector<std::uint8_t>& dds,
        std::uint32_t width, std::uint32_t height, std::uint32_t flags,
        std::uint32_t pitchOrLinearSize, std::uint32_t pixelFlags,
        std::uint32_t fourcc, std::uint32_t rgbBitCount,
        std::uint32_t redMask, std::uint32_t greenMask,
        std::uint32_t blueMask, std::uint32_t alphaMask)
    {
        dds.push_back('D');
        dds.push_back('D');
        dds.push_back('S');
        dds.push_back(' ');
        AppendLittleEndian32(dds, 124u);
        AppendLittleEndian32(dds, flags);
        AppendLittleEndian32(dds, height);
        AppendLittleEndian32(dds, width);
        AppendLittleEndian32(dds, pitchOrLinearSize);
        AppendLittleEndian32(dds, 0u); // Depth.
        AppendLittleEndian32(dds, 0u); // Mipmap count.
        for (int i = 0; i < 11; ++i)
            AppendLittleEndian32(dds, 0u);

        AppendLittleEndian32(dds, 32u); // Pixel format size.
        AppendLittleEndian32(dds, pixelFlags);
        AppendLittleEndian32(dds, fourcc);
        AppendLittleEndian32(dds, rgbBitCount);
        AppendLittleEndian32(dds, redMask);
        AppendLittleEndian32(dds, greenMask);
        AppendLittleEndian32(dds, blueMask);
        AppendLittleEndian32(dds, alphaMask);

        AppendLittleEndian32(dds, 0x1000u); // DDSCAPS_TEXTURE.
        AppendLittleEndian32(dds, 0u);
        AppendLittleEndian32(dds, 0u);
        AppendLittleEndian32(dds, 0u);
        AppendLittleEndian32(dds, 0u);
    }

    template <typename PixelFactory>
    void WriteDdsRgba32(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, PixelFactory pixelFactory,
        bool swizzledMasks = false, std::uint32_t rowPadding = 0)
    {
        CreateDirectory(path.parent_path());
        const std::uint32_t rowBytes = width * 4u + rowPadding;
        std::vector<std::uint8_t> dds;
        dds.reserve(128u + static_cast<std::size_t>(rowBytes) * height);
        const std::uint32_t redMask = swizzledMasks ? 0x000000FFu : 0x00FF0000u;
        const std::uint32_t greenMask = 0x0000FF00u;
        const std::uint32_t blueMask = swizzledMasks ? 0x00FF0000u : 0x000000FFu;
        AppendDdsHeader(dds, width, height, 0x100Fu, rowBytes, 0x41u, 0u,
            32u, redMask, greenMask, blueMask, 0xFF000000u);

        for (std::uint32_t y = 0; y < height; ++y)
        {
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const Pixel pixel = pixelFactory(x, y);
                if (swizzledMasks)
                {
                    dds.push_back(pixel.red);
                    dds.push_back(pixel.green);
                    dds.push_back(pixel.blue);
                }
                else
                {
                    dds.push_back(pixel.blue);
                    dds.push_back(pixel.green);
                    dds.push_back(pixel.red);
                }
                dds.push_back(pixel.alpha);
            }
            dds.insert(dds.end(), rowPadding, 0u);
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create uncompressed DDS fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(dds.data()),
            static_cast<std::streamsize>(dds.size()));
        Require(output.good(), "Could not finish writing uncompressed DDS fixture: " + path.string());
    }

    template <typename IsTransparent>
    void WriteDdsDxt1(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, IsTransparent isTransparent, bool fourColorOpaque = false)
    {
        Require(width % 4u == 0u && height % 4u == 0u,
            "DXT1 fixture dimensions must be divisible by four.");
        CreateDirectory(path.parent_path());
        const std::uint32_t blockCount = (width / 4u) * (height / 4u);
        std::vector<std::uint8_t> dds;
        dds.reserve(128u + static_cast<std::size_t>(blockCount) * 8u);
        const std::uint32_t linearSize = blockCount * 8u;
        AppendDdsHeader(dds, width, height, 0x80007u, linearSize, 0x4u,
            0x31545844u, 0u, 0u, 0u, 0u, 0u);

        for (std::uint32_t by = 0; by < height; by += 4u)
        {
            for (std::uint32_t bx = 0; bx < width; bx += 4u)
            {
                std::uint32_t indices = 0u;
                for (std::uint32_t y = 0; y < 4u; ++y)
                {
                    for (std::uint32_t x = 0; x < 4u; ++x)
                    {
                        const std::uint32_t code = fourColorOpaque ? 3u :
                            (isTransparent(bx + x, by + y) ? 3u : 2u);
                        indices |= code << ((y * 4u + x) * 2u);
                    }
                }
                AppendLittleEndian16(dds, static_cast<std::uint16_t>(fourColorOpaque ? 0xFFFFu : 0u));
                AppendLittleEndian16(dds, 0u);
                AppendLittleEndian32(dds, indices);
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create DXT1 DDS fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(dds.data()),
            static_cast<std::streamsize>(dds.size()));
        Require(output.good(), "Could not finish writing DXT1 DDS fixture: " + path.string());
    }

    template <typename IsTransparent>
    void WriteDdsDxt3(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, IsTransparent isTransparent)
    {
        Require(width % 4u == 0u && height % 4u == 0u,
            "DXT3 fixture dimensions must be divisible by four.");
        CreateDirectory(path.parent_path());
        const std::uint32_t blockCount = (width / 4u) * (height / 4u);
        std::vector<std::uint8_t> dds;
        dds.reserve(128u + static_cast<std::size_t>(blockCount) * 16u);
        const std::uint32_t linearSize = blockCount * 16u;
        AppendDdsHeader(dds, width, height, 0x80007u, linearSize, 0x4u,
            0x33545844u, 0u, 0u, 0u, 0u, 0u);

        for (std::uint32_t by = 0; by < height; by += 4u)
        {
            for (std::uint32_t bx = 0; bx < width; bx += 4u)
            {
                std::uint64_t alphaBits = 0u;
                for (std::uint32_t y = 0; y < 4u; ++y)
                {
                    for (std::uint32_t x = 0; x < 4u; ++x)
                    {
                        const std::uint64_t alpha = isTransparent(bx + x, by + y) ? 0u : 15u;
                        const unsigned int pixelIndex = y * 4u + x;
                        alphaBits |= alpha << (pixelIndex * 4u);
                    }
                }
                AppendLittleEndian32(dds, static_cast<std::uint32_t>(alphaBits & 0xFFFFFFFFu));
                AppendLittleEndian32(dds, static_cast<std::uint32_t>(alphaBits >> 32));
                AppendLittleEndian16(dds, 0u);
                AppendLittleEndian16(dds, 0u);
                AppendLittleEndian32(dds, 0u); // Every color index selects endpoint zero.
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create DXT3 DDS fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(dds.data()),
            static_cast<std::streamsize>(dds.size()));
        Require(output.good(), "Could not finish writing DXT3 DDS fixture: " + path.string());
    }

    template <typename IsTransparent>
    void WriteDdsDxt5(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, IsTransparent isTransparent)
    {
        Require(width % 4u == 0u && height % 4u == 0u,
            "DXT5 fixture dimensions must be divisible by four.");
        CreateDirectory(path.parent_path());
        const std::uint32_t blockCount = (width / 4u) * (height / 4u);
        std::vector<std::uint8_t> dds;
        dds.reserve(128u + static_cast<std::size_t>(blockCount) * 16u);
        const std::uint32_t linearSize = blockCount * 16u;
        AppendDdsHeader(dds, width, height, 0x80007u, linearSize, 0x4u,
            0x35545844u, 0u, 0u, 0u, 0u, 0u);

        for (std::uint32_t by = 0; by < height; by += 4u)
        {
            for (std::uint32_t bx = 0; bx < width; bx += 4u)
            {
                std::uint64_t alphaBits = 0u;
                for (std::uint32_t y = 0; y < 4u; ++y)
                {
                    for (std::uint32_t x = 0; x < 4u; ++x)
                    {
                        const std::uint64_t code = isTransparent(bx + x, by + y) ? 6u : 7u;
                        const unsigned int pixelIndex = y * 4u + x;
                        alphaBits |= code << (pixelIndex * 3u);
                    }
                }
                dds.push_back(0u);   // a0 <= a1 activates the explicit 0/255 entries.
                dds.push_back(255u);
                AppendLittleEndian32(dds, static_cast<std::uint32_t>(alphaBits & 0xFFFFFFFFu));
                AppendLittleEndian16(dds, static_cast<std::uint16_t>((alphaBits >> 32) & 0xFFFFu));
                AppendLittleEndian16(dds, 0u);
                AppendLittleEndian16(dds, 0u);
                AppendLittleEndian32(dds, 0u); // Every color index selects endpoint zero.
            }
        }

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create DXT5 DDS fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(dds.data()),
            static_cast<std::streamsize>(dds.size()));
        Require(output.good(), "Could not finish writing DXT5 DDS fixture: " + path.string());
    }

    void AppendBigEndian(std::vector<std::uint8_t>& target, std::uint32_t value)
    {
        target.push_back(static_cast<std::uint8_t>((value >> 24) & 0xFFu));
        target.push_back(static_cast<std::uint8_t>((value >> 16) & 0xFFu));
        target.push_back(static_cast<std::uint8_t>((value >> 8) & 0xFFu));
        target.push_back(static_cast<std::uint8_t>(value & 0xFFu));
    }

    std::uint32_t Crc32(const std::uint8_t* data, std::size_t size)
    {
        std::uint32_t crc = 0xFFFFFFFFu;
        for (std::size_t i = 0; i < size; ++i)
        {
            crc ^= data[i];
            for (unsigned int bit = 0; bit < 8u; ++bit)
                crc = (crc >> 1) ^ (0xEDB88320u & (0u - (crc & 1u)));
        }
        return ~crc;
    }

    void AppendPngChunk(std::vector<std::uint8_t>& png, const char type[4],
        const std::vector<std::uint8_t>& data)
    {
        AppendBigEndian(png, static_cast<std::uint32_t>(data.size()));

        std::vector<std::uint8_t> checksumInput;
        checksumInput.reserve(4u + data.size());
        for (unsigned int i = 0; i < 4u; ++i)
        {
            const auto character = static_cast<unsigned char>(type[i]);
            png.push_back(character);
            checksumInput.push_back(character);
        }

        png.insert(png.end(), data.begin(), data.end());
        checksumInput.insert(checksumInput.end(), data.begin(), data.end());
        AppendBigEndian(png, Crc32(checksumInput.data(), checksumInput.size()));
    }

    template <typename PixelFactory>
    void WritePng(const std::filesystem::path& path, std::uint32_t width,
        std::uint32_t height, PixelFactory pixelFactory)
    {
        CreateDirectory(path.parent_path());

        // RGBA PNG with zlib stored DEFLATE blocks; alpha defaults to 255
        // for fixtures which only specify RGB.
        std::vector<std::uint8_t> raw;
        raw.reserve((static_cast<std::size_t>(width) * 4u + 1u) * height);
        for (std::uint32_t y = 0; y < height; ++y)
        {
            raw.push_back(0);
            for (std::uint32_t x = 0; x < width; ++x)
            {
                const Pixel pixel = pixelFactory(x, y);
                raw.push_back(pixel.red);
                raw.push_back(pixel.green);
                raw.push_back(pixel.blue);
                raw.push_back(pixel.alpha);
            }
        }

        std::vector<std::uint8_t> zlib;
        zlib.push_back(0x78);
        zlib.push_back(0x01);
        std::size_t offset = 0;
        while (offset < raw.size())
        {
            const std::size_t blockSize = std::min<std::size_t>(65535u, raw.size() - offset);
            const bool finalBlock = offset + blockSize == raw.size();
            zlib.push_back(finalBlock ? 0x01 : 0x00);

            const auto length = static_cast<std::uint16_t>(blockSize);
            const auto inverseLength = static_cast<std::uint16_t>(~length);
            zlib.push_back(static_cast<std::uint8_t>(length & 0xFFu));
            zlib.push_back(static_cast<std::uint8_t>((length >> 8) & 0xFFu));
            zlib.push_back(static_cast<std::uint8_t>(inverseLength & 0xFFu));
            zlib.push_back(static_cast<std::uint8_t>((inverseLength >> 8) & 0xFFu));
            zlib.insert(zlib.end(), raw.begin() + static_cast<std::ptrdiff_t>(offset),
                raw.begin() + static_cast<std::ptrdiff_t>(offset + blockSize));
            offset += blockSize;
        }

        std::uint32_t adlerA = 1u;
        std::uint32_t adlerB = 0u;
        for (const std::uint8_t value : raw)
        {
            adlerA = (adlerA + value) % 65521u;
            adlerB = (adlerB + adlerA) % 65521u;
        }
        AppendBigEndian(zlib, (adlerB << 16) | adlerA);

        std::vector<std::uint8_t> png = {
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A
        };

        std::vector<std::uint8_t> header;
        AppendBigEndian(header, width);
        AppendBigEndian(header, height);
        header.push_back(8);
        header.push_back(6); // truecolour RGBA
        header.push_back(0);
        header.push_back(0);
        header.push_back(0);
        AppendPngChunk(png, "IHDR", header);
        AppendPngChunk(png, "IDAT", zlib);
        AppendPngChunk(png, "IEND", std::vector<std::uint8_t>{});

        std::ofstream output(path, std::ios::binary | std::ios::trunc);
        Require(output.is_open(), "Could not create PNG fixture: " + path.string());
        output.write(reinterpret_cast<const char*>(png.data()),
            static_cast<std::streamsize>(png.size()));
        Require(output.good(), "Could not finish writing PNG fixture: " + path.string());
    }

    Pixel Grey(std::uint8_t value)
    {
        return Pixel{ value, value, value };
    }

    Pixel TexturePixel(std::uint32_t x, std::uint32_t y)
    {
        static constexpr std::array<std::uint8_t, 4> values = { 64, 96, 160, 192 };
        const std::uint32_t cellX = x / 4u;
        const std::uint32_t cellY = y / 4u;
        const std::uint32_t groupX = cellX / 2u;
        const std::uint32_t groupY = cellY / 2u;
        const std::uint32_t localIndex = (cellX & 1u) + ((cellY & 1u) * 2u);
        const std::uint32_t hash = groupX * 73856093u ^
            groupY * 19349663u ^ (groupX * groupY * 83492791u);
        const std::uint32_t shift = hash & 3u;
        const bool reverse = ((hash >> 2) & 1u) != 0u;
        const std::uint32_t index = reverse ? (3u - localIndex) : localIndex;
        const std::uint8_t value = values[(index + shift) & 3u];
        return Grey(value);
    }

    Pixel LowContrastPixel(std::uint32_t x, std::uint32_t y)
    {
        const std::uint32_t cellX = x / 4u;
        const std::uint32_t cellY = y / 4u;
        return Grey(((cellX + cellY) & 1u) == 0u ? 123u : 133u);
    }

    Pixel ChromaOnly(Pixel pixel)
    {
        return Pixel{
            static_cast<std::uint8_t>(pixel.red + 59u),
            static_cast<std::uint8_t>(pixel.green - 30u),
            pixel.blue,
            pixel.alpha
        };
    }

    Pixel Invert(Pixel pixel)
    {
        return Grey(static_cast<std::uint8_t>(256u - pixel.red));
    }

    Pixel ShiftedTexturePixel(std::uint32_t x, std::uint32_t y)
    {
        constexpr std::uint32_t shift = 16u;
        if (x < shift || y < shift)
            return Grey(128);
        return TexturePixel(x - shift, y - shift);
    }

    Pixel AlphaStripePixel(std::uint32_t x, std::uint32_t y)
    {
        Pixel pixel = TexturePixel(x, y);
        // Two source pixels per stripe become one alpha-thumbnail pixel.
        pixel.alpha = ((x / 2u) & 1u) == 0u ? 0u : 255u;
        return pixel;
    }

    Pixel NegativeShiftedAlphaStripePixel(std::uint32_t x, std::uint32_t y)
    {
        constexpr std::uint32_t shift = 16u;
        if (x + shift >= 128u)
            return Grey(128);
        return AlphaStripePixel(x + shift, y);
    }

    void WritePair(const std::filesystem::path& root, const std::string& firstName,
        const std::string& secondName)
    {
        WriteBitmap(root / L"first" / firstName, 128, 128, TexturePixel);
        WriteBitmap(root / L"second" / secondName, 128, 128, TexturePixel);
    }

    void ConfigureEngine(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& searchDirectory,
        adAlgorithmComparing algorithm, double threshold,
        bool shiftedImage, bool compareSameFileName, int ignoreFrameWidth = 0,
        bool includeDecoderFormats = false)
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
        searchOptions.PNG = TRUE;
        searchOptions.TIFF = FALSE;
        searchOptions.EMF = FALSE;
        searchOptions.WMF = FALSE;
        searchOptions.EXIF = FALSE;
        searchOptions.ICON = FALSE;
        searchOptions.JP2 = FALSE;
        searchOptions.PSD = FALSE;
        searchOptions.DDS = includeDecoderFormats ? TRUE : FALSE;
        searchOptions.TGA = includeDecoderFormats ? TRUE : FALSE;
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
        compareOptions.shiftedImage = shiftedImage ? TRUE : FALSE;
        compareOptions.sizeControl = TRUE;
        compareOptions.typeControl = FALSE;
        compareOptions.ratioControl = FALSE;
        compareOptions.thresholdDifference = threshold;
        compareOptions.compareInsideOneFolder = TRUE;
        compareOptions.compareInsideOneSearchPath = TRUE;
        compareOptions.algorithmComparing = algorithm;
        compareOptions.skipHardlinks = FALSE;
        compareOptions.compareSameFileName = compareSameFileName ? TRUE : FALSE;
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
        advancedOptions.ignoreFrameWidth = ignoreFrameWidth;
        advancedOptions.resultCountMax = 1000;
        Require(api.optionsSet(engine, AD_OPTIONS_ADVANCED, &advancedOptions) == AD_OK,
            "adOptionsSet(AD_OPTIONS_ADVANCED) failed.");

        Require(api.pathSetW(engine, AD_PATH_IGNORE, nullptr, 0) == AD_OK,
            "Could not clear ignored paths.");

        const std::wstring searchPath = searchDirectory.wstring();
        Require(!searchPath.empty() && searchPath.size() + 1u <= MAX_PATH_EX,
            "Algorithm fixture path is empty or exceeds MAX_PATH_EX.");
        adPathWSF searchPaths[1]{};
        std::wmemcpy(searchPaths[0], searchPath.c_str(), searchPath.size() + 1u);
        searchPaths[0][MAX_PATH_EX] = TRUE;
        Require(api.pathWithSubFolderSetW(engine, AD_PATH_SEARCH, searchPaths, 1) == AD_OK,
            "Could not set the recursive algorithm fixture search path.");
    }

    adStatistic RunSearch(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& searchDirectory,
        adAlgorithmComparing algorithm, double threshold,
        bool shiftedImage, bool compareSameFileName,
        adSize expectedImages, adSize expectedPairs,
        const std::string& label, int ignoreFrameWidth = 0,
        bool includeDecoderFormats = false)
    {
        static std::size_t runNumber = 0;
        const std::filesystem::path isolatedDirectory =
            searchDirectory.parent_path() /
            (searchDirectory.filename().wstring() + L"-run-" +
                std::to_wstring(++runNumber));
        std::error_code copyError;
        std::filesystem::remove_all(isolatedDirectory, copyError);
        Require(!copyError, "Could not clear the isolated fixture directory: " +
            isolatedDirectory.string() + " (" + copyError.message() + ")");
        std::filesystem::copy(searchDirectory, isolatedDirectory,
            std::filesystem::copy_options::recursive, copyError);
        Require(!copyError, "Could not isolate the fixture directory: " +
            searchDirectory.string() + " -> " + isolatedDirectory.string() +
            " (" + copyError.message() + ")");

        ConfigureEngine(api, engine, userDirectory, isolatedDirectory,
            algorithm, threshold, shiftedImage, compareSameFileName, ignoreFrameWidth, includeDecoderFormats);
        Require(api.search(engine) == AD_OK, "adSearch failed: " + label);

        adStatistic statistics{};
        Require(api.statisticGet(engine, &statistics) == AD_OK,
            "adStatisticGet failed: " + label);
        Require(statistics.searchedImageNumber == expectedImages,
            "Unexpected searched-image count for " + label + ": " +
            std::to_string(statistics.searchedImageNumber));
        Require(statistics.collectedImageNumber == expectedImages,
            "Unexpected collected-image count for " + label + ": " +
            std::to_string(statistics.collectedImageNumber));
        Require(statistics.duplImagePairNumber == expectedPairs,
            "Unexpected duplicate-pair count for " + label + ": expected " +
            std::to_string(expectedPairs) + ", got " +
            std::to_string(statistics.duplImagePairNumber));

        std::cout << "PASS " << label << ": searched=" << statistics.searchedImageNumber
            << ", compared=" << statistics.comparedImageNumber
            << ", duplicatePairs=" << statistics.duplImagePairNumber << '\n';
        return statistics;
    }

    void RunExactDuplicateTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        struct AlgorithmCase
        {
            adAlgorithmComparing algorithm;
            double threshold;
            const char* name;
        };

        const std::array<AlgorithmCase, 5> cases = {{
            { AD_COMPARING_SQUARED_SUM, 1.0, "SquaredSum exact duplicate" },
            { AD_COMPARING_SSIM, 1.0, "SSIM exact duplicate" },
            { AD_COMPARING_LOCAL_COLOR, 4.0, "LocalColor exact duplicate" },
            { AD_COMPARING_BLOCK_SSIM, 1.0, "BlockSSIM exact duplicate" },
            { AD_COMPARING_HYBRID, 4.0, "Hybrid exact duplicate" }
        }};

        for (const AlgorithmCase& test : cases)
        {
            const std::filesystem::path directory = root / test.name;
            WritePair(directory, "image_a.bmp", "image_b.bmp");
            RunSearch(api, engine, userDirectory, directory, test.algorithm,
                test.threshold, false, false, 2, 1, test.name);
        }
    }

    void RunLocalColorTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        const std::filesystem::path fullImageDirectory = root / L"local-color-chroma";
        WriteBitmap(fullImageDirectory / L"first" / L"neutral.bmp", 128, 128, TexturePixel);
        WriteBitmap(fullImageDirectory / L"second" / L"chroma.bmp", 128, 128,
            [](std::uint32_t x, std::uint32_t y) { return ChromaOnly(TexturePixel(x, y)); });
        RunSearch(api, engine, userDirectory, fullImageDirectory,
            AD_COMPARING_LOCAL_COLOR, 4.0, false, false, 2, 0,
            "LocalColor rejects luminance-matched RGB change");

        const std::filesystem::path localPatchDirectory = root / L"local-color-patch";
        WriteBitmap(localPatchDirectory / L"first" / L"base.bmp", 128, 128, TexturePixel);
        WriteBitmap(localPatchDirectory / L"second" / L"local-change.bmp", 128, 128,
            [](std::uint32_t x, std::uint32_t y)
            {
                Pixel pixel = TexturePixel(x, y);
                if (x < 16u && y < 16u)
                    pixel = ChromaOnly(pixel);
                return pixel;
            });
        RunSearch(api, engine, userDirectory, localPatchDirectory,
            AD_COMPARING_LOCAL_COLOR, 4.0, false, false, 2, 0,
            "LocalColor detects a localized RGB change");
    }

    void RunBlockSsimTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        const std::filesystem::path localizedDirectory = root / L"block-ssim-localized";
        WriteBitmap(localizedDirectory / L"first" / L"base.bmp", 128, 128, TexturePixel);
        WriteBitmap(localizedDirectory / L"second" / L"changed.bmp", 128, 128,
            [](std::uint32_t x, std::uint32_t y)
            {
                const Pixel pixel = TexturePixel(x, y);
                return (x < 32u && y < 32u) ? Invert(pixel) : pixel;
            });

        RunSearch(api, engine, userDirectory, localizedDirectory,
            AD_COMPARING_SSIM, 16.0, false, false, 2, 1,
            "SSIM accepts the localized-change control pair");
        RunSearch(api, engine, userDirectory, localizedDirectory,
            AD_COMPARING_BLOCK_SSIM, 16.0, false, false, 2, 0,
            "BlockSSIM rejects a localized structural change");

        const std::filesystem::path shiftedDirectory = root / L"block-ssim-shifted";
        WriteBitmap(shiftedDirectory / L"first" / L"original.bmp", 128, 128, TexturePixel);
        WriteBitmap(shiftedDirectory / L"second" / L"translated.bmp", 128, 128, ShiftedTexturePixel);
        RunSearch(api, engine, userDirectory, shiftedDirectory,
            AD_COMPARING_BLOCK_SSIM, 2.0, false, false, 2, 0,
            "BlockSSIM without shift compensation");
        RunSearch(api, engine, userDirectory, shiftedDirectory,
            AD_COMPARING_BLOCK_SSIM, 2.0, true, false, 2, 1,
            "BlockSSIM with horizontal and vertical shift compensation");
    }

    void RunHybridTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        const std::filesystem::path chromaDirectory = root / L"hybrid-chroma";
        WriteBitmap(chromaDirectory / L"first" / L"neutral.bmp", 128, 128, TexturePixel);
        WriteBitmap(chromaDirectory / L"second" / L"chroma.bmp", 128, 128,
            [](std::uint32_t x, std::uint32_t y) { return ChromaOnly(TexturePixel(x, y)); });
        RunSearch(api, engine, userDirectory, chromaDirectory,
            AD_COMPARING_HYBRID, 5.0, false, false, 2, 0,
            "Hybrid rejects RGB differences with matched luminance");

        const std::filesystem::path grayGateDirectory = root / L"hybrid-gray-gate";
        WriteBitmap(grayGateDirectory / L"first" / L"low-contrast.bmp", 128, 128, LowContrastPixel);
        WriteBitmap(grayGateDirectory / L"second" / L"inverted-low-contrast.bmp", 128, 128,
            [](std::uint32_t x, std::uint32_t y) { return Invert(LowContrastPixel(x, y)); });
        RunSearch(api, engine, userDirectory, grayGateDirectory,
            AD_COMPARING_LOCAL_COLOR, 16.0, false, false, 2, 1,
            "LocalColor control accepts RGB differences below its block threshold");
        RunSearch(api, engine, userDirectory, grayGateDirectory,
            AD_COMPARING_HYBRID, 16.0, false, false, 2, 0,
            "Hybrid rejects a pair that fails its grayscale SSIM gate");

        const std::filesystem::path shiftedDirectory = root / L"hybrid-shifted";
        WriteBitmap(shiftedDirectory / L"first" / L"original.bmp", 128, 128, TexturePixel);
        WriteBitmap(shiftedDirectory / L"second" / L"translated.bmp", 128, 128, ShiftedTexturePixel);
        RunSearch(api, engine, userDirectory, shiftedDirectory,
            AD_COMPARING_HYBRID, 2.0, true, false, 2, 0,
            "Hybrid does not apply grayscale-only shift compensation");
    }

    void RunSameFilenameTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        const std::filesystem::path caseDirectory = root / L"same-name-case";
        WriteBitmap(caseDirectory / L"folder-a" / L"Photo.BMP", 128, 128, TexturePixel);
        WriteBitmap(caseDirectory / L"folder-b" / L"photo.bmp", 128, 128, TexturePixel);
        RunSearch(api, engine, userDirectory, caseDirectory,
            AD_COMPARING_SSIM, 1.0, false, true, 2, 1,
            "Same filename is case-insensitive and ignores directories");

        const std::filesystem::path extensionDirectory = root / L"same-name-extension";
        WriteBitmap(extensionDirectory / L"folder-a" / L"photo.bmp", 128, 128, TexturePixel);
        WritePng(extensionDirectory / L"folder-b" / L"photo.png", 128, 128, TexturePixel);
        RunSearch(api, engine, userDirectory, extensionDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "BMP and PNG pixel-equivalence control pair");
        RunSearch(api, engine, userDirectory, extensionDirectory,
            AD_COMPARING_SSIM, 1.0, false, true, 2, 0,
            "Same filename requires the same extension");


        const std::filesystem::path legacy32Directory = root / L"legacy-32bit-bi-rgb";
        WriteBitmap(legacy32Directory / L"first" / L"24bit.bmp", 128, 128, TexturePixel);
        WriteBitmap32BiRgb(legacy32Directory / L"second" / L"32bit-bi-rgb.bmp", 128, 128,
            [](std::uint32_t x, std::uint32_t y)
            {
                Pixel pixel = TexturePixel(x, y);
                pixel.alpha = static_cast<std::uint8_t>((x * 13u + y * 7u) & 0xFFu);
                return pixel;
            });
        RunSearch(api, engine, userDirectory, legacy32Directory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "32-bit BI_RGB BMP reserved high byte is not treated as alpha");

        const std::filesystem::path differentStemDirectory = root / L"same-name-stem";
        WriteBitmap(differentStemDirectory / L"folder-a" / L"photo_a.bmp", 128, 128, TexturePixel);
        WriteBitmap(differentStemDirectory / L"folder-b" / L"photo_b.bmp", 128, 128, TexturePixel);
        RunSearch(api, engine, userDirectory, differentStemDirectory,
            AD_COMPARING_SSIM, 1.0, false, true, 2, 0,
            "Same filename rejects a different basename");
    }


    void RunAlphaChannelTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        struct AlgorithmCase
        {
            adAlgorithmComparing algorithm;
            double threshold;
            const char* name;
        };

        const std::array<AlgorithmCase, 5> cases = {{
            { AD_COMPARING_SQUARED_SUM, 1.0, "SquaredSum rejects alpha-only change" },
            { AD_COMPARING_SSIM, 1.0, "SSIM rejects alpha-only change" },
            { AD_COMPARING_LOCAL_COLOR, 4.0, "LocalColor rejects alpha-only change" },
            { AD_COMPARING_BLOCK_SSIM, 1.0, "BlockSSIM rejects alpha-only change" },
            { AD_COMPARING_HYBRID, 4.0, "Hybrid rejects alpha-only change" }
        }};

        for (const AlgorithmCase& test : cases)
        {
            const std::filesystem::path directory =
                root / (std::string("alpha-") + test.name);
            WritePng(directory / L"first" / L"opaque.png", 128, 128, TexturePixel);
            WritePng(directory / L"second" / L"alpha-changed.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    // RGB remains byte-for-byte identical; only alpha changes.
                    if (x >= 32u && x < 64u && y >= 32u && y < 64u)
                        pixel.alpha = 0;
                    return pixel;
                });

            RunSearch(api, engine, userDirectory, directory,
                test.algorithm, test.threshold, false, false, 2, 0, test.name);
        }
    }


    void RunExtendedAlphaTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        struct AlgorithmCase
        {
            adAlgorithmComparing algorithm;
            double threshold;
            const char* name;
        };

        const std::array<AlgorithmCase, 5> cases = {{
            { AD_COMPARING_SQUARED_SUM, 1.0, "SquaredSum" },
            { AD_COMPARING_SSIM, 1.0, "SSIM" },
            { AD_COMPARING_LOCAL_COLOR, 4.0, "LocalColor" },
            { AD_COMPARING_BLOCK_SSIM, 1.0, "BlockSSIM" },
            { AD_COMPARING_HYBRID, 4.0, "Hybrid" }
        }};

        for (const AlgorithmCase& test : cases)
        {
            const std::string prefix = std::string("alpha-extended-") + test.name;


            // Pixels with alpha=0 have no visible RGB contribution. Different
            // hidden RGB values in those pixels must not prevent a match.
            const std::filesystem::path hiddenRgbDirectory = root / (prefix + "-hidden-rgb");
            WritePng(hiddenRgbDirectory / L"first" / L"reference.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    if (x >= 32u && x < 64u && y >= 32u && y < 64u)
                        pixel.alpha = 0u;
                    return pixel;
                });
            WritePng(hiddenRgbDirectory / L"second" / L"hidden-rgb-different.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    if (x >= 32u && x < 64u && y >= 32u && y < 64u)
                    {
                        pixel = Invert(pixel);
                        pixel.alpha = 0u;
                    }
                    return pixel;
                });
            RunSearch(api, engine, userDirectory, hiddenRgbDirectory,
                test.algorithm, test.threshold, false, false, 2, 1,
                prefix + " ignores hidden RGB beneath fully transparent pixels");

            // An all-zero alpha plane is a valid fully transparent PNG, not
            // evidence that the format's alpha channel is unused.
            const std::filesystem::path fullyTransparentDirectory =
                root / (prefix + "-fully-transparent");
            WritePng(fullyTransparentDirectory / L"first" / L"transparent-a.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    pixel.alpha = 0u;
                    return pixel;
                });
            WritePng(fullyTransparentDirectory / L"second" / L"transparent-b.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = Invert(TexturePixel(x, y));
                    pixel.alpha = 0u;
                    return pixel;
                });
            RunSearch(api, engine, userDirectory, fullyTransparentDirectory,
                test.algorithm, test.threshold, false, false, 2, 1,
                prefix + " treats an all-zero PNG alpha plane as transparency");

            const std::filesystem::path partialDirectory = root / (prefix + "-half-transparent");
            WritePng(partialDirectory / L"first" / L"opaque.png", 128, 128, TexturePixel);
            WritePng(partialDirectory / L"second" / L"half-transparent.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    if (x >= 32u && x < 64u && y >= 32u && y < 64u)
                        pixel.alpha = 128u;
                    return pixel;
                });
            RunSearch(api, engine, userDirectory, partialDirectory,
                test.algorithm, test.threshold, false, false, 2, 0,
                prefix + " rejects a half-transparent local patch");

            const std::filesystem::path gradientDirectory = root / (prefix + "-gradient");
            WritePng(gradientDirectory / L"first" / L"opaque.png", 128, 128, TexturePixel);
            WritePng(gradientDirectory / L"second" / L"alpha-gradient.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    pixel.alpha = static_cast<std::uint8_t>(x * 2u);
                    (void)y;
                    return pixel;
                });
            RunSearch(api, engine, userDirectory, gradientDirectory,
                test.algorithm, test.threshold, false, false, 2, 0,
                prefix + " rejects a full-width alpha gradient");

            const std::filesystem::path subtleDirectory = root / (prefix + "-subtle");
            WritePng(subtleDirectory / L"first" / L"opaque.png", 128, 128, TexturePixel);
            WritePng(subtleDirectory / L"second" / L"almost-opaque.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    pixel.alpha = 254u;
                    (void)x;
                    (void)y;
                    return pixel;
                });
            RunSearch(api, engine, userDirectory, subtleDirectory,
                test.algorithm, test.threshold, false, false, 2, 1,
                prefix + " accepts a one-level alpha difference");

            const std::filesystem::path frameDirectory = root / (prefix + "-ignored-frame");
            WritePng(frameDirectory / L"first" / L"opaque.png", 128, 128, TexturePixel);
            WritePng(frameDirectory / L"second" / L"frame-transparent.png", 128, 128,
                [](std::uint32_t x, std::uint32_t y)
                {
                    Pixel pixel = TexturePixel(x, y);
                    if (x < 16u || x >= 112u || y < 16u || y >= 112u)
                        pixel.alpha = 0u;
                    return pixel;
                });
            RunSearch(api, engine, userDirectory, frameDirectory,
                test.algorithm, test.threshold, false, false, 2, 1,
                prefix + " ignores alpha changes inside the configured frame", 12);
        }

        const std::filesystem::path negativeShiftDirectory = root / L"alpha-negative-shift-rounding";
        WritePng(negativeShiftDirectory / L"first" / L"original.png", 128, 128,
            AlphaStripePixel);
        WritePng(negativeShiftDirectory / L"second" / L"translated-left.png", 128, 128,
            NegativeShiftedAlphaStripePixel);
        RunSearch(api, engine, userDirectory, negativeShiftDirectory,
            AD_COMPARING_SQUARED_SUM, 2.0, true, false, 2, 1,
            "SquaredSum shifted alpha uses correct negative thumbnail rounding");
    }

    void RunDecoderAlphaTests(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        const auto isTransparent = [](std::uint32_t x, std::uint32_t y)
        {
            return x >= 32u && x < 64u && y >= 32u && y < 64u;
        };

        const std::filesystem::path tga16Directory = root / L"decoder-tga-16bit-alpha";
        WriteTga16(tga16Directory / L"first" / L"alpha-5551.tga", 128, 128,
            isTransparent);
        WriteTga32(tga16Directory / L"second" / L"alpha-8888.tga", 128, 128,
            [&](std::uint32_t x, std::uint32_t y)
            {
                return Pixel{
                    static_cast<std::uint8_t>(255u), static_cast<std::uint8_t>(255u),
                    static_cast<std::uint8_t>(255u),
                    static_cast<std::uint8_t>(isTransparent(x, y) ? 0u : 255u)
                };
            });
        RunSearch(api, engine, userDirectory, tga16Directory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "TGA 16-bit alpha polarity matches equivalent 32-bit alpha", 0, true);

        const std::filesystem::path tgaOrientationDirectory = root / L"decoder-tga-origin-interleave";
        WriteTga32(tgaOrientationDirectory / L"first" / L"top-left.tga",
            128, 128, TexturePixel);
        WriteTga32(tgaOrientationDirectory / L"second" / L"right-origin-interleaved.tga",
            128, 128, TexturePixel, true, 1u);
        RunSearch(api, engine, userDirectory, tgaOrientationDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "TGA right origin and two-way interleaving preserve pixel positions", 0, true);

        const std::filesystem::path tgaFourWayDirectory = root / L"decoder-tga-four-way-interleave";
        WriteTga32(tgaFourWayDirectory / L"first" / L"top-left.tga",
            128, 128, TexturePixel);
        WriteTga32(tgaFourWayDirectory / L"second" / L"four-way-interleaved.tga",
            128, 128, TexturePixel, false, 2u);
        RunSearch(api, engine, userDirectory, tgaFourWayDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "TGA four-way interleaving preserves pixel positions", 0, true);

        const std::filesystem::path tgaRleDirectory = root / L"decoder-tga-rle-transparent";
        WriteTga32Rle(tgaRleDirectory / L"first" / L"hidden-white.tga", 128, 128,
            [](std::uint32_t, std::uint32_t) { return Pixel{ 255u, 255u, 255u, 0u }; });
        WriteTga32Rle(tgaRleDirectory / L"second" / L"hidden-black.tga", 128, 128,
            [](std::uint32_t, std::uint32_t) { return Pixel{ 0u, 0u, 0u, 0u }; });
        RunSearch(api, engine, userDirectory, tgaRleDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "TGA RLE repeats alpha and ignores RGB under full transparency", 0, true);

        const std::filesystem::path tgaColorMapDirectory = root / L"decoder-tga-colormap-alpha";
        const auto tgaAlphaPattern = [](std::uint32_t x, std::uint32_t y)
        {
            return x >= 32u && x < 64u && y >= 32u && y < 64u;
        };
        WriteTgaColorMapped16(tgaColorMapDirectory / L"first" / L"palette-indexed.tga",
            128, 128, tgaAlphaPattern);
        WriteTga32(tgaColorMapDirectory / L"second" / L"direct-color.tga",
            128, 128, [&](std::uint32_t x, std::uint32_t y)
            {
                return Pixel{
                    static_cast<std::uint8_t>(255u), static_cast<std::uint8_t>(255u),
                    static_cast<std::uint8_t>(255u),
                    static_cast<std::uint8_t>(tgaAlphaPattern(x, y) ? 0u : 255u)
                };
            });
        RunSearch(api, engine, userDirectory, tgaColorMapDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "TGA color-map base index and palette alpha are preserved", 0, true);

        const std::filesystem::path tgaRawRleDirectory = root / L"decoder-tga-rle-raw-packet";
        WriteTga32Rle(tgaRawRleDirectory / L"first" / L"raw-packet.tga", 128, 128,
            [](std::uint32_t x, std::uint32_t y)
            {
                Pixel pixel = TexturePixel(x, y);
                if (x >= 32u && x < 64u && y >= 32u && y < 64u)
                    pixel.alpha = 0u;
                return pixel;
            }, true);
        WriteTga32(tgaRawRleDirectory / L"second" / L"direct-color.tga", 128, 128,
            [](std::uint32_t x, std::uint32_t y)
            {
                Pixel pixel = TexturePixel(x, y);
                if (x >= 32u && x < 64u && y >= 32u && y < 64u)
                    pixel.alpha = 0u;
                return pixel;
            });
        RunSearch(api, engine, userDirectory, tgaRawRleDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "TGA RLE raw packets decode identically to uncompressed pixels", 0, true);

        const std::filesystem::path bmpReservedDirectory = root / L"decoder-bmp-reserved-alpha";
        WriteBitmap32RgbReserved(bmpReservedDirectory / L"first" / L"reserved-zero.bmp",
            128, 128, [](std::uint32_t x, std::uint32_t y)
            {
                Pixel pixel = TexturePixel(x, y);
                pixel.alpha = 0u;
                return pixel;
            });
        WriteBitmap32RgbReserved(bmpReservedDirectory / L"second" / L"reserved-varied.bmp",
            128, 128, [](std::uint32_t x, std::uint32_t y)
            {
                Pixel pixel = TexturePixel(x, y);
                pixel.alpha = static_cast<std::uint8_t>((x * 13u + y * 7u) & 0xFFu);
                return pixel;
            });
        RunSearch(api, engine, userDirectory, bmpReservedDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "32-bit BI_RGB reserved bytes do not become transparency", 0, true);

        const std::filesystem::path bmpAlphaDirectory = root / L"decoder-bmp-alpha-bitfields";
        WriteBitmap32AlphaBitfields(bmpAlphaDirectory / L"first" / L"masked-alpha.bmp", 128, 128,
            [&](std::uint32_t x, std::uint32_t y)
            {
                const Pixel base = TexturePixel(x, y);
                Pixel pixel = base;
                pixel.alpha = static_cast<std::uint8_t>(isTransparent(x, y) ? 0u : 255u);
                return pixel;
            });
        WritePng(bmpAlphaDirectory / L"second" / L"png-alpha.png", 128, 128,
            [&](std::uint32_t x, std::uint32_t y)
            {
                Pixel pixel = TexturePixel(x, y);
                pixel.alpha = static_cast<std::uint8_t>(isTransparent(x, y) ? 0u : 255u);
                return pixel;
            });
        RunSearch(api, engine, userDirectory, bmpAlphaDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "BMP BI_BITFIELDS explicit alpha mask is preserved", 0, true);

        const std::filesystem::path ddsMaskDirectory = root / L"decoder-dds-bitmasks-pitch";
        WriteDdsRgba32(ddsMaskDirectory / L"first" / L"standard-masks.dds", 128, 128,
            TexturePixel);
        WriteDdsRgba32(ddsMaskDirectory / L"second" / L"swizzled-padded.dds", 128, 128,
            TexturePixel, true, 8u);
        RunSearch(api, engine, userDirectory, ddsMaskDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "DDS uncompressed channel masks and padded row pitch are decoded", 0, true);

        const std::filesystem::path dxt1Directory = root / L"decoder-dds-dxt1-alpha";
        WriteDdsDxt1(dxt1Directory / L"first" / L"dxt1.dds", 128, 128, isTransparent);
        WritePng(dxt1Directory / L"second" / L"equivalent.png", 128, 128,
            [&](std::uint32_t x, std::uint32_t y)
            {
                return Pixel{
                    static_cast<std::uint8_t>(0u), static_cast<std::uint8_t>(0u),
                    static_cast<std::uint8_t>(0u),
                    static_cast<std::uint8_t>(isTransparent(x, y) ? 0u : 255u)
                };
            });
        RunSearch(api, engine, userDirectory, dxt1Directory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "DDS DXT1 transparent index keeps the correct alpha polarity", 0, true);

        const std::filesystem::path dxt1OpaqueDirectory = root / L"decoder-dds-dxt1-four-color-opaque";
        WriteDdsDxt1(dxt1OpaqueDirectory / L"first" / L"dxt1-four-color.dds",
            128, 128, [](std::uint32_t, std::uint32_t) { return false; }, true);
        WritePng(dxt1OpaqueDirectory / L"second" / L"equivalent.png", 128, 128,
            [](std::uint32_t, std::uint32_t) { return Grey(85u); });
        RunSearch(api, engine, userDirectory, dxt1OpaqueDirectory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "DDS DXT1 four-color interpolation remains fully opaque", 0, true);

        const std::filesystem::path dxt3Directory = root / L"decoder-dds-dxt3-alpha";
        WriteDdsDxt3(dxt3Directory / L"first" / L"dxt3.dds", 128, 128, isTransparent);
        WritePng(dxt3Directory / L"second" / L"equivalent.png", 128, 128,
            [&](std::uint32_t x, std::uint32_t y)
            {
                return Pixel{
                    static_cast<std::uint8_t>(0u), static_cast<std::uint8_t>(0u),
                    static_cast<std::uint8_t>(0u),
                    static_cast<std::uint8_t>(isTransparent(x, y) ? 0u : 255u)
                };
            });
        RunSearch(api, engine, userDirectory, dxt3Directory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "DDS DXT3 explicit alpha nibbles match equivalent PNG", 0, true);

        const std::filesystem::path dxt5Directory = root / L"decoder-dds-dxt5-alpha";
        WriteDdsDxt5(dxt5Directory / L"first" / L"dxt5.dds", 128, 128, isTransparent);
        WritePng(dxt5Directory / L"second" / L"equivalent.png", 128, 128,
            [&](std::uint32_t x, std::uint32_t y)
            {
                return Pixel{
                    static_cast<std::uint8_t>(0u), static_cast<std::uint8_t>(0u),
                    static_cast<std::uint8_t>(0u),
                    static_cast<std::uint8_t>(isTransparent(x, y) ? 0u : 255u)
                };
            });
        RunSearch(api, engine, userDirectory, dxt5Directory,
            AD_COMPARING_SSIM, 1.0, false, false, 2, 1,
            "DDS DXT5 alpha codes six and seven decode as zero and full opacity", 0, true);
    }

    void RunRefreshTest(Api& api, adEngineHandle engine,
        const std::filesystem::path& userDirectory,
        const std::filesystem::path& root)
    {
        const std::filesystem::path directory = root / L"refresh";
        WriteBitmap(directory / L"folder-a" / L"keep.bmp", 128, 128, TexturePixel);
        WriteBitmap(directory / L"folder-b" / L"keep.bmp", 128, 128, TexturePixel);
        WriteBitmap(directory / L"folder-a" / L"skip_a.bmp", 128, 128,
            [](std::uint32_t, std::uint32_t) { return Grey(220); });
        WriteBitmap(directory / L"folder-b" / L"skip_b.bmp", 128, 128,
            [](std::uint32_t, std::uint32_t) { return Grey(220); });

        RunSearch(api, engine, userDirectory, directory,
            AD_COMPARING_SSIM, 1.0, false, false, 4, 2,
            "Refresh fixture starts with two duplicate pairs");

        adCompareOptions compareOptions{};
        Require(api.optionsGet(engine, AD_OPTIONS_COMPARE, &compareOptions) == AD_OK,
            "Could not read comparison options before Refresh.");
        compareOptions.compareSameFileName = TRUE;
        Require(api.optionsSet(engine, AD_OPTIONS_COMPARE, &compareOptions) == AD_OK,
            "Could not enable same-filename filtering before Refresh.");

        Require(api.resultApply(engine, AD_GLOBAL_ACTION_REFRESH) == AD_OK,
            "adResultApply(AD_GLOBAL_ACTION_REFRESH) failed.");

        adStatistic statistics{};
        Require(api.statisticGet(engine, &statistics) == AD_OK,
            "adStatisticGet failed after Refresh.");
        Require(statistics.duplImagePairNumber == 1,
            "Refresh did not retain exactly the filename-matching pair; remaining pairs=" +
            std::to_string(statistics.duplImagePairNumber));

        std::vector<adGroup> groups(8);
        adSize groupStart = 0;
        adSize groupCount = static_cast<adSize>(groups.size());
        Require(api.groupGet(engine, &groupStart, groups.data(), &groupCount) == AD_OK,
            "adGroupGet failed after Refresh.");
        Require(groupCount == 1,
            "Refresh did not rebuild exactly one result group; groups=" +
            std::to_string(groupCount));

        std::vector<adImageInfoW> images(4);
        adSize imageStart = 0;
        adSize imageCount = static_cast<adSize>(images.size());
        Require(api.imageInfoGetW(engine, groups[0].id, &imageStart,
            images.data(), &imageCount) == AD_OK,
            "adImageInfoGetW failed after Refresh.");
        Require(imageCount == 2 && groups[0].size == 2,
            "Refresh result group does not contain the two retained images.");

        std::cout << "PASS Refresh reapplies filename filtering and rebuilds groups: "
            << "duplicatePairs=" << statistics.duplImagePairNumber
            << ", groups=" << groupCount << ", imagesInGroup=" << imageCount << '\n';
    }
}

int wmain(int argc, wchar_t* argv[])
{
    try
    {
        Require(argc >= 3,
            "Usage: AntiDuplAlgorithmAccuracy.exe <portable-package-directory> <fixture-root>");

        const std::filesystem::path dllDirectory(argv[1]);
        const std::filesystem::path fixtureRoot(argv[2]);
        std::error_code cleanupError;
        std::filesystem::remove_all(fixtureRoot, cleanupError);
        Require(!cleanupError, "Could not clear the previous algorithm fixture directory.");
        CreateDirectory(fixtureRoot);

        const std::filesystem::path userDirectory = fixtureRoot / L"user";
        CreateDirectory(userDirectory);

        Api api(dllDirectory);
        adEngineHandle engine = api.createW(userDirectory.c_str());
        Require(engine != nullptr, "adCreateW failed for algorithm accuracy tests.");

        try
        {
            std::cout << "AntiDupl native algorithm accuracy tests\n";
            std::cout << "DLL directory: " << dllDirectory.string() << '\n';
            std::cout << "Fixture root: " << fixtureRoot.string() << '\n';

            RunExactDuplicateTests(api, engine, userDirectory, fixtureRoot);
            RunLocalColorTests(api, engine, userDirectory, fixtureRoot);
            RunBlockSsimTests(api, engine, userDirectory, fixtureRoot);
            RunHybridTests(api, engine, userDirectory, fixtureRoot);
            RunSameFilenameTests(api, engine, userDirectory, fixtureRoot);
            RunAlphaChannelTests(api, engine, userDirectory, fixtureRoot);
            RunExtendedAlphaTests(api, engine, userDirectory, fixtureRoot);
            RunDecoderAlphaTests(api, engine, userDirectory, fixtureRoot);
            RunRefreshTest(api, engine, userDirectory, fixtureRoot);
        }
        catch (...)
        {
            (void)api.release(engine);
            throw;
        }

        Require(api.release(engine) == AD_OK,
            "adRelease failed after algorithm accuracy tests.");
        SetDllDirectoryW(nullptr);

        std::filesystem::remove_all(fixtureRoot, cleanupError);
        if (cleanupError)
            std::cout << "NOTICE fixture cleanup returned: " << cleanupError.message() << '\n';

        std::cout << "ALL ALGORITHM ACCURACY TESTS PASSED\n";
        return 0;
    }
    catch (const std::exception& exception)
    {
        std::cerr << "ALGORITHM ACCURACY TEST FAILED: " << exception.what() << '\n';
        return 1;
    }
    catch (...)
    {
        std::cerr << "ALGORITHM ACCURACY TEST FAILED: unexpected non-standard exception.\n";
        return 2;
    }
}
