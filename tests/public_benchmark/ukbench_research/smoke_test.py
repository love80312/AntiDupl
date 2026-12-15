#!/usr/bin/env python3
"""Offline deterministic smoke tests for UKBench data preparation and CV analysis."""
from __future__ import annotations

import csv
import itertools
import sys
import tempfile
import zipfile
from pathlib import Path

from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from prepare_ukbench import prepare  # noqa: E402
from analyze_candidate_gate import analyse  # noqa: E402


def write_rows(path: Path, fields: list[str], rows: list[dict[str, object]]) -> None:
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)


def make_fixture(number: int) -> Image.Image:
    image = Image.new("RGB", (96, 72), (35 + number * 7 % 180, 50, 90))
    draw = ImageDraw.Draw(image)
    draw.rectangle((8 + number % 9, 7, 38 + number % 9, 33), outline=(245, 230, 30), width=3)
    draw.line((0, number % 72, 95, (number * 3) % 72), fill=(20, 220, 180), width=2)
    draw.text((45, 44), str(number), fill=(255, 255, 255))
    return image


def main() -> int:
    with tempfile.TemporaryDirectory(prefix="antidupl-ukbench-smoke-") as temp:
        root = Path(temp)
        archive_path = root / "synthetic_ukbench.zip"
        with zipfile.ZipFile(archive_path, "w", compression=zipfile.ZIP_DEFLATED) as archive:
            for number in range(20):
                buffer_path = root / f"ukbench{number:05d}.jpg"
                make_fixture(number).save(buffer_path, format="JPEG", quality=90)
                archive.write(buffer_path, arcname=f"images/ukbench{number:05d}.jpg")

        dataset_root = root / "UKBench"
        prepared = prepare(
            archive_path=archive_path,
            output_root=dataset_root,
            group_count=5,
            seed=12345,
            expected_image_count=20,
            source_group_count=5,
        )
        assert prepared["images"] == 45
        assert prepared["positive_pairs"] == 180
        assert prepared["total_pairs"] == 990

        with (dataset_root / "images.csv").open("r", encoding="utf-8-sig", newline="") as stream:
            manifest = list(csv.DictReader(stream))
        manifest.sort(key=lambda row: row["relative_path"].casefold())

        feature_fields = ["image_a", "image_b", "group_a", "group_b", "split_a", "split_b", "truth",
                          "HOG_8x8x8_distance", "HOG_8x8x8_best_orientation", "HOG_8x8x8_orientation_margin"]
        feature_rows: list[dict[str, object]] = []
        native_fields = ["algorithm", "scan_threshold", "image_a", "image_b", "group_a", "group_b",
                         "split_a", "split_b", "truth", "reported_difference", "threshold_score_estimate", "transform"]
        native_rows: list[dict[str, object]] = []
        for a, b in itertools.combinations(manifest, 2):
            positive = a["group_id"] == b["group_id"]
            score = 0.01 if positive else 0.80
            feature_rows.append({
                "image_a": a["relative_path"], "image_b": b["relative_path"],
                "group_a": a["group_id"], "group_b": b["group_id"],
                "split_a": a["split_type"], "split_b": b["split_type"],
                "truth": "positive" if positive else "negative",
                "HOG_8x8x8_distance": f"{score:.9f}",
                "HOG_8x8x8_best_orientation": "R0",
                "HOG_8x8x8_orientation_margin": "0.10",
            })
            if positive:
                native_rows.append({
                    "algorithm": "BlockSSIM", "scan_threshold": 50,
                    "image_a": a["relative_path"], "image_b": b["relative_path"],
                    "group_a": a["group_id"], "group_b": b["group_id"],
                    "split_a": a["split_type"], "split_b": b["split_type"],
                    "truth": "positive", "reported_difference": 0.500001,
                    "threshold_score_estimate": 0.5, "transform": 0,
                })

        feature_path = root / "feature_pairs.csv"
        native_path = root / "native_pairs.csv"
        write_rows(feature_path, feature_fields, feature_rows)
        write_rows(native_path, native_fields, native_rows)
        result = analyse(dataset_root / "images.csv", feature_path, native_path, root / "analysis")
        assert result["image_count"] == 45
        assert result["total_pairs"] == 990
        assert (root / "analysis" / "Nested_Candidate_OOF_Summary.csv").is_file()
        assert (root / "analysis" / "UKBench_HOG_Gate_Report.md").is_file()

        # Empty Native broad scan must produce a conservative no-match report,
        # not abort an otherwise useful independent-dataset retrieval run.
        empty_native_path = root / "empty_native_pairs.csv"
        write_rows(empty_native_path, native_fields, [])
        empty_result = analyse(dataset_root / "images.csv", feature_path, empty_native_path, root / "analysis_empty_native")
        assert empty_result["native_blockssim_pairs_at_scan50"] == 0

    print("PASS: UKBench archive sampling, transform manifest, pair validation, nested CV and empty-Native fallback.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
