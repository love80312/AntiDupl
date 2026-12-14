#!/usr/bin/env python3
"""Append deterministic image-quality stress fixtures to an existing dataset.

The cases extend, rather than replace, the repository's existing image-quality
and rotation suites. Pillow is the only required dependency. Every run is
idempotent and refreshes manifest.csv and SHA256SUMS.txt.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import io
import math
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageOps

COLUMNS = [
    "case_id", "category", "filename", "format", "blur_truth",
    "blockiness_truth", "container_truth", "content_damage_truth",
    "transformation", "strength", "source",
]


def _clamp(value: float) -> int:
    return max(0, min(255, int(round(value))))


def diagonal_motion_blur(image: Image.Image, length: int, angle_degrees: float) -> Image.Image:
    """Create a deterministic line-kernel blur using bilinear translated copies."""
    source = image.convert("RGB")
    radius = max(1, int(length) // 2)
    radians = math.radians(angle_degrees)
    dx_unit, dy_unit = math.cos(radians), math.sin(radians)
    width, height = source.size

    # Extend edge pixels before translating so the blur kernel does not add
    # artificial black borders that could be mistaken for image defects.
    padded = Image.new("RGB", (width + 2 * radius, height + 2 * radius))
    padded.paste(source, (radius, radius))
    padded.paste(source.crop((0, 0, width, 1)).resize((width, radius)), (radius, 0))
    padded.paste(source.crop((0, height - 1, width, height)).resize((width, radius)), (radius, radius + height))
    padded.paste(source.crop((0, 0, 1, height)).resize((radius, height)), (0, radius))
    padded.paste(source.crop((width - 1, 0, width, height)).resize((radius, height)), (radius + width, radius))
    padded.paste(source.getpixel((0, 0)), (0, 0, radius, radius))
    padded.paste(source.getpixel((width - 1, 0)), (radius + width, 0, radius + width + radius, radius))
    padded.paste(source.getpixel((0, height - 1)), (0, radius + height, radius, radius + height * 2))
    padded.paste(source.getpixel((width - 1, height - 1)),
                 (radius + width, radius + height, radius + width + radius, radius + height + radius))

    result: Image.Image | None = None
    for index, offset in enumerate(range(-radius, radius + 1), start=1):
        dx = int(round(offset * dx_unit))
        dy = int(round(offset * dy_unit))
        shifted = padded.transform(
            source.size,
            Image.Transform.AFFINE,
            (1, 0, radius + dx, 0, 1, radius + dy),
            resample=Image.Resampling.BILINEAR,
        )
        result = shifted if result is None else Image.blend(result, shifted, 1.0 / index)
    assert result is not None
    return result


def periodic_boundaries(
    image: Image.Image,
    period: int = 8,
    amplitude: int = 56,
    phase_x: int = 0,
    phase_y: int = 0,
    vertical: bool = True,
    horizontal: bool = True,
) -> Image.Image:
    """Inject deterministic periodic boundary bands with a configurable phase."""
    if period < 2 or not 0 <= phase_x < period or not 0 <= phase_y < period:
        raise ValueError("period and phase offsets are outside their valid range")
    result = image.convert("RGB").copy()
    pixels = result.load()
    width, height = result.size
    if vertical:
        for ordinal, x in enumerate(range(phase_x or period, width, period), start=1):
            if x <= 0:
                continue
            delta = amplitude if ordinal % 2 else -amplitude
            for y in range(height):
                r, g, b = pixels[x, y]
                pixels[x, y] = (_clamp(r + delta), _clamp(g + delta), _clamp(b + delta))
    if horizontal:
        for ordinal, y in enumerate(range(phase_y or period, height, period), start=1):
            if y <= 0:
                continue
            delta = -amplitude if ordinal % 2 else amplitude
            for x in range(width):
                r, g, b = pixels[x, y]
                pixels[x, y] = (_clamp(r + delta), _clamp(g + delta), _clamp(b + delta))
    return result


def mosaic_patch(image: Image.Image, cell_size: int) -> Image.Image:
    result = image.convert("RGB").copy()
    width, height = result.size
    x0, y0 = width // 3, height // 3
    x1, y1 = 2 * width // 3, 2 * height // 3
    patch = result.crop((x0, y0, x1, y1))
    reduced_size = (max(1, math.ceil(patch.width / cell_size)), max(1, math.ceil(patch.height / cell_size)))
    reduced = patch.resize(reduced_size, Image.Resampling.BOX)
    result.paste(reduced.resize(patch.size, Image.Resampling.NEAREST), (x0, y0))
    return result


def inpaint_constant_patch(image: Image.Image) -> Image.Image:
    """Replace a central region with the mean colour of its one-pixel border.

    This is a deterministic content-repair stress input, not an inpainting
    quality claim and not a prediction target for an AntiDupl classifier.
    """
    result = image.convert("RGB").copy()
    width, height = result.size
    x0, y0 = width // 3, height // 3
    x1, y1 = 2 * width // 3, 2 * height // 3
    pixels = result.load()
    border: list[tuple[int, int, int]] = []
    for x in range(x0, x1):
        border.append(pixels[x, y0 - 1])
        border.append(pixels[x, y1])
    for y in range(y0, y1):
        border.append(pixels[x0 - 1, y])
        border.append(pixels[x1, y])
    count = max(1, len(border))
    fill = tuple(_clamp(sum(pixel[channel] for pixel in border) / count) for channel in range(3))
    ImageDraw.Draw(result).rectangle((x0, y0, x1 - 1, y1 - 1), fill=fill)
    return result


def transparent_hidden_rgb(image: Image.Image) -> Image.Image:
    """Make a transparent patch whose stored RGB differs from the source."""
    result = image.convert("RGBA")
    pixels = result.load()
    width, height = result.size
    x0, y0 = width // 4, height // 4
    x1, y1 = width // 2, height // 2
    for y in range(y0, y1):
        for x in range(x0, x1):
            r, g, b, _ = pixels[x, y]
            pixels[x, y] = (255 - r, (g + 83) & 255, (b + 151) & 255, 0)
    return result


def partial_alpha_gradient(image: Image.Image) -> Image.Image:
    result = image.convert("RGBA")
    pixels = result.load()
    width, height = result.size
    x0, y0 = width // 4, height // 4
    x1, y1 = 3 * width // 4, 3 * height // 4
    span = max(1, x1 - x0 - 1)
    for y in range(y0, y1):
        for x in range(x0, x1):
            r, g, b, _ = pixels[x, y]
            alpha = 32 + int(223 * (x - x0) / span)
            pixels[x, y] = (r, g, b, alpha)
    return result


def encoded_bytes(image: Image.Image, fmt: str) -> bytes:
    buffer = io.BytesIO()
    if fmt == "PNG":
        image.save(buffer, format="PNG", optimize=False, compress_level=6)
    elif fmt == "JPEG":
        image.convert("RGB").save(buffer, format="JPEG", quality=88, subsampling=2,
                                   optimize=False, progressive=False)
    elif fmt == "WEBP":
        image.convert("RGB").save(buffer, format="WEBP", quality=88, method=4, lossless=False)
    else:
        raise ValueError(f"unsupported encoding: {fmt}")
    return buffer.getvalue()


def rebuild_checksums(dataset_root: Path, rows: list[dict[str, str]]) -> None:
    entries: list[tuple[str, str]] = []
    for row in rows:
        path = dataset_root / row["filename"]
        entries.append((hashlib.sha256(path.read_bytes()).hexdigest(), row["filename"]))
    for name in ("manifest.csv", "source_reference.png"):
        path = dataset_root / name
        if path.is_file():
            entries.append((hashlib.sha256(path.read_bytes()).hexdigest(), name))
    entries.sort(key=lambda item: item[1].casefold())
    (dataset_root / "SHA256SUMS.txt").write_text(
        "".join(f"{digest}  {name}\n" for digest, name in entries),
        encoding="ascii",
        newline="",
    )


def validate_dataset(dataset_root: Path, rows: list[dict[str, str]]) -> None:
    ids: set[str] = set()
    paths: set[str] = set()
    for row in rows:
        case_id, relative = row["case_id"], row["filename"]
        if not case_id or case_id in ids:
            raise ValueError(f"empty or duplicate case_id: {case_id!r}")
        if not relative or relative in paths:
            raise ValueError(f"empty or duplicate fixture path: {relative!r}")
        ids.add(case_id)
        paths.add(relative)
        path = Path(relative)
        if path.is_absolute() or ".." in path.parts:
            raise ValueError(f"unsafe fixture path: {relative}")
        fixture_path = dataset_root / path
        if not fixture_path.is_file():
            raise FileNotFoundError(f"manifest fixture missing: {relative}")
        if row["format"] not in {"png", "jpeg", "jpg", "webp"}:
            raise ValueError(f"unsupported format field for {case_id}: {row['format']}")
        if row["container_truth"] not in {"valid", "invalid", "observe"}:
            raise ValueError(f"unsupported container label for {case_id}")
        if row["blur_truth"] not in {"positive", "negative", "observe"}:
            raise ValueError(f"unsupported blur label for {case_id}")
        if row["blockiness_truth"] not in {"positive", "negative", "observe"}:
            raise ValueError(f"unsupported blockiness label for {case_id}")
        if row["content_damage_truth"] not in {"none", "positive", "negative", "observe"}:
            raise ValueError(f"unsupported content-damage label for {case_id}")
        if row["container_truth"] == "valid":
            with fixture_path.open("rb") as stream:
                header = stream.read(12)
                stream.seek(0, 2)
                file_size = stream.tell()
                stream.seek(max(0, file_size - 2))
                trailer = stream.read(2)
            image_format = row["format"]
            signature_ok = (
                (image_format == "png" and header.startswith(b"\x89PNG\r\n\x1a\n"))
                or (image_format in {"jpeg", "jpg"} and header.startswith(b"\xff\xd8") and trailer == b"\xff\xd9")
                or (image_format == "webp" and header[:4] == b"RIFF" and header[8:12] == b"WEBP")
            )
            if not signature_ok:
                raise ValueError(f"valid-labelled fixture has a mismatched stream signature: {case_id}")

    required = {
        "blur_motion_diag45_l13", "blur_motion_diag135_l13",
        "block_boundary8_phase_x1_y3", "block_boundary8_phase_x3_y5",
        "block_boundary8_phase_x5_y7", "block_boundary8_phase_x7_y1",
        "block_boundary8_vertical_only_phase3", "block_boundary8_horizontal_only_phase5",
        "content_mosaic_cell8", "content_mosaic_cell24", "content_inpaint_constant_patch",
        "container_png_bytes_jpg_ext", "container_jpeg_bytes_png_ext",
        "container_webp_bytes_png_ext", "jpeg_progressive_q88",
        "alpha_hidden_rgb_zero_alpha", "alpha_partial_gradient",
    }
    missing = sorted(required - ids)
    if missing:
        raise ValueError("extended dataset is missing required cases: " + ", ".join(missing))

    by_id = {row["case_id"]: row for row in rows}
    expected_labels = {
        "blur_motion_diag45_l13": ("positive", "observe", "none"),
        "blur_motion_diag135_l13": ("positive", "observe", "none"),
        "block_boundary8_phase_x1_y3": ("observe", "observe", "none"),
        "block_boundary8_phase_x3_y5": ("observe", "observe", "none"),
        "block_boundary8_phase_x5_y7": ("observe", "observe", "none"),
        "block_boundary8_phase_x7_y1": ("observe", "observe", "none"),
        "block_boundary8_vertical_only_phase3": ("observe", "negative", "none"),
        "block_boundary8_horizontal_only_phase5": ("observe", "negative", "none"),
        "content_mosaic_cell8": ("observe", "observe", "positive"),
        "content_mosaic_cell24": ("observe", "observe", "positive"),
        "content_inpaint_constant_patch": ("observe", "observe", "positive"),
        "container_png_bytes_jpg_ext": ("observe", "observe", "none"),
        "container_jpeg_bytes_png_ext": ("observe", "observe", "none"),
        "container_webp_bytes_png_ext": ("observe", "observe", "none"),
        "jpeg_progressive_q88": ("observe", "observe", "none"),
        "alpha_hidden_rgb_zero_alpha": ("observe", "observe", "observe"),
        "alpha_partial_gradient": ("observe", "observe", "observe"),
    }
    for case_id, (blur_truth, block_truth, content_truth) in expected_labels.items():
        row = by_id[case_id]
        if (row["container_truth"] != "valid" or row["blur_truth"] != blur_truth or
                row["blockiness_truth"] != block_truth or row["content_damage_truth"] != content_truth):
            raise ValueError(f"unexpected validation labels for extended fixture: {case_id}")
    png_as_jpg = by_id["container_png_bytes_jpg_ext"]
    jpeg_as_png = by_id["container_jpeg_bytes_png_ext"]
    if png_as_jpg["format"] != "png" or Path(png_as_jpg["filename"]).suffix.lower() != ".jpg":
        raise ValueError("PNG-under-JPG-extension fixture does not preserve the intended mismatch")
    if jpeg_as_png["format"] not in {"jpeg", "jpg"} or Path(jpeg_as_png["filename"]).suffix.lower() != ".png":
        raise ValueError("JPEG-under-PNG-extension fixture does not preserve the intended mismatch")
    webp_as_png = by_id["container_webp_bytes_png_ext"]
    if webp_as_png["format"] != "webp" or Path(webp_as_png["filename"]).suffix.lower() != ".png":
        raise ValueError("WebP-under-PNG-extension fixture does not preserve the intended mismatch")
    progressive_bytes = (dataset_root / by_id["jpeg_progressive_q88"]["filename"]).read_bytes()
    if b"\xff\xc2" not in progressive_bytes:
        raise ValueError("progressive JPEG fixture is missing the SOF2 marker")

    sums_path = dataset_root / "SHA256SUMS.txt"
    expected = {f"{hashlib.sha256((dataset_root / row['filename']).read_bytes()).hexdigest()}  {row['filename']}"
                for row in rows}
    for name in ("manifest.csv", "source_reference.png"):
        path = dataset_root / name
        if path.is_file():
            expected.add(f"{hashlib.sha256(path.read_bytes()).hexdigest()}  {name}")
    actual = set(sums_path.read_text(encoding="ascii").splitlines())
    if actual != expected:
        raise ValueError("SHA256SUMS.txt does not match the manifest and fixture bytes")


def augment(dataset_root: Path) -> int:
    manifest_path = dataset_root / "manifest.csv"
    source_path = dataset_root / "source_reference.png"
    fixtures = dataset_root / "fixtures"
    if not manifest_path.is_file() or not source_path.is_file() or not fixtures.is_dir():
        raise FileNotFoundError("Expected a generated dataset with manifest.csv, source_reference.png and fixtures/.")

    with manifest_path.open("r", newline="", encoding="utf-8-sig") as handle:
        reader = csv.DictReader(handle)
        if reader.fieldnames != COLUMNS:
            raise ValueError(f"unexpected manifest columns: {reader.fieldnames}")
        rows = list(reader)

    ids = {row["case_id"] for row in rows}
    paths = {row["filename"] for row in rows}
    original_row_count = len(rows)
    with Image.open(source_path) as source:
        source.load()
        base = ImageOps.exif_transpose(source).convert("RGB")
    width, height = base.size
    if width < 256 or height < 256:
        raise ValueError(f"source reference is too small for quality fixtures: {base.size}")

    def add(case_id: str, image: Image.Image | None, fmt: str, *, category: str,
            blur: str = "observe", block: str = "observe", content: str = "none",
            transform: str, strength: str = "0", raw: bytes | None = None,
            extension: str | None = None) -> None:
        relative = f"fixtures/{case_id}{extension or { 'PNG': '.png', 'JPEG': '.jpg', 'WEBP': '.webp' }[fmt]}"
        if case_id in ids:
            if relative not in paths:
                raise ValueError(f"existing case ID points to an unexpected path: {case_id}")
            return
        if relative in paths:
            raise ValueError(f"fixture path is already used by another case: {relative}")
        target = dataset_root / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        if raw is None:
            if image is None:
                raise ValueError(f"missing image data for case {case_id}")
            if fmt == "PNG":
                image.save(target, format="PNG", optimize=False, compress_level=6)
            elif fmt == "JPEG":
                image.convert("RGB").save(target, format="JPEG", quality=88, subsampling=2,
                                           optimize=False, progressive=False)
            elif fmt == "WEBP":
                image.convert("RGB").save(target, format="WEBP", quality=88, method=4, lossless=False)
            else:
                raise ValueError(f"unsupported image format: {fmt}")
        else:
            target.write_bytes(raw)
        rows.append({
            "case_id": case_id,
            "category": category,
            "filename": relative,
            "format": fmt.lower(),
            "blur_truth": blur,
            "blockiness_truth": block,
            "container_truth": "valid",
            "content_damage_truth": content,
            "transformation": transform,
            "strength": strength,
            "source": "source_reference.png",
        })
        ids.add(case_id)
        paths.add(relative)

    # Kornia-inspired blur stimuli: two oblique directions complement the existing
    # horizontal/vertical motion, Gaussian, disk-defocus and resize-blur controls.
    add("blur_motion_diag45_l13", diagonal_motion_blur(base, 13, 45), "PNG",
        category="blur_directional", blur="positive", transform="motion_diagonal_45deg", strength="13")
    add("blur_motion_diag135_l13", diagonal_motion_blur(base, 13, 135), "PNG",
        category="blur_directional", blur="positive", transform="motion_diagonal_135deg", strength="13")

    # 8-pixel phase offsets reveal detectors that only respond when a block grid
    # happens to align with the image origin. Keep them observational until
    # production and experimental score distributions have been reviewed.
    for phase_x, phase_y in ((1, 3), (3, 5), (5, 7), (7, 1)):
        add(f"block_boundary8_phase_x{phase_x}_y{phase_y}",
            periodic_boundaries(base, 8, 56, phase_x, phase_y), "PNG",
            category="blockiness_phase_diagnostic", block="observe",
            transform="synthetic_8px_dual_axis_phase_shift", strength=f"56/{phase_x}/{phase_y}")
    add("block_boundary8_vertical_only_phase3",
        periodic_boundaries(base, 8, 56, phase_x=3, vertical=True, horizontal=False), "PNG",
        category="blockiness_direction_negative", block="negative",
        transform="synthetic_8px_vertical_only_phase_shift", strength="56/3")
    add("block_boundary8_horizontal_only_phase5",
        periodic_boundaries(base, 8, 56, phase_y=5, vertical=False, horizontal=True), "PNG",
        category="blockiness_direction_negative", block="negative",
        transform="synthetic_8px_horizontal_only_phase_shift", strength="56/5")

    # Separate mosaic strengths and deterministic content repair, without treating
    # them as evidence of a content-damage detector (AntiDupl has no such classifier).
    add("content_mosaic_cell8", mosaic_patch(base, 8), "PNG", category="content_change",
        content="positive", transform="mosaic_patch", strength="8px_cells")
    add("content_mosaic_cell24", mosaic_patch(base, 24), "PNG", category="content_change",
        content="positive", transform="mosaic_patch", strength="24px_cells")
    add("content_inpaint_constant_patch", inpaint_constant_patch(base), "PNG", category="content_change",
        content="positive", transform="deterministic_border_mean_fill", strength="central_patch")

    # The container validator must follow file signatures / manifest format, not the
    # filename suffix. Both files contain complete, valid image streams.
    add("container_png_bytes_jpg_ext", None, "PNG", category="container_signature",
        transform="png_stream_with_jpg_extension", strength="png_bytes/.jpg",
        raw=encoded_bytes(base, "PNG"), extension=".jpg")
    add("container_jpeg_bytes_png_ext", None, "JPEG", category="container_signature",
        transform="jpeg_stream_with_png_extension", strength="jpeg_bytes/.png",
        raw=encoded_bytes(base, "JPEG"), extension=".png")
    add("container_webp_bytes_png_ext", None, "WEBP", category="container_signature",
        transform="webp_stream_with_png_extension", strength="webp_bytes/.png",
        raw=encoded_bytes(base, "WEBP"), extension=".png")
    progressive = io.BytesIO()
    base.save(progressive, format="JPEG", quality=88, subsampling=2,
              optimize=False, progressive=True)
    add("jpeg_progressive_q88", None, "JPEG", category="container_codec_variant",
        transform="progressive_jpeg", strength="q88", raw=progressive.getvalue())

    # Alpha fixtures preserve encoded RGB under fully transparent pixels and also
    # include a partial-alpha ramp. They are decode/input fixtures, not an assertion
    # that hidden RGB must be blended into the visible composite.
    add("alpha_hidden_rgb_zero_alpha", transparent_hidden_rgb(base), "PNG",
        category="alpha_decode", content="observe", transform="transparent_hidden_rgb_patch",
        strength="alpha_0_with_nonzero_rgb")
    add("alpha_partial_gradient", partial_alpha_gradient(base), "PNG",
        category="alpha_decode", content="observe", transform="partial_alpha_gradient",
        strength="32_to_255")

    rows.sort(key=lambda row: row["case_id"])
    with manifest_path.open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.DictWriter(handle, fieldnames=COLUMNS, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)

    rebuild_checksums(dataset_root, rows)
    readme_path = dataset_root / "README.md"
    marker = "\n## Extended regression fixtures\n"
    note = (
        marker
        + "\nThese cases are appended by `tests/image_quality_dataset/augment_extended_quality_cases.py`.\n"
        + "- Diagonal motion blur at 45 and 135 degrees complements the existing horizontal/vertical and local blur cases.\n"
        + "- 8-pixel block-boundary phase offsets are `observe` controls; one-axis cases are negative controls.\n"
        + "- Mosaic and deterministic border-mean fill cases are content-change inputs only; they do not establish a content-damage classifier.\n"
        + "- PNG/JPEG/WebP streams with mismatched filename extensions test signature-based format handling; progressive JPEG and alpha PNGs extend decoder coverage.\n"
        + "- `observe` cases are reported but must not be treated as calibrated TP/FP/FN requirements.\n"
        + "\nOptional independent reference metrics: `kornia_reference_metrics.py` uses Kornia PSNR/SSIM and Sobel/Laplacian filters at a reduced CPU image size. Install `requirements-kornia.txt` only when that offline comparison is wanted; it is not a production or default CI dependency.\n"
    )
    if readme_path.is_file():
        existing = readme_path.read_text(encoding="utf-8")
        if marker not in existing:
            readme_path.write_text(existing.rstrip() + "\n" + note, encoding="utf-8", newline="")

    validate_dataset(dataset_root, rows)
    print(f"EXTENDED IMAGE QUALITY DATASET PASSED: {len(rows)} cases; added {len(rows) - original_row_count} deterministic fixtures.")
    return len(rows)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dataset-root", type=Path, required=True)
    args = parser.parse_args()
    try:
        augment(args.dataset_root.resolve())
        return 0
    except Exception as exc:
        print(f"EXTENDED IMAGE QUALITY DATASET FAILED: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
