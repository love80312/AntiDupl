#!/usr/bin/env python3
"""Prepare a deterministic, transformed UKBench subset for isolated AntiDupl research.

The source archive and extracted photographs remain temporary and are never copied
into the report artifact. This script only writes a manifest, generated test images,
and preparation metadata under the caller-provided temporary output directory.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import random
import re
import shutil
import sys
import time
import urllib.request
import zipfile
from pathlib import Path
from typing import Iterable

from PIL import Image, ImageOps

UKBENCH_URL = "https://archive.org/download/ukbench/ukbench.zip"
IMAGE_RE = re.compile(r"^ukbench(\d{5})\.jpg$", re.IGNORECASE)
MANIFEST_FIELDS = ["image_id", "relative_path", "group_id", "split_type", "query_id", "is_reference"]


def log(message: str) -> None:
    print(message, flush=True)


def download_archive(destination: Path, retries: int = 3) -> None:
    destination.parent.mkdir(parents=True, exist_ok=True)
    temp = destination.with_suffix(destination.suffix + ".part")
    for attempt in range(1, retries + 1):
        try:
            log(f"DOWNLOAD {UKBENCH_URL} (attempt {attempt}/{retries})")
            request = urllib.request.Request(
                UKBENCH_URL,
                headers={"User-Agent": "AntiDupl-UKBench-Research/1.0"},
            )
            with urllib.request.urlopen(request, timeout=90) as response, temp.open("wb") as output:
                expected = response.headers.get("Content-Length")
                expected_bytes = int(expected) if expected and expected.isdigit() else None
                copied = 0
                last_report = 0
                while True:
                    block = response.read(1024 * 1024)
                    if not block:
                        break
                    output.write(block)
                    copied += len(block)
                    if copied - last_report >= 64 * 1024 * 1024:
                        suffix = f"/{expected_bytes:,}" if expected_bytes else ""
                        log(f"Downloaded {copied:,}{suffix} bytes")
                        last_report = copied
                output.flush()
            if copied < 100 * 1024 * 1024:
                raise RuntimeError(f"UKBench archive is unexpectedly small: {copied:,} bytes")
            if expected_bytes is not None and copied != expected_bytes:
                raise RuntimeError(f"Download size mismatch: expected {expected_bytes:,}, received {copied:,}")
            temp.replace(destination)
            log(f"DOWNLOADED {destination.name} ({copied:,} bytes)")
            return
        except Exception as exc:  # noqa: BLE001 - print actionable retry details.
            temp.unlink(missing_ok=True)
            if attempt == retries:
                raise RuntimeError(f"Could not download UKBench from Archive.org: {exc}") from exc
            log(f"WARNING: UKBench download attempt failed: {exc}")
            time.sleep(min(attempt * 3, 9))


def selected_group_ids(group_count: int, source_group_count: int) -> list[int]:
    if group_count < 5 or group_count > source_group_count:
        raise ValueError(f"group-count must be between 5 and {source_group_count}")
    # Evenly cover the complete source collection, including its first and last groups.
    ids = [round(i * (source_group_count - 1) / (group_count - 1)) for i in range(group_count)]
    if len(set(ids)) != group_count:
        raise RuntimeError("Deterministic group sampling produced duplicate group IDs.")
    return ids


def save_jpeg(image: Image.Image, path: Path) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    image.convert("RGB").save(path, format="JPEG", quality=92, optimize=False, progressive=False)


def make_transforms(reference: Image.Image, group_index: int, seed: int) -> list[tuple[str, Image.Image]]:
    rgb = ImageOps.exif_transpose(reference).convert("RGB")
    width, height = rgb.size
    if width < 16 or height < 16:
        raise RuntimeError(f"Invalid UKBench image dimensions: {width}x{height}")

    # Match the five transformation categories described by the independent
    # imagededup UKBench benchmark. The crop uses a deterministic seeded offset.
    crop_width = max(1, round(width * 7 / 8))
    crop_height = max(1, round(height * 7 / 8))
    rng = random.Random((seed << 20) ^ group_index ^ 0x5A17)
    x0 = rng.randint(0, max(0, width - crop_width))
    y0 = rng.randint(0, max(0, height - crop_height))
    cropped = rgb.crop((x0, y0, x0 + crop_width, y0 + crop_height))

    # Preserve the aspect-ratio change as a geometric distortion, not a crop.
    square_side = min(width, height)
    square = rgb.resize((square_side, square_side), Image.Resampling.LANCZOS)

    return [
        ("crop", cropped),
        ("horizontal_flip", ImageOps.mirror(rgb)),
        ("vertical_flip", ImageOps.flip(rgb)),
        ("rotate_25deg", rgb.rotate(25.0, resample=Image.Resampling.BICUBIC,
                                     expand=False, fillcolor=(0, 0, 0))),
        ("aspect_1_to_1", square),
    ]


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        while True:
            block = stream.read(4 * 1024 * 1024)
            if not block:
                break
            digest.update(block)
    return digest.hexdigest()


def write_csv(path: Path, fields: list[str], rows: Iterable[dict[str, object]]) -> int:
    path.parent.mkdir(parents=True, exist_ok=True)
    count = 0
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields, extrasaction="ignore")
        writer.writeheader()
        for row in rows:
            writer.writerow(row)
            count += 1
    return count


def prepare(
    archive_path: Path,
    output_root: Path,
    group_count: int,
    seed: int,
    expected_image_count: int,
    source_group_count: int,
) -> dict[str, object]:
    started = time.perf_counter()
    output_root.mkdir(parents=True, exist_ok=True)
    images_root = output_root / "images"
    if images_root.exists():
        shutil.rmtree(images_root)
    images_root.mkdir(parents=True)

    chosen_groups = selected_group_ids(group_count, source_group_count)
    wanted_numbers = {group_id * 4 + offset for group_id in chosen_groups for offset in range(4)}
    manifest_rows: list[dict[str, object]] = []
    archive_image_map: dict[int, zipfile.ZipInfo] = {}

    log(f"Inspecting UKBench archive: {archive_path}")
    with zipfile.ZipFile(archive_path, "r") as archive:
        for info in archive.infolist():
            if info.is_dir():
                continue
            match = IMAGE_RE.fullmatch(Path(info.filename).name)
            if not match:
                continue
            number = int(match.group(1))
            if number in archive_image_map:
                raise RuntimeError(f"Duplicate UKBench image number in archive: {number}")
            archive_image_map[number] = info

        actual_count = len(archive_image_map)
        if actual_count != expected_image_count:
            raise RuntimeError(
                f"UKBench archive image count mismatch: expected {expected_image_count}, found {actual_count}."
            )
        missing = sorted(number for number in wanted_numbers if number not in archive_image_map)
        if missing:
            raise RuntimeError(f"UKBench archive is missing selected image IDs: {missing[:12]}")

        for group_position, group_id in enumerate(chosen_groups):
            group_name = f"ukbench_group_{group_id:04d}"
            group_dir = images_root / group_name
            group_dir.mkdir(parents=True, exist_ok=True)
            source_images: list[Image.Image] = []

            for within_group in range(4):
                number = group_id * 4 + within_group
                info = archive_image_map[number]
                relative_path = f"images/{group_name}/original_{within_group}.jpg"
                output_path = output_root / relative_path
                with archive.open(info, "r") as source, output_path.open("wb") as target:
                    shutil.copyfileobj(source, target, length=1024 * 1024)
                with Image.open(output_path) as opened:
                    opened.verify()
                with Image.open(output_path) as opened:
                    source_images.append(ImageOps.exif_transpose(opened).convert("RGB"))
                manifest_rows.append({
                    "image_id": f"ukbench_{number:05d}",
                    "relative_path": relative_path,
                    "group_id": group_name,
                    "split_type": "original",
                    "query_id": within_group,
                    "is_reference": 1 if within_group == 0 else 0,
                })

            variants = make_transforms(source_images[0], group_id, seed)
            for variant_index, (variant_name, variant_image) in enumerate(variants, start=1):
                relative_path = f"images/{group_name}/transform_{variant_name}.jpg"
                save_jpeg(variant_image, output_root / relative_path)
                manifest_rows.append({
                    "image_id": f"ukbench_{group_id:04d}_transform_{variant_name}",
                    "relative_path": relative_path,
                    "group_id": group_name,
                    "split_type": f"transform_{variant_name}",
                    "query_id": variant_index,
                    "is_reference": 0,
                })

            for source_image in source_images:
                source_image.close()
            if (group_position + 1) % 16 == 0 or group_position + 1 == group_count:
                log(f"Prepared groups: {group_position + 1}/{group_count}")

    manifest_rows.sort(key=lambda row: str(row["relative_path"]).casefold())
    write_csv(output_root / "images.csv", MANIFEST_FIELDS, manifest_rows)

    group_sizes: dict[str, int] = {}
    for row in manifest_rows:
        group_sizes[str(row["group_id"])] = group_sizes.get(str(row["group_id"]), 0) + 1
    if len(group_sizes) != group_count or any(size != 9 for size in group_sizes.values()):
        raise RuntimeError("Prepared UKBench sample does not contain exactly 9 images in each selected group.")
    if sum(int(row["is_reference"]) for row in manifest_rows) != group_count:
        raise RuntimeError("Prepared UKBench sample does not contain exactly one reference per group.")

    image_count = len(manifest_rows)
    positive_pairs = sum(size * (size - 1) // 2 for size in group_sizes.values())
    total_pairs = image_count * (image_count - 1) // 2
    negative_pairs = total_pairs - positive_pairs
    elapsed = time.perf_counter() - started
    selected_text = ";".join(str(value) for value in chosen_groups)
    write_csv(output_root / "preparation_summary.csv", ["metric", "value", "note"], [
        {"metric": "source_dataset", "value": "UKBench", "note": "Archive.org mirror of the Nister-Stewenius UKBench dataset."},
        {"metric": "source_archive_sha256", "value": sha256_file(archive_path), "note": "Hash of the downloaded archive; archive is not included in reports."},
        {"metric": "source_image_count", "value": expected_image_count, "note": "Expected complete UKBench source image count."},
        {"metric": "source_group_count", "value": source_group_count, "note": "Four sequential source images per UKBench group."},
        {"metric": "selected_group_count", "value": group_count, "note": "Evenly spaced deterministic sample across the full source dataset."},
        {"metric": "selected_group_ids", "value": selected_text, "note": "Zero-based UKBench group IDs included in this run."},
        {"metric": "generated_transform_count", "value": group_count * 5, "note": "Crop, horizontal flip, vertical flip, 25-degree rotation, and 1:1 aspect resize."},
        {"metric": "image_count", "value": image_count, "note": "4 original images plus 5 generated variants per selected group."},
        {"metric": "positive_pairs", "value": positive_pairs, "note": "All unordered pairs within each UKBench source group are treated as relevant."},
        {"metric": "negative_pairs", "value": negative_pairs, "note": "Pairs across different UKBench source groups."},
        {"metric": "total_pairs", "value": total_pairs, "note": "All unordered image pairs, before any candidate filtering."},
        {"metric": "preparation_seconds", "value": f"{elapsed:.6f}", "note": "Download time is excluded; archive inspection, extraction and transforms are included."},
        {"metric": "source_image_retention", "value": "temporary_only", "note": "Workflow deletes all source and generated images after numeric reports are prepared."},
    ])

    (output_root / "DATASET_INFO.txt").write_text(
        "Dataset: UKBench independent retrieval / near-duplicate research sample\n"
        "Source item: https://archive.org/details/ukbench\n"
        "Original collection: 10,200 JPG images, 2,550 groups of four.\n"
        f"Selected groups: {group_count} evenly spaced groups (seed={seed}); IDs are recorded in preparation_summary.csv.\n"
        "Each selected group contains its four original UKBench views plus five deterministic transformations\n"
        "of the first original: random-position 7/8 crop, horizontal flip, vertical flip, 25-degree rotation,\n"
        "and 1:1 aspect-ratio resize. All nine images remain assigned to their source group.\n"
        "The transformation categories follow the public imagededup UKBench benchmark description.\n"
        "Copyright and other rights in source photographs remain with their respective rights holders.\n"
        "This workflow is evaluation-only; source images are not uploaded into report artifacts.\n",
        encoding="utf-8",
    )
    return {
        "source_image_count": expected_image_count,
        "selected_groups": group_count,
        "images": image_count,
        "positive_pairs": positive_pairs,
        "negative_pairs": negative_pairs,
        "total_pairs": total_pairs,
        "preparation_seconds": elapsed,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output-root", type=Path, required=True,
                        help="Temporary UKBench data directory; images.csv and images/ will be created here.")
    parser.add_argument("--archive", type=Path,
                        help="Existing UKBench ZIP. When omitted, download the official Archive.org item mirror.")
    parser.add_argument("--group-count", type=int, default=96,
                        help="Number of evenly spaced four-image groups to sample (default: 96).")
    parser.add_argument("--seed", type=int, default=20261215,
                        help="Deterministic crop seed (default: 20261215).")
    # These two options make the preparation logic testable against a tiny synthetic ZIP.
    parser.add_argument("--expected-image-count", type=int, default=10200, help=argparse.SUPPRESS)
    parser.add_argument("--source-group-count", type=int, default=2550, help=argparse.SUPPRESS)
    args = parser.parse_args()
    try:
        archive = args.archive or (args.output_root.parent / "ukbench.zip")
        if args.archive is None and not archive.is_file():
            download_archive(archive)
        if not archive.is_file() or archive.stat().st_size == 0:
            raise RuntimeError(f"UKBench archive does not exist or is empty: {archive}")
        result = prepare(archive, args.output_root, args.group_count, args.seed,
                         args.expected_image_count, args.source_group_count)
        log("UKBENCH PREPARATION COMPLETE")
        for key, value in result.items():
            log(f"{key}={value}")
        return 0
    except Exception as exc:  # noqa: BLE001 - command line tool must show clear cause.
        parser.exit(1, f"UKBENCH PREPARATION FAILED: {exc}\n")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
