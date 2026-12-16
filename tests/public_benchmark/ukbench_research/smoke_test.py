#!/usr/bin/env python3
"""Offline deterministic smoke tests for UKBench preparation, adapter and CV analysis."""
from __future__ import annotations

import csv
import itertools
import subprocess
import sys
import tempfile
import zipfile
from pathlib import Path

from PIL import Image, ImageDraw

HERE = Path(__file__).resolve().parent
BENCHMARK_ROOT = HERE.parent
FEATURE_SCRIPT = BENCHMARK_ROOT / "feature_research" / "copydays_feature_research.py"
sys.path.insert(0, str(HERE))
from prepare_ukbench import prepare  # noqa: E402
from analyze_candidate_gate import analyse  # noqa: E402


def write_rows(path: Path, fields: list[str], rows: list[dict[str, object]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)


def read_rows(path: Path) -> list[dict[str, str]]:
    with path.open("r", encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def make_fixture(number: int) -> Image.Image:
    image = Image.new("RGB", (96, 72), (35 + number * 7 % 180, 50, 90))
    draw = ImageDraw.Draw(image)
    draw.rectangle((8 + number % 9, 7, 38 + number % 9, 33), outline=(245, 230, 30), width=3)
    draw.line((0, number % 72, 95, (number * 3) % 72), fill=(20, 220, 180), width=2)
    draw.text((45, 44), str(number), fill=(255, 255, 255))
    return image


def run_feature_adapter_smoke_test(dataset_root: Path, report_root: Path) -> None:
    """Execute the actual shared feature scorer through the UKBench adapter."""
    if not FEATURE_SCRIPT.is_file():
        raise RuntimeError(f"Shared feature-research source is missing: {FEATURE_SCRIPT}")
    report_root.mkdir(parents=True, exist_ok=True)

    manifest_path = dataset_root / "images.csv"
    native_path = report_root / "native_operating_points.csv"
    output_dir = report_root / "adapter_feature_output"
    output_dir.mkdir(parents=True, exist_ok=True)
    write_rows(
        native_path,
        [
            "algorithm", "available", "operating_point", "threshold", "true_positive",
            "false_positive", "true_negative", "false_negative", "precision", "recall",
            "specificity", "f1",
        ],
        [{
            "algorithm": "BlockSSIM", "available": "yes", "operating_point": "maximum_f1",
            "threshold": "0.5", "true_positive": 1, "false_positive": 0,
            "true_negative": 1, "false_negative": 0, "precision": 1.0,
            "recall": 0.5, "specificity": 1.0, "f1": 2 / 3,
        }],
    )

    command = [
        sys.executable,
        str(HERE / "run_ukbench_feature_research.py"),
        "--source-script", str(FEATURE_SCRIPT),
        "--dataset-root", str(dataset_root),
        "--manifest", str(manifest_path),
        "--output-dir", str(output_dir),
        "--native-operating-points", str(native_path),
        "--chunk-size", "8",
        # Five groups × nine images = 45 images, 180 positive pairs and 810 negative pairs.
        # These overrides exercise the production adapter with a small deterministic corpus.
        "--expected-image-count", "45",
        "--expected-positive-pairs", "180",
        "--expected-negative-pairs", "810",
    ]
    completed = subprocess.run(command, capture_output=True, text=True, check=False)
    if completed.returncode != 0:
        raise RuntimeError(
            "UKBench adapter end-to-end smoke test failed.\n"
            f"Command: {' '.join(command)}\n"
            f"stdout:\n{completed.stdout}\n"
            f"stderr:\n{completed.stderr}"
        )

    pair_rows = read_rows(output_dir / "copydays_feature_research_pair_scores.csv")
    validation_rows = read_rows(output_dir / "copydays_feature_research_validation.csv")
    validation = {row["metric"]: row["value"] for row in validation_rows}
    validation_notes = {row["metric"]: row["note"] for row in validation_rows}
    comparison = read_rows(output_dir / "copydays_feature_research_comparison.csv")
    native_rows = [
        row for row in comparison
        if row.get("method") == "AntiDupl_Native_BlockSSIM"
        and row.get("operating_point") == "maximum_f1"
    ]
    if len(pair_rows) != 990:
        raise RuntimeError(f"Adapter produced {len(pair_rows)} feature pairs; expected 990.")
    expected_metrics = {
        "image_count": "45",
        "total_pair_count": "990",
        "positive_pair_count": "180",
        "negative_pair_count": "810",
        "pair_orientation_evaluations": str(990 * 8),
    }
    for key, expected in expected_metrics.items():
        if validation.get(key) != expected:
            raise RuntimeError(
                f"Adapter validation metric {key!r} was {validation.get(key)!r}; expected {expected!r}."
            )
    if len(native_rows) != 1:
        raise RuntimeError("Adapter output did not preserve the Native BlockSSIM maximum_f1 baseline row.")
    readme_path = output_dir / "README_UKBench_Feature_Research.txt"
    if not readme_path.is_file():
        raise RuntimeError("Adapter did not rename the generated feature-research README for UKBench.")
    readme_text = readme_path.read_text(encoding="utf-8")
    if "AntiDupl UKBench Feature Research" not in readme_text:
        raise RuntimeError("Adapter README does not identify the UKBench research report.")
    if validation_notes.get("image_count") != "UKBench transformed-sample images.":
        raise RuntimeError(
            "Adapter validation metadata still describes the active corpus as Copydays Original + Strong."
        )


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

        # Run the complete real feature scorer, using only a small synthetic corpus.
        # This verifies the adapter, transformed population guard, all-pairs scoring,
        # output schema and Native baseline hand-off—not just string replacement.
        run_feature_adapter_smoke_test(dataset_root, root / "adapter_reports")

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

    print("PASS: UKBench archive sampling, real feature-adapter execution, all-pairs scoring, nested CV and empty-Native fallback.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
