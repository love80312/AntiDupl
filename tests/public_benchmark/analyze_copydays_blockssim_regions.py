#!/usr/bin/env python3
"""Offline 4x4 BlockSSIM region diagnostics for selected INRIA Copydays pairs.

This is a diagnostic reproduction, not a replacement for AntiDupl's native
comparer. It mirrors the 256->32 grayscale thumbnail path with Pillow and
validates its aggregate score against the already-recorded native BlockSSIM
scores for pairs that were returned by the production DLL.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import itertools
import math
from collections import defaultdict
from pathlib import Path, PurePosixPath, PureWindowsPath
from typing import Iterable

import numpy as np
from PIL import Image

TRANSFORMS = [
    ("TURN_0", 0, False, 0),
    ("TURN_90_CCW", 1, False, 1),
    ("TURN_180", 2, False, 2),
    ("TURN_270_CCW", 3, False, 3),
    ("MIRROR_TURN_0", 0, True, 4),
    ("MIRROR_TURN_90_CCW", 1, True, 5),
    ("MIRROR_TURN_180", 2, True, 6),
    ("MIRROR_TURN_270_CCW", 3, True, 7),
]
TRANSFORM_BY_ENUM = {item[3]: item[0] for item in TRANSFORMS}
TRANSFORM_BY_ENUM[-1] = "UNCERTAIN"
C1 = (0.01 * 255.0) ** 2
C2 = (0.03 * 255.0) ** 2


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", newline="", encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def write_csv(path: Path, fieldnames: list[str], rows: Iterable[dict[str, object]]) -> int:
    path.parent.mkdir(parents=True, exist_ok=True)
    count = 0
    with path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=fieldnames, extrasaction="ignore")
        writer.writeheader()
        for row in rows:
            writer.writerow(row)
            count += 1
    return count


def normalize_relpath(value: str) -> str:
    value = value.replace("\\", "/")
    posix = PurePosixPath(value)
    windows = PureWindowsPath(value)
    if posix.is_absolute() or windows.is_absolute() or windows.drive:
        raise RuntimeError(f"Expected a relative Copydays path, got: {value}")
    if any(part in ("", ".", "..") for part in posix.parts):
        raise RuntimeError(f"Unsafe Copydays path: {value}")
    return posix.as_posix()


def path_for(root: Path, relative: str) -> Path:
    rel = normalize_relpath(relative)
    result = (root / Path(*PurePosixPath(rel).parts)).resolve()
    base = root.resolve()
    if base not in result.parents and result != base:
        raise RuntimeError(f"Copydays path escapes dataset root: {relative}")
    if not result.is_file():
        raise RuntimeError(f"Copydays image is missing: {result}")
    return result


def read_gray32(path: Path) -> np.ndarray:
    """Mirror DataCollector's grayscale 256-square then three 2x reductions.

    Native AntiDupl uses SIMD grayscale conversion and its own area-resize
    implementation. Pillow's L conversion/BOX filter is intentionally treated
    as a diagnostic replica; candidate rows are cross-checked against native
    reported scores in the output validation report.
    """
    with Image.open(path) as source:
        source.load()
        gray = source.convert("L")
        resample = (Image.Resampling.BILINEAR
                    if gray.width < 256 or gray.height < 256
                    else Image.Resampling.BOX)
        gray = gray.resize((256, 256), resample=resample)

    data = np.asarray(gray, dtype=np.uint16)
    for _ in range(3):
        a = data[0::2, 0::2]
        b = data[0::2, 1::2]
        c = data[1::2, 0::2]
        d = data[1::2, 1::2]
        # Rounded arithmetic mean, matching the usual 2x2 reduction rule.
        data = ((a + b + c + d + 2) // 4).astype(np.uint16)
    result = data.astype(np.uint8)
    if result.shape != (32, 32):
        raise RuntimeError(f"Unexpected reduced thumbnail shape for {path}: {result.shape}")
    return result


def ssim_region_difference(a: np.ndarray, b: np.ndarray) -> float:
    if a.shape != b.shape or a.size == 0:
        return 100.0
    if np.array_equal(a, b):
        return 0.0

    aa = a.astype(np.float64, copy=False)
    bb = b.astype(np.float64, copy=False)
    n = float(aa.size)
    sum_a = float(np.sum(aa, dtype=np.float64))
    sum_b = float(np.sum(bb, dtype=np.float64))
    square_a = float(np.sum(aa * aa, dtype=np.float64))
    square_b = float(np.sum(bb * bb, dtype=np.float64))
    correlation = float(np.sum(aa * bb, dtype=np.float64))

    average_a = sum_a / n
    average_b = sum_b / n
    variance_a = max(0.0, square_a / n - average_a * average_a)
    variance_b = max(0.0, square_b / n - average_b * average_b)
    covariance = correlation / n - average_a * average_b
    denominator = ((average_a * average_a + average_b * average_b + C1) *
                   (variance_a + variance_b + C2))
    if denominator <= 0.0:
        return 100.0
    ssim = ((2.0 * average_a * average_b + C1) *
            (2.0 * covariance + C2) / denominator)
    return max(0.0, 100.0 * (1.0 - ssim))


def block_metrics(first: np.ndarray, second: np.ndarray) -> tuple[list[float], float, float, float]:
    scores: list[float] = []
    weighted = 0.0
    total_area = 0.0
    worst = 0.0
    for by in range(4):
        top = 32 * by // 4
        bottom = 32 * (by + 1) // 4
        for bx in range(4):
            left = 32 * bx // 4
            right = 32 * (bx + 1) // 4
            region_a = first[top:bottom, left:right]
            region_b = second[top:bottom, left:right]
            area = float(region_a.shape[0] * region_a.shape[1])
            difference = ssim_region_difference(region_a, region_b)
            scores.append(difference)
            weighted += difference * area
            total_area += area
            worst = max(worst, difference)
    if total_area <= 0:
        return scores, 100.0, 100.0, 100.0
    weighted_mean = weighted / total_area
    aggregate = 0.8 * weighted_mean + 0.2 * worst
    return scores, weighted_mean, worst, aggregate


def transform_image(image: np.ndarray, quarter_turns_ccw: int, mirror: bool) -> np.ndarray:
    transformed = np.rot90(image, k=quarter_turns_ccw)
    if mirror:
        transformed = np.fliplr(transformed)
    return np.ascontiguousarray(transformed)


def image_key(value: str) -> str:
    return normalize_relpath(value).casefold()


def make_pair_key(first: str, second: str) -> tuple[str, str]:
    a, b = image_key(first), image_key(second)
    return (a, b) if a <= b else (b, a)


def safe_float(row: dict[str, str], key: str) -> float | None:
    value = row.get(key, "")
    if value is None or value == "":
        return None
    result = float(value)
    if not math.isfinite(result):
        raise RuntimeError(f"Non-finite value in {key}: {value}")
    return result


def analyse(dataset_root: Path, manifest_path: Path, pair_scores_path: Path,
            operating_points_path: Path, output_dir: Path) -> dict[str, object]:
    manifest = read_csv(manifest_path)
    required_manifest = {"relative_path", "group_id", "split_type", "is_reference"}
    if not manifest or not required_manifest.issubset(manifest[0]):
        raise RuntimeError("Copydays manifest is missing required columns.")

    images_by_path: dict[str, dict[str, str]] = {}
    references_by_group: dict[str, str] = {}
    strong_by_group: dict[str, list[str]] = defaultdict(list)
    for row in manifest:
        rel = normalize_relpath(row["relative_path"])
        key = rel.casefold()
        if key in images_by_path:
            raise RuntimeError(f"Duplicate image path in Copydays manifest: {rel}")
        row["relative_path"] = rel
        images_by_path[key] = row
        if row["is_reference"] == "1":
            group = row["group_id"]
            if group in references_by_group:
                raise RuntimeError(f"Multiple original references for Copydays group {group}")
            references_by_group[group] = rel
        if row["split_type"].lower() == "strong":
            strong_by_group[row["group_id"]].append(rel)
        path_for(dataset_root, rel)

    if not references_by_group:
        raise RuntimeError("No original reference rows were found in Copydays_images.csv.")
    for group in strong_by_group:
        if group not in references_by_group:
            raise RuntimeError(f"Strong images have no original reference for group {group}")

    score_rows = read_csv(pair_scores_path)
    operating_rows = read_csv(operating_points_path)
    max_f1 = next((r for r in operating_rows
                   if r.get("algorithm") == "BlockSSIM" and r.get("operating_point") == "maximum_f1"
                   and r.get("available") == "yes"), None)
    if max_f1 is None:
        raise RuntimeError("No BlockSSIM maximum_f1 operating point was found.")
    max_f1_threshold = float(max_f1["threshold"])

    blockssim_rows = [r for r in score_rows if r.get("algorithm") == "BlockSSIM"]
    candidate_by_key: dict[tuple[str, str], dict[str, str]] = {}
    for row in blockssim_rows:
        a = normalize_relpath(row["image_a"])
        b = normalize_relpath(row["image_b"])
        first = images_by_path.get(image_key(a))
        second = images_by_path.get(image_key(b))
        if first is None or second is None or image_key(a) == image_key(b):
            raise RuntimeError(f"Native BlockSSIM report contains an unknown/self pair: {a}, {b}")
        if row.get("group_a") != first["group_id"] or row.get("group_b") != second["group_id"]:
            raise RuntimeError(f"Native BlockSSIM group IDs disagree with the manifest: {a}, {b}")
        if row.get("split_a") != first["split_type"] or row.get("split_b") != second["split_type"]:
            raise RuntimeError(f"Native BlockSSIM split labels disagree with the manifest: {a}, {b}")
        expected_truth = "positive" if first["group_id"] == second["group_id"] else "negative"
        if row.get("truth") != expected_truth:
            raise RuntimeError(f"Native BlockSSIM truth label disagrees with the manifest: {a}, {b}")
        key = make_pair_key(a, b)
        if key in candidate_by_key:
            raise RuntimeError(f"Duplicate BlockSSIM pair in report: {a}, {b}")
        candidate_by_key[key] = row

    pairs: dict[tuple[str, str], dict[str, object]] = {}

    def add_pair(a: str, b: str, label: str, native_row: dict[str, str] | None = None) -> None:
        a = normalize_relpath(a)
        b = normalize_relpath(b)
        key = make_pair_key(a, b)
        if key not in pairs:
            pairs[key] = {
                "image_a": a, "image_b": b, "labels": set(),
                "native_row": native_row,
            }
        pair = pairs[key]
        pair["labels"].add(label)  # type: ignore[union-attr]
        if native_row is not None:
            pair["native_row"] = native_row

    # Keep all 36 pairs returned by the native broad BlockSSIM scan.
    for row in blockssim_rows:
        add_pair(row["image_a"], row["image_b"], "BlockSSIM_returned_at_scan50", row)
        threshold_score = safe_float(row, "threshold_score_estimate")
        if row["truth"] == "negative" and threshold_score is not None and threshold_score <= max_f1_threshold + 1e-12:
            add_pair(row["image_a"], row["image_b"], "false_positive_at_maxF1", row)

    # Include every Strong-Strong same-source pair, including pairs not emitted
    # by AntiDupl at the scan maximum. This is the central missed-positive audit.
    strong_pair_count = 0
    for group, files in sorted(strong_by_group.items()):
        for a, b in itertools.combinations(sorted(files), 2):
            strong_pair_count += 1
            add_pair(a, b, "StrongStrong_ground_truth_positive", candidate_by_key.get(make_pair_key(a, b)))

    cache: dict[str, np.ndarray] = {}

    def get_thumbnail(relative: str) -> np.ndarray:
        key = image_key(relative)
        if key not in cache:
            cache[key] = read_gray32(path_for(dataset_root, relative))
        return cache[key]

    region_rows: list[dict[str, object]] = []
    summary_rows: list[dict[str, object]] = []
    image_pairs_used: dict[str, set[str]] = defaultdict(set)
    image_records: dict[str, dict[str, str]] = {}

    pair_items = sorted(pairs.items(), key=lambda item: item[0])
    for pair_index, (key, pair) in enumerate(pair_items, 1):
        pair_id = f"P{pair_index:04d}"
        image_a = str(pair["image_a"])
        image_b = str(pair["image_b"])
        row_a = images_by_path[image_key(image_a)]
        row_b = images_by_path[image_key(image_b)]
        group_a, group_b = row_a["group_id"], row_b["group_id"]
        truth = "positive" if group_a == group_b else "negative"
        split_a, split_b = row_a["split_type"], row_b["split_type"]
        reference_a = references_by_group.get(group_a, "")
        reference_b = references_by_group.get(group_b, "")
        image_pairs_used[image_key(image_a)].add(pair_id)
        image_pairs_used[image_key(image_b)].add(pair_id)
        image_records[image_key(image_a)] = row_a
        image_records[image_key(image_b)] = row_b

        native_row = pair["native_row"]
        native_difference = safe_float(native_row, "reported_difference") if native_row else None
        native_transform_value = int(float(native_row["transform"])) if native_row and native_row.get("transform") else None
        native_transform = TRANSFORM_BY_ENUM.get(native_transform_value, "") if native_transform_value is not None else ""

        first_thumb = get_thumbnail(image_a)
        second_thumb = get_thumbnail(image_b)
        pair_metrics: list[dict[str, object]] = []
        for transform_name, quarter_turns, mirror, transform_value in TRANSFORMS:
            transformed = transform_image(second_thumb, quarter_turns, mirror)
            blocks, weighted_mean, worst, aggregate = block_metrics(first_thumb, transformed)
            record: dict[str, object] = {
                "pair_id": pair_id,
                "image_a": image_a,
                "image_b": image_b,
                "group_a": group_a,
                "group_b": group_b,
                "split_a": split_a,
                "split_b": split_b,
                "truth": truth,
                "pair_labels": ";".join(sorted(pair["labels"])),  # type: ignore[arg-type]
                "transform_enum": transform_value,
                "transform": transform_name,
                "weighted_mean": f"{weighted_mean:.9f}",
                "worst_block": f"{worst:.9f}",
                "aggregate": f"{aggregate:.9f}",
                "native_reported_difference": "" if native_difference is None else f"{native_difference:.9f}",
                "native_transform": native_transform,
            }
            for block_index, score in enumerate(blocks):
                record[f"block_{block_index:02d}"] = f"{score:.9f}"
            region_rows.append(record)
            pair_metrics.append({
                "transform": transform_name,
                "transform_enum": transform_value,
                "weighted_mean": weighted_mean,
                "worst_block": worst,
                "aggregate": aggregate,
            })

        ranked = sorted(pair_metrics, key=lambda r: (float(r["aggregate"]), int(r["transform_enum"])))
        best, second = ranked[0], ranked[1]
        native_score = ""
        inverse_native_score = ""
        best_native_delta = ""
        if native_transform_value is not None and native_transform_value in range(8):
            native_match = next(r for r in pair_metrics if r["transform_enum"] == native_transform_value)
            native_score = f"{float(native_match['aggregate']):.9f}"
            inverse_value = 3 if native_transform_value == 1 else (1 if native_transform_value == 3 else native_transform_value)
            inverse_match = next(r for r in pair_metrics if r["transform_enum"] == inverse_value)
            inverse_native_score = f"{float(inverse_match['aggregate']):.9f}"
        if native_difference is not None:
            # Result export may canonicalize pair path order and invert 90/270
            # degree labels. The minimum over all eight relative transforms is
            # direction-invariant and is the safer aggregate calibration check.
            best_native_delta = f"{abs(float(best['aggregate']) - native_difference):.9f}"

        summary_rows.append({
            "pair_id": pair_id,
            "image_a": image_a,
            "image_b": image_b,
            "group_a": group_a,
            "group_b": group_b,
            "split_a": split_a,
            "split_b": split_b,
            "truth": truth,
            "pair_labels": ";".join(sorted(pair["labels"])),  # type: ignore[arg-type]
            "original_reference_a": reference_a,
            "original_reference_b": reference_b,
            "native_reported_difference": "" if native_difference is None else f"{native_difference:.9f}",
            "native_transform": native_transform,
            "best_transform": best["transform"],
            "best_score": f"{float(best['aggregate']):.9f}",
            "second_transform": second["transform"],
            "second_score": f"{float(second['aggregate']):.9f}",
            "best_second_margin": f"{float(second['aggregate']) - float(best['aggregate']):.9f}",
            "score_at_native_transform": native_score,
            "score_at_inverse_native_transform": inverse_native_score,
            "abs_delta_best_score_vs_native": best_native_delta,
        })

    image_index_rows: list[dict[str, object]] = []
    for key, row in sorted(image_records.items()):
        group = row["group_id"]
        image_index_rows.append({
            "relative_path": row["relative_path"],
            "image_id": row.get("image_id", ""),
            "group_id": group,
            "split_type": row["split_type"],
            "is_reference": row["is_reference"],
            "original_reference_path": references_by_group.get(group, ""),
            "used_in_pair_ids": ";".join(sorted(image_pairs_used[key])),
        })

    native_deltas = [
        float(row["abs_delta_best_score_vs_native"])
        for row in summary_rows
        if row["abs_delta_best_score_vs_native"] != ""
    ]
    if native_deltas:
        mean_abs = sum(native_deltas) / len(native_deltas)
        sorted_deltas = sorted(native_deltas)
        p95 = sorted_deltas[min(len(sorted_deltas) - 1, math.ceil(0.95 * len(sorted_deltas)) - 1)]
        max_abs = max(native_deltas)
    else:
        mean_abs = p95 = max_abs = 0.0

    output_dir.mkdir(parents=True, exist_ok=True)
    region_fields = [
        "pair_id", "image_a", "image_b", "group_a", "group_b", "split_a", "split_b",
        "truth", "pair_labels", "transform_enum", "transform", "weighted_mean", "worst_block",
        "aggregate", "native_reported_difference", "native_transform",
        *[f"block_{i:02d}" for i in range(16)],
    ]
    summary_fields = [
        "pair_id", "image_a", "image_b", "group_a", "group_b", "split_a", "split_b", "truth",
        "pair_labels", "original_reference_a", "original_reference_b",
        "native_reported_difference", "native_transform", "best_transform", "best_score",
        "second_transform", "second_score", "best_second_margin",
        "score_at_native_transform", "score_at_inverse_native_transform",
        "abs_delta_best_score_vs_native",
    ]
    image_fields = [
        "relative_path", "image_id", "group_id", "split_type", "is_reference",
        "original_reference_path", "used_in_pair_ids",
    ]
    write_csv(output_dir / "copydays_blockssim_regions.csv", region_fields, region_rows)
    write_csv(output_dir / "copydays_blockssim_pair_summary.csv", summary_fields, summary_rows)
    write_csv(output_dir / "copydays_blockssim_image_index.csv", image_fields, image_index_rows)

    validation_rows = [{
        "metric": "pairs_with_native_scores",
        "value": str(len(native_deltas)),
        "interpretation": "Only returned BlockSSIM pairs can be calibrated against a native aggregate score.",
    }, {
        "metric": "mean_absolute_delta",
        "value": f"{mean_abs:.9f}",
        "interpretation": "Absolute delta between the best of all eight Pillow replica orientations and the native reported score; this avoids pair-order rotation inversion.",
    }, {
        "metric": "p95_absolute_delta",
        "value": f"{p95:.9f}",
        "interpretation": "Use as a calibration warning; do not treat this diagnostic replica as production output.",
    }, {
        "metric": "max_absolute_delta",
        "value": f"{max_abs:.9f}",
        "interpretation": "Large differences indicate preprocessing/rounding drift and require caution.",
    }, {
        "metric": "blockssim_max_f1_threshold",
        "value": f"{max_f1_threshold:.9f}",
        "interpretation": "Copied from the existing native Copydays operating-point report.",
    }, {
        "metric": "strongstrong_positive_pairs",
        "value": str(strong_pair_count),
        "interpretation": "All same-group pairs where both images belong to the Strong split.",
    }, {
        "metric": "diagnostic_pair_count",
        "value": str(len(pair_items)),
        "interpretation": "Union of all native BlockSSIM candidates and all Strong-Strong positive pairs.",
    }]
    write_csv(output_dir / "copydays_blockssim_validation.csv",
              ["metric", "value", "interpretation"], validation_rows)

    readme = [
        "AntiDupl Copydays BlockSSIM region diagnostics",
        "",
        f"Manifest images: {len(manifest)}",
        f"Native BlockSSIM candidates in source artifact: {len(blockssim_rows)}",
        f"Strong-Strong positive pairs: {strong_pair_count}",
        f"Pairs diagnosed: {len(pair_items)}",
        f"Pairs with native scores for calibration: {len(native_deltas)}",
        f"Mean absolute calibration delta: {mean_abs:.6f}",
        f"95th percentile absolute calibration delta: {p95:.6f}",
        f"Maximum absolute calibration delta: {max_abs:.6f}",
        "",
        "IMPORTANT: This is an independent diagnostic reproduction of the 32x32",
        "grayscale thumbnail and 4x4 BlockSSIM calculation. Pillow grayscale/resize",
        "rounding is not guaranteed to be bit-identical to AntiDupl's SIMD pipeline.",
        "The validation CSV compares the best score over all eight orientations with native returned scores; native path canonicalization can reverse 90/270 labels.",
        "If calibration deltas are large, use the region patterns qualitatively only",
        "and do not change production thresholds or comparison logic from this report.",
        "",
        "No Copydays images are written to the report directory or uploaded as artifacts.",
        "The workflow deletes the downloaded image dataset before uploading these CSV files.",
        "",
        "To copy the diagnostic images and their Original references locally, use",
        "materialize_copydays_diagnostic_images.py with your own extracted Copydays dataset.",
    ]
    (output_dir / "README_診斷報告.txt").write_text("\n".join(readme) + "\n", encoding="utf-8")
    return {
        "manifest_images": len(manifest),
        "native_candidates": len(blockssim_rows),
        "strongstrong_pairs": strong_pair_count,
        "diagnostic_pairs": len(pair_items),
        "native_calibration_pairs": len(native_deltas),
        "mean_absolute_delta": mean_abs,
        "p95_absolute_delta": p95,
        "max_absolute_delta": max_abs,
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dataset-root", type=Path, required=True,
                        help="Extracted Copydays directory containing raw/ and images.csv.")
    parser.add_argument("--manifest", type=Path, required=True,
                        help="Copydays_images.csv from the native benchmark artifact.")
    parser.add_argument("--pair-scores", type=Path, required=True,
                        help="copydays_threshold_pair_scores.csv from the native benchmark artifact.")
    parser.add_argument("--operating-points", type=Path, required=True,
                        help="copydays_threshold_operating_points.csv from the native benchmark artifact.")
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    try:
        result = analyse(args.dataset_root, args.manifest, args.pair_scores,
                         args.operating_points, args.output_dir)
    except Exception as exc:  # noqa: BLE001 - CLI reports one actionable error
        parser.exit(1, f"ERROR: {exc}\n")
    print("COPYDAYS BLOCKSSIM REGION DIAGNOSTICS COMPLETE")
    for key, value in result.items():
        print(f"{key}={value}")
    print(f"WROTE {args.output_dir / 'copydays_blockssim_regions.csv'}")
    print(f"WROTE {args.output_dir / 'copydays_blockssim_pair_summary.csv'}")
    print(f"WROTE {args.output_dir / 'copydays_blockssim_image_index.csv'}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
