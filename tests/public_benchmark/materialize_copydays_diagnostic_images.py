#!/usr/bin/env python3
"""Copy selected Copydays pairs and Original references into a local review folder.

This script is intended to run on the user's own machine after downloading and
extracting the official Copydays dataset. No source images are embedded in the
diagnostic ZIP or in the GitHub Actions report artifact.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import shutil
from pathlib import Path, PurePosixPath, PureWindowsPath


def read_rows(path: Path) -> list[dict[str, str]]:
    with path.open("r", newline="", encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def safe_relative(value: str) -> Path:
    value = value.replace("\\", "/")
    posix = PurePosixPath(value)
    windows = PureWindowsPath(value)
    if posix.is_absolute() or windows.is_absolute() or windows.drive:
        raise RuntimeError(f"Expected relative path, got: {value}")
    if any(part in ("", ".", "..") for part in posix.parts):
        raise RuntimeError(f"Unsafe relative path: {value}")
    return Path(*posix.parts)


def local_name(relative: str) -> str:
    digest = hashlib.sha256(relative.casefold().encode("utf-8")).hexdigest()[:12]
    suffix = Path(relative).suffix.lower()
    return f"{digest}{suffix}"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dataset-root", type=Path, required=True,
                        help="Your locally extracted Copydays directory.")
    parser.add_argument("--image-index", type=Path, required=True,
                        help="copydays_blockssim_image_index.csv from the diagnostics artifact.")
    parser.add_argument("--pair-summary", type=Path, required=True,
                        help="copydays_blockssim_pair_summary.csv from the diagnostics artifact.")
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()

    image_index = read_rows(args.image_index)
    pair_summary = read_rows(args.pair_summary)
    args.output_dir.mkdir(parents=True, exist_ok=True)
    image_root = args.output_dir / "images"
    image_root.mkdir(parents=True, exist_ok=True)

    copied: dict[str, str] = {}
    map_rows: list[dict[str, str]] = []

    def copy_image(relative: str) -> str:
        if not relative:
            return ""
        source = (args.dataset_root / safe_relative(relative)).resolve()
        base = args.dataset_root.resolve()
        if base not in source.parents or not source.is_file():
            raise RuntimeError(f"Source image not found or path escapes dataset root: {relative}")
        key = relative.replace("\\", "/").casefold()
        if key not in copied:
            destination_name = local_name(relative)
            destination = image_root / destination_name
            shutil.copy2(source, destination)
            copied[key] = destination.relative_to(args.output_dir).as_posix()
        return copied[key]

    for row in image_index:
        copied_path = copy_image(row["relative_path"])
        reference_copy = copy_image(row.get("original_reference_path", ""))
        map_rows.append({
            "relative_path": row["relative_path"],
            "group_id": row["group_id"],
            "split_type": row["split_type"],
            "original_reference_path": row.get("original_reference_path", ""),
            "local_image": copied_path,
            "local_original_reference": reference_copy,
            "used_in_pair_ids": row.get("used_in_pair_ids", ""),
        })

    pair_rows: list[dict[str, str]] = []
    for row in pair_summary:
        ref_a = row.get("original_reference_a", "")
        ref_b = row.get("original_reference_b", "")
        pair_rows.append({
            "pair_id": row["pair_id"],
            "truth": row["truth"],
            "pair_labels": row["pair_labels"],
            "image_a": row["image_a"],
            "image_b": row["image_b"],
            "original_reference_a": ref_a,
            "original_reference_b": ref_b,
            "local_image_a": copy_image(row["image_a"]),
            "local_image_b": copy_image(row["image_b"]),
            "local_original_reference_a": copy_image(ref_a),
            "local_original_reference_b": copy_image(ref_b),
            "best_transform": row["best_transform"],
            "best_score": row["best_score"],
            "native_reported_difference": row["native_reported_difference"],
        })

    with (args.output_dir / "local_image_map.csv").open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(map_rows[0].keys()) if map_rows else [])
        writer.writeheader()
        writer.writerows(map_rows)
    with (args.output_dir / "local_pair_review.csv").open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(pair_rows[0].keys()) if pair_rows else [])
        writer.writeheader()
        writer.writerows(pair_rows)

    print(f"COPIED unique source images/references: {len(copied)}")
    print(f"PAIRS indexed: {len(pair_rows)}")
    print(f"OUTPUT: {args.output_dir}")
    print("Images were copied from the user's local dataset; none are embedded in this script or the diagnostic report artifact.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
