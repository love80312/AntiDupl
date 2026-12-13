#!/usr/bin/env python3
"""Add deterministic real-image-derived quality cases to the base dataset.

This extends the existing generated dataset without changing its 11-column
manifest schema. Synthetic transformations have known construction labels;
lossy-codec cases remain 'observe' rather than being treated as proven
blockiness positives without visual ground-truth review.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import sys
from pathlib import Path
from typing import Callable

from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[2]
DEFAULT_DATASET = ROOT / "AntiDupl_Image_Quality_Test_Dataset"
COLUMNS = [
    "case_id", "category", "filename", "format", "blur_truth",
    "blockiness_truth", "container_truth", "content_damage_truth",
    "transformation", "strength", "source",
]
MAX_PIXELS = 64 * 1024 * 1024


def fit_reference(image: Image.Image, max_side: int = 1200) -> Image.Image:
    image = ImageOps.exif_transpose(image).convert("RGB")
    if image.width <= 0 or image.height <= 0 or image.width * image.height > MAX_PIXELS:
        raise ValueError(f"unsafe image dimensions: {image.size}")
    if max(image.size) > max_side:
        scale = max_side / max(image.size)
        image = image.resize(
            (max(64, round(image.width * scale)), max(64, round(image.height * scale))),
            Image.Resampling.LANCZOS,
        )
    if min(image.size) < 256:
        scale = 256 / min(image.size)
        image = image.resize(
            (round(image.width * scale), round(image.height * scale)),
            Image.Resampling.LANCZOS,
        )
    return image


def save_image(image: Image.Image, path: Path, fmt: str, quality: int = 90) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    if fmt == "PNG":
        image.save(path, format="PNG", optimize=False, compress_level=6)
    elif fmt == "JPEG":
        image.save(path, format="JPEG", quality=quality, subsampling=2, optimize=False, progressive=False)
    elif fmt == "WEBP":
        image.save(path, format="WEBP", quality=quality, method=4, lossless=False)
    else:
        raise ValueError(f"unsupported image format: {fmt}")


def low_contrast(image: Image.Image) -> Image.Image:
    grey = ImageOps.grayscale(image).convert("RGB")
    return ImageEnhance.Contrast(grey).enhance(0.18)


def intentional_depth_of_field(image: Image.Image) -> Image.Image:
    blurred = image.filter(ImageFilter.GaussianBlur(5.0))
    mask = Image.new("L", image.size, 0)
    draw = ImageDraw.Draw(mask)
    w, h = image.size
    draw.ellipse((w * 0.24, h * 0.20, w * 0.76, h * 0.80), fill=255)
    mask = mask.filter(ImageFilter.GaussianBlur(max(8.0, min(w, h) * 0.025)))
    blurred.paste(image, (0, 0), mask)
    return blurred


def local_center_blur(image: Image.Image) -> Image.Image:
    return local_blur_patch(image, 0.25, 0.25, radius=5.0, patch_fraction=0.50)


def local_blur_patch(
    image: Image.Image,
    left_fraction: float,
    top_fraction: float,
    radius: float = 5.0,
    patch_fraction: float = 0.44,
) -> Image.Image:
    """Blur one bounded region with a feathered edge and deterministic geometry."""
    if not (0.0 <= left_fraction <= 1.0 - patch_fraction and
            0.0 <= top_fraction <= 1.0 - patch_fraction):
        raise ValueError("local blur patch is outside the image")
    w, h = image.size
    x0 = round(w * left_fraction)
    y0 = round(h * top_fraction)
    x1 = min(w, x0 + max(64, round(w * patch_fraction)))
    y1 = min(h, y0 + max(64, round(h * patch_fraction)))
    if x1 <= x0 or y1 <= y0:
        raise ValueError("local blur patch has an invalid size")

    blurred = image.filter(ImageFilter.GaussianBlur(radius))
    mask = Image.new("L", image.size, 0)
    draw = ImageDraw.Draw(mask)
    corner_radius = max(4, round(min(x1 - x0, y1 - y0) * 0.06))
    draw.rounded_rectangle((x0, y0, x1, y1), radius=corner_radius, fill=255)
    feather = max(3.0, min(w, h) * 0.012)
    mask = mask.filter(ImageFilter.GaussianBlur(feather))
    return Image.composite(blurred, image, mask)


def strong_block_boundaries(
    image: Image.Image,
    period: int = 8,
    amplitude: int = 72,
    horizontal: bool = True,
    vertical: bool = True,
) -> Image.Image:
    """Create a deterministic periodic-boundary control at the requested pitch."""
    result = image.copy()
    pixels = result.load()
    w, h = result.size
    # Alter a narrow, consistent boundary band. The alternating sign avoids
    # simply turning the fixture into one global brightness gradient.
    if vertical:
        for x in range(period, w, period):
            delta = amplitude if (x // period) % 2 else -amplitude
            for y in range(h):
                r, g, b = pixels[x, y]
                pixels[x, y] = (
                    max(0, min(255, r + delta)),
                    max(0, min(255, g + delta)),
                    max(0, min(255, b + delta)),
                )
    if horizontal:
        for y in range(period, h, period):
            delta = -amplitude if (y // period) % 2 else amplitude
            for x in range(w):
                r, g, b = pixels[x, y]
                pixels[x, y] = (
                    max(0, min(255, r + delta)),
                    max(0, min(255, g + delta)),
                    max(0, min(255, b + delta)),
                )
    return result


def content_damage(image: Image.Image, kind: str) -> Image.Image:
    result = image.copy()
    draw = ImageDraw.Draw(result)
    w, h = result.size
    if kind == "dead_pixel_clusters":
        for fx, fy, scale in ((0.20, 0.22, 0.006), (0.50, 0.50, 0.012), (0.80, 0.76, 0.009)):
            cx, cy = round(w * fx), round(h * fy)
            radius = max(2, round(min(w, h) * scale))
            draw.ellipse((cx-radius, cy-radius, cx+radius, cy+radius), fill=(0, 0, 0))
    elif kind == "horizontal_stripes":
        center_y = h // 2
        for offset in range(-8, 9, 3):
            y = center_y + offset
            draw.line((0, y, w - 1, y), fill=(0, 0, 0), width=1)
    elif kind == "missing_patch":
        x0, y0 = w // 3, h // 3
        draw.rectangle((x0, y0, x0 + w // 5, y0 + h // 6), fill=(245, 245, 245))
    elif kind == "mosaic_patch":
        x0, y0, x1, y1 = w // 3, h // 3, 2 * w // 3, 2 * h // 3
        crop = result.crop((x0, y0, x1, y1))
        tiny = crop.resize((max(1, crop.width // 12), max(1, crop.height // 12)), Image.Resampling.BOX)
        result.paste(tiny.resize(crop.size, Image.Resampling.NEAREST), (x0, y0))
    elif kind == "repeated_tile":
        box = (w // 10, h // 10, w // 3, h // 3)
        tile = result.crop(box)
        x, y = 2 * w // 3, 2 * h // 3
        result.paste(tile.resize((min(tile.width, w-x), min(tile.height, h-y))), (x, y))
    else:
        raise ValueError(kind)
    return result


def rebuild_checksums(dataset_root: Path, rows: list[dict[str, str]]) -> None:
    manifest = dataset_root / "manifest.csv"
    source_reference = dataset_root / "source_reference.png"
    entries: list[tuple[str, str]] = []
    for row in rows:
        path = dataset_root / row["filename"]
        entries.append((hashlib.sha256(path.read_bytes()).hexdigest(), row["filename"]))
    entries.append((hashlib.sha256(manifest.read_bytes()).hexdigest(), "manifest.csv"))
    if source_reference.is_file():
        entries.append((hashlib.sha256(source_reference.read_bytes()).hexdigest(), "source_reference.png"))
    entries.sort(key=lambda item: item[1].casefold())
    (dataset_root / "SHA256SUMS.txt").write_text(
        "".join(f"{digest}  {name}\n" for digest, name in entries),
        encoding="ascii",
        newline="",
    )


def augment(repository_root: Path, dataset_root: Path) -> int:
    manifest_path = dataset_root / "manifest.csv"
    fixtures = dataset_root / "fixtures"
    if not manifest_path.is_file() or not fixtures.is_dir():
        raise FileNotFoundError("Base dataset must be generated before augmentation.")

    with manifest_path.open("r", newline="", encoding="utf-8-sig") as handle:
        reader = csv.DictReader(handle)
        if reader.fieldnames != COLUMNS:
            raise ValueError(f"unexpected manifest columns: {reader.fieldnames}")
        rows = list(reader)

    existing_ids = {row["case_id"] for row in rows}
    added = 0
    source_root = repository_root / "AntiDupl_Rotation_Test_Dataset" / "real_image_fixtures"
    sources = [
        (source_root / "186_194.png", "real186"),
        (source_root / "k568agotp14087_0179.jpg", "realjpg"),
    ]
    found_sources = 0

    def add_case(
        prefix: str, suffix: str, image: Image.Image, fmt: str, *, category: str,
        blur: str = "observe", block: str = "observe", container: str = "valid",
        content: str = "none", transform: str, strength: str = "0",
        quality: int = 90,
    ) -> None:
        nonlocal added
        case_id = f"{prefix}_{suffix}"
        if case_id in existing_ids:
            return
        extension = {"PNG": ".png", "JPEG": ".jpg", "WEBP": ".webp"}[fmt]
        relative = f"fixtures/{case_id}{extension}"
        target = dataset_root / relative
        save_image(image, target, fmt, quality=quality)
        rows.append({
            "case_id": case_id,
            "category": category,
            "filename": relative,
            "format": fmt.lower(),
            "blur_truth": blur,
            "blockiness_truth": block,
            "container_truth": container,
            "content_damage_truth": content,
            "transformation": transform,
            "strength": strength,
            "source": source_rel,
        })
        existing_ids.add(case_id)
        added += 1

    for path, prefix in sources:
        if not path.is_file():
            print(f"WARNING: real image source not found: {path}", file=sys.stderr)
            continue
        with Image.open(path) as opened:
            source = fit_reference(opened)
        source_rel = path.relative_to(repository_root).as_posix()
        found_sources += 1

        # Known synthetic blur transformations from distinct, real source
        # content. Original files remain in the base manifest as observations.
        add_case(prefix, "blur_gaussian_r1_5", source.filter(ImageFilter.GaussianBlur(1.5)), "PNG",
                 category="real_source_blur", blur="positive", transform="gaussian", strength="1.5")
        add_case(prefix, "blur_gaussian_r3", source.filter(ImageFilter.GaussianBlur(3.0)), "PNG",
                 category="real_source_blur", blur="positive", transform="gaussian", strength="3.0")
        add_case(prefix, "blur_motion_h11", source.filter(ImageFilter.BoxBlur((5, 0))), "PNG",
                 category="real_source_blur", blur="positive", transform="motion_horizontal_box", strength="5")
        add_case(prefix, "blur_gaussian_r3_jpeg_q90", source.filter(ImageFilter.GaussianBlur(3.0)), "JPEG",
                 category="real_source_blur_format", blur="positive", transform="gaussian_then_jpeg", strength="3.0/q90", quality=90)
        add_case(prefix, "blur_gaussian_r3_webp_q90", source.filter(ImageFilter.GaussianBlur(3.0)), "WEBP",
                 category="real_source_blur_format", blur="positive", transform="gaussian_then_webp", strength="3.0/q90", quality=90)
        add_case(prefix, "blur_local_center_r5", local_center_blur(source), "PNG",
                 category="real_source_blur", blur="positive", transform="local_gaussian_center", strength="5.0")

        # Spatial coverage: the production detector currently checks the full
        # image plus a centre window. These eight additional locations reveal
        # whether local blur sensitivity depends on where the patch appears.
        # Each patch occupies 44% of both image dimensions and uses a soft edge.
        local_positions = (
            ("tl", 0.02, 0.02), ("tm", 0.28, 0.02), ("tr", 0.54, 0.02),
            ("ml", 0.02, 0.28),                         ("mr", 0.54, 0.28),
            ("bl", 0.02, 0.54), ("bm", 0.28, 0.54), ("br", 0.54, 0.54),
        )
        for position, left, top in local_positions:
            add_case(
                prefix, f"blur_local_{position}_r5",
                local_blur_patch(source, left, top, radius=5.0, patch_fraction=0.44), "PNG",
                category="real_source_local_blur", blur="positive",
                transform=f"local_gaussian_{position}", strength="5.0/0.44",
            )

        # Intentional softness / contrast controls are negative for defocus
        # classification, not assumed damaged merely because some regions blur.
        add_case(prefix, "negative_depth_of_field", intentional_depth_of_field(source), "PNG",
                 category="real_source_negative", blur="negative", transform="sharp_subject_soft_background", strength="5.0")
        add_case(prefix, "negative_low_contrast", low_contrast(source), "PNG",
                 category="real_source_negative", blur="negative", transform="low_contrast", strength="0.18")

        # Keep codec results observational: low quality is a stress input, not
        # proof that a particular image exhibits perceptible block artifacts.
        for fmt, ext in (("JPEG", "jpg"), ("WEBP", "webp")):
            for quality in (10, 5):
                add_case(prefix, f"codec_{ext}_q{quality}", source, fmt,
                         category="real_source_codec_stress", blur="observe", block="observe",
                         transform=f"{ext}_lossy", strength=str(quality), quality=quality)

        # An intentionally strong 8x8 periodic control for PNG. It is a
        # synthetic block-boundary stress case, not a claim about all PNGs.
        add_case(prefix, "block_boundary8_strong", strong_block_boundaries(source), "PNG",
                 category="real_source_blockiness", block="positive",
                 transform="synthetic_8x8_boundaries", strength="72")
        add_case(prefix, "block_boundary16_stress", strong_block_boundaries(source, period=16), "PNG",
                 category="real_source_blockiness_exploration", block="observe",
                 transform="synthetic_16x16_boundaries", strength="72")
        add_case(prefix, "block_boundary8_vertical_only",
                 strong_block_boundaries(source, period=8, horizontal=False, vertical=True), "PNG",
                 category="real_source_blockiness_direction_control", block="negative",
                 transform="synthetic_vertical_only_8px", strength="72")
        add_case(prefix, "block_boundary8_horizontal_only",
                 strong_block_boundaries(source, period=8, horizontal=True, vertical=False), "PNG",
                 category="real_source_blockiness_direction_control", block="negative",
                 transform="synthetic_horizontal_only_8px", strength="72")

        for kind in ("dead_pixel_clusters", "horizontal_stripes", "missing_patch", "mosaic_patch", "repeated_tile"):
            add_case(prefix, f"content_{kind}", content_damage(source, kind), "PNG",
                     category="real_source_content_damage", content="positive",
                     transform=kind, strength="synthetic")

    if found_sources < 2:
        raise RuntimeError(f"Expected both repository real-image fixtures; found {found_sources}.")

    # Correct the original base-generator inconsistency: codec quality alone is
    # not visual ground truth for blocking, for JPEG or WebP. Keep these cases
    # as observations until visual review establishes an actual artifact.
    codec_only_ids = {
        "block_jpeg_q10", "block_jpeg_q5",
        "block_webp_lossy_q10", "block_webp_lossy_q5",
    }
    relabelled_codec_cases = 0
    clean_content_controls = 0
    for row in rows:
        if row["case_id"] in codec_only_ids and row["blockiness_truth"] != "observe":
            row["blockiness_truth"] = "observe"
            relabelled_codec_cases += 1
        # These are deterministic, intentionally clean controls rather than
        # real-world annotations; they are explicit negatives for future
        # content-damage classifier evaluation.
        if row["category"] == "negative_controls" and row["content_damage_truth"] != "negative":
            row["content_damage_truth"] = "negative"
            clean_content_controls += 1

    # Keep deterministic order and the original manifest schema expected by
    # the native C++ test program.
    rows.sort(key=lambda item: item["case_id"])
    with manifest_path.open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.DictWriter(handle, fieldnames=COLUMNS, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    rebuild_checksums(dataset_root, rows)
    readme = dataset_root / "README.md"
    readme.write_text(
        "AntiDupl 圖片品質測試資料集\n"
        "============================\n\n"
        f"資料集版本：3\n案例數：{len(rows)}\n"
        "來源：專案測試母圖 + 兩張既有真實圖片衍生樣本\n\n"
        "用途與標籤\n"
        "------------\n"
        "- blur_truth：全圖模糊及局部模糊的受控變換標籤；局部樣本覆蓋 3x3 空間位置。\n"
        "- blockiness_truth：只把受控的 8x8 雙方向人工邊界列為正例；單方向邊界列為負例；16x16 與低品質 JPEG/WebP 編碼案例列為 observe。\n"
        "- container_truth：JPEG、PNG、WebP 容器結構完整性標籤。\n"
        "- content_damage_truth：人工植入內容損壞為 positive；可控且乾淨的格線、像素畫、文字、景深及低對比測試圖為 negative；未人工確認的來源保留 none。\n"
        "- observe：保留數值，不納入現有偵測器正負例混淆矩陣。\n\n"
        "重要限制\n"
        "--------\n"
        "這是多母圖合成校準資料，不是大型真實世界基準。局部模糊正例只表示指定區域施加了模糊；它不代表現行程式必須在任何位置都能偵測。\n"
        "JPEG/WebP 品質參數不等於肉眼可見區塊效應，因此 q10/q5 不直接標成正例。PNG 是無損容器，PNG 區塊案例代表內容中人為植入的週期邊界。\n"
        "單方向邊界是方向負例控制，不代表自然場景中所有單向條紋都正常。\n"
        "內容損壞案例仍只有資料集標籤；AntiDupl 目前沒有對這些畫面異常輸出預測值的分類器，不可宣稱有內容瑕疵辨識準確率。\n\n"
        "重建\n"
        "----\n"
        "先執行 tests/image_quality_dataset/generate_image_quality_dataset.py，再執行 tests/image_quality_dataset/augment_image_quality_dataset.py。\n"
        "SHA256SUMS.txt 覆蓋所有 fixtures、source_reference.png 及 manifest.csv。\n",
        encoding="utf-8",
        newline="",
    )
    print(f"Added {added} cases from {found_sources} real sources; total={len(rows)}.")
    print(f"Corrected codec-only blockiness labels to observe: {relabelled_codec_cases}.")
    print(f"Added explicit clean content-damage controls: {clean_content_controls}.")
    return len(rows)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--repository-root", type=Path, default=ROOT)
    parser.add_argument("--dataset-root", type=Path, default=DEFAULT_DATASET)
    args = parser.parse_args()
    try:
        total = augment(args.repository_root.resolve(), args.dataset_root.resolve())
        print(f"IMAGE QUALITY AUGMENTATION PASSED: {total} cases")
        return 0
    except Exception as exc:
        print(f"IMAGE QUALITY AUGMENTATION FAILED: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
