#!/usr/bin/env python3
"""Build a deterministic AntiDupl image-quality regression dataset.

The generator prefers the project's existing rotation-test source image. If
that file is unavailable, it creates a deterministic synthetic reference so
CI and local runs remain self-contained.
Requires Pillow: python -m pip install Pillow
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import math
import random
import struct
import sys
import zlib
from pathlib import Path
from typing import Iterable

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont, ImageOps

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_OUTPUT = ROOT / "AntiDupl_Image_Quality_Test_Dataset"
DEFAULT_SOURCE_CANDIDATES = (
    ROOT / "AntiDupl_Rotation_Test_Dataset" / "source_original.png",
    ROOT / "AntiDupl_Rotation_Test_Dataset" / "source_original.webp",
    ROOT / "AntiDupl_Rotation_Test_Dataset" / "legacy_sources" / "do_test.png",
)

COLUMNS = [
    "case_id", "category", "filename", "format",
    "blur_truth", "blockiness_truth", "container_truth",
    "content_damage_truth", "transformation", "strength", "source",
]


def synthetic_reference(width: int = 768, height: int = 1152) -> Image.Image:
    """Create a deterministic, high-detail fallback with edges and textures."""
    image = Image.new("RGB", (width, height))
    pixels = image.load()
    for y in range(height):
        for x in range(width):
            # Multi-scale deterministic texture; no random state dependency.
            wave = (math.sin(x * 0.037) + math.cos(y * 0.029) +
                    math.sin((x + y) * 0.013) + math.cos((x - y) * 0.021))
            fine = ((x * 37 + y * 53 + x * y * 7) ^ ((x // 8) * 19) ^ ((y // 8) * 31)) & 31
            pixels[x, y] = (
                max(0, min(255, int(112 + 38 * wave + fine))),
                max(0, min(255, int(118 + 31 * wave + fine * 0.7))),
                max(0, min(255, int(126 + 35 * wave + fine * 0.5))),
            )
    draw = ImageDraw.Draw(image)
    font = load_font(30)
    small = load_font(16)
    # Strong geometric edges, typography, curves and fine structures.
    for i in range(14):
        x0 = 24 + i * 51
        y0 = 42 + (i % 4) * 17
        draw.rounded_rectangle((x0, y0, x0 + 116, y0 + 92), radius=12,
                               outline=(245 - i * 7, 70 + i * 9, 55 + i * 10), width=4)
        draw.line((x0, y0 + 46, x0 + 116, y0 + 46), fill=(245, 230, 185), width=2)
    for y in range(260, 1000, 47):
        draw.line((18, y, width - 18, y + 13), fill=(25, 35, 48), width=2)
    for x in range(24, width, 32):
        draw.line((x, 220, x + 80, 1090), fill=(220, 225, 230), width=1)
    draw.ellipse((210, 340, 570, 700), outline=(255, 210, 40), width=9)
    draw.ellipse((265, 395, 515, 645), outline=(20, 30, 45), width=5)
    draw.polygon([(60, 850), (350, 750), (690, 870), (560, 1040), (110, 1030)],
                 outline=(255, 240, 210), fill=(65, 92, 125))
    draw.text((36, 1070), "AntiDupl quality regression reference", font=font, fill=(255, 255, 255), stroke_width=2, stroke_fill=(0, 0, 0))
    draw.text((38, 1110), "Synthetic fallback / deterministic texture", font=small, fill=(245, 245, 245), stroke_width=1, stroke_fill=(0, 0, 0))
    return image


def load_font(size: int):
    candidates = [
        Path("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"),
        Path("C:/Windows/Fonts/arial.ttf"),
    ]
    for candidate in candidates:
        try:
            return ImageFont.truetype(str(candidate), size=size)
        except OSError:
            continue
    return ImageFont.load_default()


def choose_source(explicit: Path | None) -> tuple[Image.Image, str]:
    if explicit:
        image = Image.open(explicit).convert("RGB")
        return image, str(explicit)
    for candidate in DEFAULT_SOURCE_CANDIDATES:
        if candidate.is_file():
            try:
                return Image.open(candidate).convert("RGB"), str(candidate.relative_to(ROOT))
            except Exception as exc:
                print(f"WARNING: source could not be decoded ({candidate}): {exc}", file=sys.stderr)
    return synthetic_reference(), "generated_synthetic_fallback"


def fit_reference(image: Image.Image, max_side: int = 1200) -> Image.Image:
    image = ImageOps.exif_transpose(image).convert("RGB")
    if max(image.size) > max_side:
        scale = max_side / max(image.size)
        size = (max(64, round(image.width * scale)), max(64, round(image.height * scale)))
        image = image.resize(size, Image.Resampling.LANCZOS)
    if min(image.size) < 256:
        scale = 256 / min(image.size)
        image = image.resize((round(image.width * scale), round(image.height * scale)), Image.Resampling.LANCZOS)
    return image


def save_image(image: Image.Image, path: Path, fmt: str, quality: int = 90, lossless: bool = False):
    path.parent.mkdir(parents=True, exist_ok=True)
    if fmt == "PNG":
        image.save(path, format="PNG", optimize=False, compress_level=6)
    elif fmt == "JPEG":
        image.convert("RGB").save(path, format="JPEG", quality=quality, subsampling=2,
                                   optimize=False, progressive=False)
    elif fmt == "WEBP":
        image.convert("RGB").save(path, format="WEBP", quality=quality, method=4,
                                   lossless=lossless)
    else:
        raise ValueError(fmt)


def motion_blur(image: Image.Image, length: int, horizontal: bool) -> Image.Image:
    # Average translated copies along one axis. The detector trims the outer
    # 10 percent of the frame, so the fill colour at the very edge is excluded.
    length = max(3, length | 1)
    radius = length // 2
    result = None
    count = 0
    for offset in range(-radius, radius + 1):
        dx, dy = (offset, 0) if horizontal else (0, offset)
        shifted = image.transform(
            image.size,
            Image.Transform.AFFINE,
            (1, 0, dx, 0, 1, dy),
            resample=Image.Resampling.BILINEAR,
            fillcolor=(0, 0, 0),
        )
        count += 1
        result = shifted if result is None else Image.blend(result, shifted, 1.0 / count)
    assert result is not None
    return result



def disk_defocus_blur(image: Image.Image, radius: int) -> Image.Image:
    """Approximate optical defocus with a uniform circular blur kernel."""
    radius = max(1, int(radius))
    offsets = [(dx, dy) for dy in range(-radius, radius + 1)
               for dx in range(-radius, radius + 1) if dx * dx + dy * dy <= radius * radius]
    result = None
    count = 0
    for dx, dy in offsets:
        shifted = image.transform(
            image.size, Image.Transform.AFFINE, (1, 0, dx, 0, 1, dy),
            resample=Image.Resampling.BILINEAR, fillcolor=(0, 0, 0))
        count += 1
        result = shifted if result is None else Image.blend(result, shifted, 1.0 / count)
    assert result is not None
    return result


def resize_blur(image: Image.Image, scale: float) -> Image.Image:
    small_size = (max(1, round(image.width * scale)), max(1, round(image.height * scale)))
    reduced = image.resize(small_size, Image.Resampling.BILINEAR)
    return reduced.resize(image.size, Image.Resampling.BILINEAR)


def negative_depth_of_field(image: Image.Image) -> Image.Image:
    """Keep the centre subject sharp while softening the outer background."""
    blurred = image.filter(ImageFilter.GaussianBlur(5.0))
    mask = Image.new("L", image.size, 0)
    draw = ImageDraw.Draw(mask)
    draw.ellipse((image.width * 0.24, image.height * 0.22,
                  image.width * 0.76, image.height * 0.78), fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(26.0))
    blurred.paste(image, (0, 0), mask)
    return blurred

def add_block_boundaries(image: Image.Image, period: int, amplitude: int, horizontal: bool = True, vertical: bool = True) -> Image.Image:
    """Inject reproducible boundary discontinuities for controlled stress cases."""
    src = image.convert("RGB")
    px = src.load()
    width, height = src.size
    # Change only the first pixel on each boundary. This creates a clear,
    # phase-locked edge without replacing the underlying texture.
    if vertical:
        for x in range(period, width, period):
            delta = amplitude if (x // period) % 2 else -amplitude
            for y in range(height):
                r, g, b = px[x, y]
                px[x, y] = (max(0, min(255, r + delta)),
                            max(0, min(255, g + delta)),
                            max(0, min(255, b + delta)))
    if horizontal:
        for y in range(period, height, period):
            delta = -amplitude if (y // period) % 2 else amplitude
            for x in range(width):
                r, g, b = px[x, y]
                px[x, y] = (max(0, min(255, r + delta)),
                            max(0, min(255, g + delta)),
                            max(0, min(255, b + delta)))
    return src


def negative_grid(size: tuple[int, int]) -> Image.Image:
    w, h = size
    image = Image.new("RGB", size, (238, 238, 232))
    draw = ImageDraw.Draw(image)
    for x in range(0, w, 8):
        colour = (45, 55, 68) if (x // 8) % 4 == 0 else (175, 180, 184)
        draw.line((x, 0, x, h - 1), fill=colour, width=1)
    for y in range(0, h, 8):
        colour = (45, 55, 68) if (y // 8) % 4 == 0 else (175, 180, 184)
        draw.line((0, y, w - 1, y), fill=colour, width=1)
    return image


def negative_pixel_art(size: tuple[int, int]) -> Image.Image:
    w, h = size
    cell = 8
    small = Image.new("RGB", (max(1, w // cell), max(1, h // cell)), (28, 35, 52))
    p = small.load()
    for y in range(small.height):
        for x in range(small.width):
            band = ((x // 5) + (y // 7)) % 5
            p[x, y] = [(28, 35, 52), (50, 105, 95), (212, 155, 72), (180, 70, 78), (224, 218, 190)][band]
    return small.resize((w, h), Image.Resampling.NEAREST)


def negative_text(size: tuple[int, int]) -> Image.Image:
    w, h = size
    image = Image.new("RGB", size, (248, 247, 241))
    draw = ImageDraw.Draw(image)
    title = load_font(34)
    body = load_font(20)
    draw.text((32, 30), "Typography / fine edges", font=title, fill=(22, 28, 36))
    for i in range(22):
        y = 100 + i * 42
        draw.text((34 + (i % 3) * 6, y),
                  "0123456789  ABCDEFG  text edges and fine strokes",
                  font=body, fill=(32 + i % 4 * 12, 42, 58))
        draw.line((30, y + 32, w - 30, y + 32), fill=(190, 196, 203), width=1)
    return image


def make_content_damage(image: Image.Image, kind: str) -> Image.Image:
    result = image.copy()
    draw = ImageDraw.Draw(result)
    w, h = result.size
    if kind == "dead_pixel_clusters":
        for x, y, radius in [(120, 180, 2), (340, 420, 5), (w - 150, h - 250, 7), (w // 2, h // 2, 3)]:
            draw.ellipse((x-radius, y-radius, x+radius, y+radius), fill=(0, 0, 0))
    elif kind == "horizontal_stripes":
        for y in range(h // 4, h // 4 + 14, 3):
            draw.line((0, y, w - 1, y), fill=(0, 0, 0), width=1)
    elif kind == "missing_patch":
        draw.rectangle((w // 3, h // 3, w // 3 + w // 5, h // 3 + h // 6), fill=(245, 245, 245))
    elif kind == "mosaic_patch":
        crop = result.crop((w // 3, h // 3, w // 3 + w // 4, h // 3 + h // 5))
        tiny = crop.resize((max(1, crop.width // 12), max(1, crop.height // 12)), Image.Resampling.BOX)
        result.paste(tiny.resize(crop.size, Image.Resampling.NEAREST), (w // 3, h // 3))
    elif kind == "repeated_tile":
        box = (w // 8, h // 8, w // 3, h // 3)
        tile = result.crop(box)
        result.paste(tile, (w // 2, h // 2))
    return result


def corrupt_jpeg(data: bytes, kind: str) -> bytes:
    if kind == "jpeg_missing_eoi":
        return data[:-2] if data.endswith(b"\xff\xd9") else data[:-2]
    if kind == "jpeg_truncated_scan":
        return data[:max(20, int(len(data) * 0.72))]
    if kind == "jpeg_bad_segment_length":
        changed = bytearray(data)
        # JPEG APP0 marker is usually immediately after SOI. If not, corrupt
        # the first marker segment length in a controlled way.
        pos = changed.find(b"\xff\xe0")
        if pos < 0:
            pos = changed.find(b"\xff\xe1")
        if pos >= 0 and pos + 4 < len(changed):
            changed[pos + 2:pos + 4] = b"\xff\xff"
        else:
            changed[2:4] = b"\xff\xff"
        return bytes(changed)
    raise ValueError(kind)


def corrupt_png(data: bytes, kind: str) -> bytes:
    if kind == "png_bad_idat_crc":
        b = bytearray(data)
        pos = 8
        while pos + 12 <= len(b):
            length = struct.unpack_from(">I", b, pos)[0]
            chunk_type = bytes(b[pos + 4:pos + 8])
            if chunk_type == b"IDAT":
                crc_at = pos + 8 + length
                if crc_at + 4 <= len(b):
                    b[crc_at] ^= 0x01
                break
            pos += length + 12
        return bytes(b)
    if kind == "png_missing_iend":
        pos = data.rfind(b"\x00\x00\x00\x00IEND")
        return data[:pos] if pos >= 0 else data[:-12]
    if kind == "png_truncated_idat":
        return data[:max(40, int(len(data) * 0.65))]
    raise ValueError(kind)


def corrupt_webp(data: bytes, kind: str) -> bytes:
    if kind == "webp_riff_size_mismatch":
        b = bytearray(data)
        if len(b) >= 8:
            struct.pack_into("<I", b, 4, max(0, len(b) - 9))
        return bytes(b)
    if kind == "webp_truncated_chunk":
        return data[:-7]
    if kind == "webp_bad_chunk_length":
        b = bytearray(data)
        if len(b) >= 20:
            struct.pack_into("<I", b, 16, 0x7FFFFFFF)
        return bytes(b)
    raise ValueError(kind)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, help="Optional input image; default uses the existing rotation-test source")
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--clean", action="store_true", help="Remove the output directory before generation")
    args = parser.parse_args()

    if args.clean and args.output.exists():
        import shutil
        shutil.rmtree(args.output)
    args.output.mkdir(parents=True, exist_ok=True)

    source, source_label = choose_source(args.source)
    base = fit_reference(source)
    w, h = base.size
    fixtures = args.output / "fixtures"
    fixtures.mkdir(parents=True, exist_ok=True)
    rows: list[dict[str, str]] = []

    def add(case_id: str, category: str, image: Image.Image | None, fmt: str,
            blur: str = "observe", block: str = "observe", container: str = "observe",
            content: str = "none", transformation: str = "identity", strength: str = "0",
            raw: bytes | None = None, extension: str | None = None,
            source_override: str | None = None):
        ext = extension or {"PNG": ".png", "JPEG": ".jpg", "WEBP": ".webp"}.get(fmt, ".bin")
        filename = f"{case_id}{ext}"
        target = fixtures / filename
        target.parent.mkdir(parents=True, exist_ok=True)
        if raw is not None:
            target.write_bytes(raw)
        else:
            assert image is not None
            save_image(image, target, fmt)
        rows.append({
            "case_id": case_id, "category": category, "filename": str(Path("fixtures") / filename).replace("\\", "/"),
            "format": fmt.lower(), "blur_truth": blur, "blockiness_truth": block,
            "container_truth": container, "content_damage_truth": content,
            "transformation": transformation, "strength": strength,
            "source": source_override if source_override is not None else source_label,
        })
        return target

    # Shared valid source encodings.
    png_path = add("reference_png", "reference", base, "PNG", "negative", "negative", "valid", "none", "lossless_png")
    jpeg_path = add("reference_jpeg_q92", "reference", base, "JPEG", "negative", "negative", "valid", "none", "jpeg_q92")
    webp_path = add("reference_webp_lossy_q90", "reference", base, "WEBP", "negative", "negative", "valid", "none", "webp_lossy_q90")
    webp_lossless_path = fixtures / "reference_webp_lossless.webp"
    save_image(base, webp_lossless_path, "WEBP", quality=100, lossless=True)
    rows.append({"case_id":"reference_webp_lossless","category":"reference","filename":"fixtures/reference_webp_lossless.webp","format":"webp","blur_truth":"negative","blockiness_truth":"negative","container_truth":"valid","content_damage_truth":"none","transformation":"webp_lossless","strength":"0","source":source_label})

    # Preserve a small number of real-image controls already maintained by the
    # repository. These samples are observed, not assigned synthetic truth labels.
    real_fixture_sources = (
        (ROOT / "AntiDupl_Rotation_Test_Dataset" / "real_image_fixtures" / "186_194.png", "real_reference_186_194"),
        (ROOT / "AntiDupl_Rotation_Test_Dataset" / "real_image_fixtures" / "k568agotp14087_0179.jpg", "real_reference_k568agotp14087_0179"),
    )
    for real_source, case_id in real_fixture_sources:
        if not real_source.is_file():
            continue
        try:
            with Image.open(real_source) as real_image:
                real_image.verify()
            # Reject huge or malformed inputs before copying them into the test set.
            with Image.open(real_source) as real_image:
                real_width, real_height = real_image.size
                if real_width <= 0 or real_height <= 0 or real_width * real_height > 64 * 1024 * 1024:
                    print(f"WARNING: skipping out-of-range real fixture: {real_source}", file=sys.stderr)
                    continue
            extension = real_source.suffix.lower()
            real_format = "PNG" if extension == ".png" else "JPEG" if extension in (".jpg", ".jpeg") else None
            if real_format is None:
                continue
            add(case_id, "real_world_reference", None, real_format,
                blur="observe", block="observe", container="valid", content="none",
                transformation="unaltered_repository_real_image", strength="0",
                raw=real_source.read_bytes(), extension=extension,
                source_override=str(real_source.relative_to(ROOT)).replace("\\", "/"))
        except Exception as exc:
            print(f"WARNING: skipping unreadable real fixture ({real_source}): {exc}", file=sys.stderr)

    # Blur: global and local degradations; local blur is exploratory until
    # a validated local-score contract is implemented in the native detector.
    blur_cases = [
        ("blur_gaussian_r0_7", base.filter(ImageFilter.GaussianBlur(0.7)), "observe", "gaussian", "0.7"),
        ("blur_gaussian_r1_5", base.filter(ImageFilter.GaussianBlur(1.5)), "positive", "gaussian", "1.5"),
        ("blur_gaussian_r3", base.filter(ImageFilter.GaussianBlur(3.0)), "positive", "gaussian", "3.0"),
        ("blur_gaussian_r5", base.filter(ImageFilter.GaussianBlur(5.0)), "positive", "gaussian", "5.0"),
        ("blur_motion_h11", motion_blur(base, 11, True), "positive", "motion_horizontal", "11"),
        ("blur_motion_v11", motion_blur(base, 11, False), "positive", "motion_vertical", "11"),
        ("blur_motion_h21", motion_blur(base, 21, True), "positive", "motion_horizontal", "21"),
        ("blur_defocus_disk_r3", disk_defocus_blur(base, 3), "positive", "defocus_disk", "3"),
        ("blur_defocus_disk_r6", disk_defocus_blur(base, 6), "positive", "defocus_disk", "6"),
        ("blur_resize_50pct", resize_blur(base, 0.50), "positive", "resize_down_up", "0.50"),
        ("blur_resize_25pct", resize_blur(base, 0.25), "positive", "resize_down_up", "0.25"),
    ]
    for case_id, image, truth, transform, strength in blur_cases:
        add(case_id, "blur", image, "PNG", blur=truth, block="observe", container="valid", transformation=transform, strength=strength)
    # Same blur signal encoded in JPEG and WebP, to expose format-dependent
    # changes without treating codec artifacts themselves as blur labels.
    blurred_reference = base.filter(ImageFilter.GaussianBlur(3.0))
    add("blur_gaussian_r3_jpeg_q90", "blur_format_controls", blurred_reference, "JPEG",
        blur="positive", block="observe", container="valid", transformation="gaussian_then_jpeg", strength="3.0/q90")
    add("blur_gaussian_r3_webp_q90", "blur_format_controls", blurred_reference, "WEBP",
        blur="positive", block="observe", container="valid", transformation="gaussian_then_webp", strength="3.0/q90")
    # Partial blur is not required to be caught by the current whole-image score.
    partial = base.copy()
    mask = Image.new("L", base.size, 0)
    md = ImageDraw.Draw(mask)
    md.rounded_rectangle((w // 4, h // 4, 3 * w // 4, 3 * h // 4), radius=24, fill=255)
    partial.paste(base.filter(ImageFilter.GaussianBlur(5.0)), (0, 0), mask)
    add("blur_local_center_r5", "blur", partial, "PNG", blur="observe", block="observe", container="valid", transformation="local_gaussian", strength="5.0")

    # Negative controls: structured texture is not automatically blur/blocking.
    add("negative_grid_8px", "negative_controls", negative_grid(base.size), "PNG", blur="negative", block="negative", container="valid", transformation="natural_grid")
    add("negative_pixel_art", "negative_controls", negative_pixel_art(base.size), "PNG", blur="negative", block="negative", container="valid", transformation="pixel_art")
    add("negative_text_page", "negative_controls", negative_text(base.size), "PNG", blur="negative", block="negative", container="valid", transformation="fine_text_edges")
    add("negative_depth_of_field", "negative_controls", negative_depth_of_field(base), "PNG", blur="negative", block="observe", container="valid", transformation="sharp_subject_blurred_background")
    low_contrast = ImageOps.grayscale(base).convert("RGB")
    low_contrast = ImageEnhance.Contrast(low_contrast).enhance(0.12)
    low_contrast = ImageEnhance.Brightness(low_contrast).enhance(0.92)
    add("negative_low_contrast", "negative_controls", low_contrast, "PNG", blur="negative", block="negative", container="valid", transformation="low_dynamic_range")

    # Codec blockiness: genuine encodings plus controlled boundary-phase stimuli.
    for quality in (92, 75, 55, 35, 20, 10, 5):
        add(f"block_jpeg_q{quality}", "blockiness", base, "JPEG", blur="observe",
            block="positive" if quality <= 10 else "observe", container="valid",
            transformation="jpeg_lossy", strength=str(quality),)
        # Save function accepts quality; overwrite with requested setting.
        save_image(base, fixtures / f"block_jpeg_q{quality}.jpg", "JPEG", quality=quality)
        rows[-1]["filename"] = f"fixtures/block_jpeg_q{quality}.jpg"
    for quality in (90, 60, 30, 10, 5):
        add(f"block_webp_lossy_q{quality}", "blockiness", base, "WEBP", blur="observe",
            block="positive" if quality <= 10 else "observe", container="valid",
            transformation="webp_lossy", strength=str(quality))
        save_image(base, fixtures / f"block_webp_lossy_q{quality}.webp", "WEBP", quality=quality, lossless=False)
        rows[-1]["filename"] = f"fixtures/block_webp_lossy_q{quality}.webp"
    add("block_webp_lossless_control", "blockiness", base, "WEBP", blur="negative", block="negative", container="valid", transformation="webp_lossless")
    save_image(base, fixtures / "block_webp_lossless_control.webp", "WEBP", quality=100, lossless=True)
    rows[-1]["filename"] = "fixtures/block_webp_lossless_control.webp"
    for period, amplitude, label in ((8, 8, "weak"), (8, 22, "strong"), (16, 22, "period16")):
        variant = add_block_boundaries(base, period, amplitude, True, True)
        add(f"block_boundary_{label}", "blockiness", variant, "PNG", blur="observe",
            block="positive" if period == 8 and amplitude >= 20 else "observe", container="valid",
            transformation=f"synthetic_{period}x{period}_boundary", strength=str(amplitude))
    vertical_only = add_block_boundaries(base, 8, 24, horizontal=False, vertical=True)
    add("block_boundary_vertical_only", "blockiness", vertical_only, "PNG", blur="observe", block="negative", container="valid", transformation="vertical_only_8px", strength="24")
    horizontal_only = add_block_boundaries(base, 8, 24, horizontal=True, vertical=False)
    add("block_boundary_horizontal_only", "blockiness", horizontal_only, "PNG", blur="observe", block="negative", container="valid", transformation="horizontal_only_8px", strength="24")

    # Content corruption fixtures are explicitly exploratory: they are not
    # expected to trigger current blockiness/blur labels by themselves.
    for kind in ("dead_pixel_clusters", "horizontal_stripes", "missing_patch", "mosaic_patch", "repeated_tile"):
        add(f"content_{kind}", "content_damage", make_content_damage(base, kind), "PNG",
            blur="observe", block="observe", container="valid", content="positive",
            transformation=kind, strength="synthetic")

    # Container integrity: valid control alongside intentionally damaged files.
    jpeg_bytes = jpeg_path.read_bytes()
    for kind in ("jpeg_missing_eoi", "jpeg_truncated_scan", "jpeg_bad_segment_length"):
        add(kind, "container", None, "JPEG", blur="observe", block="observe", container="invalid",
            transformation=kind, strength="synthetic", raw=corrupt_jpeg(jpeg_bytes, kind))
    png_bytes = png_path.read_bytes()
    for kind in ("png_bad_idat_crc", "png_missing_iend", "png_truncated_idat"):
        add(kind, "container", None, "PNG", blur="observe", block="observe", container="invalid",
            transformation=kind, strength="synthetic", raw=corrupt_png(png_bytes, kind))
    webp_bytes = webp_path.read_bytes()
    for kind in ("webp_riff_size_mismatch", "webp_truncated_chunk", "webp_bad_chunk_length"):
        add(kind, "container", None, "WEBP", blur="observe", block="observe", container="invalid",
            transformation=kind, strength="synthetic", raw=corrupt_webp(webp_bytes, kind))

    # One unmodified source copy is useful for pixel comparison/reporting.
    base.save(args.output / "source_reference.png", format="PNG", optimize=False)

    manifest_path = args.output / "manifest.csv"
    with manifest_path.open("w", newline="", encoding="utf-8-sig") as f:
        writer = csv.DictWriter(f, fieldnames=COLUMNS, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)

    # SHA-256 covers generated image fixtures and the manifest, excluding itself.
    checksums = []
    for row in rows:
        path = args.output / row["filename"]
        checksums.append((hashlib.sha256(path.read_bytes()).hexdigest(), row["filename"]))
    checksums.append((hashlib.sha256(manifest_path.read_bytes()).hexdigest(), "manifest.csv"))
    source_reference_path = args.output / "source_reference.png"
    checksums.append((hashlib.sha256(source_reference_path.read_bytes()).hexdigest(), "source_reference.png"))
    with (args.output / "SHA256SUMS.txt").open("w", encoding="utf-8", newline="\n") as f:
        for digest, relative in sorted(checksums, key=lambda item: item[1]):
            f.write(f"{digest}  {relative}\n")

    readme = f"""AntiDupl 圖片品質測試資料集
============================

資料集版本：1
母圖來源：{source_label}
母圖尺寸：{w} x {h}
圖片案例：{len(rows)} 筆

用途
----
- blur_truth：已知模糊變換標籤；positive/negative 用於觀察，不代表已校準的 AntiDupl 結果。
- blockiness_truth：已知區塊壓力案例標籤；positive/negative 用於觀察，不代表已校準的 AntiDupl 結果。
- container_truth：格式完整性正例/負例；valid/invalid 可用於自動化硬性檢查。
- content_damage_truth：人工植入的內容異常，僅供探索。目前不代表程式必須辨識。
- observe：該案例不作為目前偵測器的硬性正負例，應保留數值供校準。

注意
----
本資料集包含程式合成圖與變換案例，不可單獨視為真實世界準確率證明。
自然格線、像素畫、文字與低對比度案例是重要負例。部分模糊、16x16 邊界、不同壓縮品質等案例先標記 observe，避免未經校準就把預期結果硬寫成測試失敗。

重建
----
python tests/image_quality_dataset/generate_image_quality_dataset.py --clean

如果專案內存在 AntiDupl_Rotation_Test_Dataset/real_image_fixtures 的兩張既有真實圖片，會額外以 observe 標籤納入，不猜測其品質真值。

SHA256SUMS.txt 校驗所有 fixtures 圖片、source_reference.png 及 manifest.csv。
"""
    (args.output / "README.md").write_text(readme, encoding="utf-8")

    print(f"Generated {len(rows)} image-quality fixtures in {args.output}")
    print(f"Source: {source_label}")
    print(f"Image cases: {len(rows)}")
    print(f"Manifest: {manifest_path}")
    print(f"Checksums: {args.output / 'SHA256SUMS.txt'}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
