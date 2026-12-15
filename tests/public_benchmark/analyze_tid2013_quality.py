#!/usr/bin/env python3
"""Join AntiDupl's native image-quality scores to TID2013 MOS and report SROCC.

This is diagnostic correlation analysis only. MOS is not converted into binary
blur/blockiness detector ground truth and does not change production thresholds.
"""
from __future__ import annotations

import argparse
import csv
import math
from collections import defaultdict
from pathlib import Path

DISTORTION_NAMES = {
    1: "additive_gaussian_noise", 2: "chromatic_noise", 3: "spatially_correlated_noise",
    4: "masked_noise", 5: "high_frequency_noise", 6: "impulse_noise", 7: "quantization_noise",
    8: "gaussian_blur", 9: "image_denoising", 10: "jpeg_compression", 11: "jpeg2000_compression",
    12: "jpeg_transmission_errors", 13: "jpeg2000_transmission_errors", 14: "non_eccentricity_pattern_noise",
    15: "local_blockwise_distortion", 16: "mean_shift", 17: "contrast_change", 18: "saturation_change",
    19: "multiplicative_gaussian_noise", 20: "comfort_noise", 21: "lossy_compression_noisy_images",
    22: "color_quantization_dither", 23: "chromatic_aberration", 24: "sparse_sampling_reconstruction",
}


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", newline="", encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def average_ranks(values: list[float]) -> list[float]:
    order = sorted(range(len(values)), key=lambda i: values[i])
    ranks = [0.0] * len(values)
    cursor = 0
    while cursor < len(order):
        end = cursor + 1
        while end < len(order) and values[order[end]] == values[order[cursor]]:
            end += 1
        # 1-based average rank for ties.
        rank = ((cursor + 1) + end) / 2.0
        for pos in range(cursor, end):
            ranks[order[pos]] = rank
        cursor = end
    return ranks


def pearson(first: list[float], second: list[float]) -> float | None:
    if len(first) != len(second) or len(first) < 2:
        return None
    mean_a = sum(first) / len(first)
    mean_b = sum(second) / len(second)
    cov = sum((a - mean_a) * (b - mean_b) for a, b in zip(first, second))
    var_a = sum((a - mean_a) ** 2 for a in first)
    var_b = sum((b - mean_b) ** 2 for b in second)
    denominator = math.sqrt(var_a * var_b)
    return None if denominator == 0 else cov / denominator


def spearman(first: list[float], second: list[float]) -> float | None:
    if len(first) < 2:
        return None
    a = average_ranks(first)
    b = average_ranks(second)
    return pearson(a, b)


def fmt(value: float | None) -> str:
    return "" if value is None else f"{value:.6f}"


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--measurements", type=Path, required=True,
                        help="CSV emitted by AntiDuplImageQualityDataset.exe.")
    parser.add_argument("--mos", type=Path, required=True,
                        help="TID2013_AntiDupl/tid2013_mos.csv.")
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()

    measurements = read_csv(args.measurements)
    mos_rows = read_csv(args.mos)
    score_by_id: dict[str, dict[str, str]] = {}
    for row in measurements:
        case_id = row.get("case_id", "")
        if not case_id:
            continue
        if case_id in score_by_id:
            raise RuntimeError(f"Duplicate native metric record for {case_id}")
        score_by_id[case_id] = row
    if len(score_by_id) < 3025:
        raise RuntimeError(f"Expected 3,025 native measurement rows (25 references + 3,000 distorted), found {len(score_by_id)}")

    joined: list[dict[str, str]] = []
    for row in mos_rows:
        case_id = row["case_id"]
        measured = score_by_id.get(case_id)
        if measured is None:
            raise RuntimeError(f"No native metric row found for TID2013 item {case_id}")
        decode_status = measured.get("decode_status", "")
        if decode_status != "0":
            raise RuntimeError(f"AntiDupl failed to decode TID2013 image {row['filename']}: status={decode_status}")
        joined.append({
            "case_id": case_id,
            "filename": row["filename"],
            "reference_id": row["reference_id"],
            "distortion_id": row["distortion_id"],
            "distortion_name": row["distortion_name"],
            "strength_level": row["strength_level"],
            "mos": row["mos"],
            "blur_score": measured["blur_score"],
            "blockiness_score": measured["blockiness_score"],
        })

    if len(joined) != 3000:
        raise RuntimeError(f"Expected exactly 3,000 joined TID2013 measurements, found {len(joined)}")

    args.output_dir.mkdir(parents=True, exist_ok=True)
    detailed_path = args.output_dir / "tid2013_joined_measurements.csv"
    with detailed_path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(joined[0].keys()))
        writer.writeheader()
        writer.writerows(joined)

    by_distortion: dict[int, list[dict[str, str]]] = defaultdict(list)
    for row in joined:
        by_distortion[int(row["distortion_id"])].append(row)

    summary_rows: list[dict[str, str]] = []
    selections: list[tuple[str, list[dict[str, str]]]] = [("ALL_DISTORTIONS", joined)]
    for distortion_id in range(1, 25):
        name = DISTORTION_NAMES[distortion_id]
        rows = by_distortion[distortion_id]
        selections.append((f"{distortion_id:02d}_{name}", rows))
        for level in range(1, 6):
            selections.append((f"{distortion_id:02d}_{name}_level_{level}",
                               [r for r in rows if int(r["strength_level"]) == level]))

    for label, rows in selections:
        mos = [float(r["mos"]) for r in rows]
        blur = [float(r["blur_score"]) for r in rows]
        blockiness = [float(r["blockiness_score"]) for r in rows]
        summary_rows.append({
            "subset": label,
            "sample_count": str(len(rows)),
            "mean_mos": fmt(sum(mos) / len(mos) if mos else None),
            "mean_blur_score": fmt(sum(blur) / len(blur) if blur else None),
            "mean_blockiness_score": fmt(sum(blockiness) / len(blockiness) if blockiness else None),
            "spearman_blur_vs_mos": fmt(spearman(blur, mos)),
            "spearman_blockiness_vs_mos": fmt(spearman(blockiness, mos)),
        })

    summary_path = args.output_dir / "tid2013_spearman_summary.csv"
    with summary_path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(summary_rows[0].keys()))
        writer.writeheader()
        writer.writerows(summary_rows)

    for row in summary_rows:
        if row["subset"] in {
            "ALL_DISTORTIONS", "08_gaussian_blur", "10_jpeg_compression",
            "11_jpeg2000_compression", "12_jpeg_transmission_errors",
            "13_jpeg2000_transmission_errors", "15_local_blockwise_distortion",
        }:
            print(
                f"{row['subset']}: n={row['sample_count']} "
                f"SROCC(blur,MOS)={row['spearman_blur_vs_mos']} "
                f"SROCC(blockiness,MOS)={row['spearman_blockiness_vs_mos']}"
            )
    print("NOTE: MOS measures subjective quality (higher is better); these correlations are diagnostic, not detector accuracy or production threshold calibration.")
    print(f"WROTE {detailed_path}")
    print(f"WROTE {summary_path}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
