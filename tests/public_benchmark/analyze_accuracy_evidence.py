#!/usr/bin/env python3
"""Summarize AntiDupl quality and Copydays evidence without tuning production thresholds.

Standard-library only. Invalid-container rows and `observe` labels are excluded
from binary confusion matrices. TID2013 MOS is intentionally not binarized.
"""
from __future__ import annotations

import argparse
import csv
import math
import statistics
from collections import defaultdict
from pathlib import Path
from typing import Any, Optional

CURRENT = {"blur": 4.0, "blockiness": 10.0}
GRIDS = {
    "blur_score": (1, 2, 3, 4, 5, 6),
    "blockiness_score": (5, 10, 15, 20),
    "spatial_blur_candidate_score": (1, 2, 3, 4, 5),
    "spatial_blur_strongest_tile_score": (1, 2, 3, 4, 5),
    "spatial_blur_median_tile_score": (1, 2, 3, 4, 5),
}


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", newline="", encoding="utf-8-sig") as stream:
        reader = csv.DictReader(stream)
        if not reader.fieldnames:
            raise ValueError(f"CSV has no header: {path}")
        return list(reader)


def write_csv(path: Path, columns: list[str], rows: list[dict[str, Any]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=columns, extrasaction="ignore")
        writer.writeheader()
        writer.writerows(rows)


def number(value: Any) -> Optional[float]:
    try:
        result = float(value)
    except (TypeError, ValueError):
        return None
    return result if math.isfinite(result) else None


def wilson(successes: int, total: int) -> tuple[Optional[float], Optional[float]]:
    if total <= 0:
        return None, None
    z = 1.959963984540054
    p = successes / total
    z2 = z * z
    den = 1 + z2 / total
    center = (p + z2 / (2 * total)) / den
    margin = z * math.sqrt(p * (1 - p) / total + z2 / (4 * total * total)) / den
    return max(0.0, center - margin), min(1.0, center + margin)


def metric(rows: list[dict[str, Any]], truth_key: str, score_key: str, threshold: float) -> dict[str, Any]:
    tp = fp = tn = fn = 0
    for row in rows:
        truth = str(row.get(truth_key, "")).strip().lower()
        score = number(row.get(score_key))
        if truth not in ("positive", "negative") or score is None:
            continue
        pred = score > threshold
        if truth == "positive":
            tp += int(pred)
            fn += int(not pred)
        else:
            fp += int(pred)
            tn += int(not pred)
    pos, neg = tp + fn, tn + fp
    precision = tp / (tp + fp) if tp + fp else 0.0
    recall = tp / pos if pos else 0.0
    specificity = tn / neg if neg else 0.0
    f1 = (2 * precision * recall / (precision + recall)) if precision + recall else 0.0
    rlo, rhi = wilson(tp, pos)
    slo, shi = wilson(tn, neg)
    return {
        "positive_n": pos, "negative_n": neg, "tp": tp, "fp": fp, "tn": tn, "fn": fn,
        "precision": precision, "recall": recall, "specificity": specificity, "f1": f1,
        "recall_95ci_low": rlo, "recall_95ci_high": rhi,
        "specificity_95ci_low": slo, "specificity_95ci_high": shi,
    }


def merge_quality(
    measurements: list[dict[str, str]],
    diagnostics: Optional[list[dict[str, str]]],
) -> list[dict[str, Any]]:
    by_id: dict[str, dict[str, str]] = {}
    for row in measurements:
        key = row.get("case_id", "").strip()
        if not key or key in by_id:
            raise ValueError(f"Empty or duplicate quality case_id: {key!r}")
        by_id[key] = dict(row)
    if diagnostics:
        seen: set[str] = set()
        for row in diagnostics:
            key = row.get("case_id", "").strip()
            if not key or key in seen:
                raise ValueError(f"Empty or duplicate diagnostic case_id: {key!r}")
            seen.add(key)
            if key in by_id:
                by_id[key].update(row)
    # Container corruption is not an image-quality detection sample.
    return [r for r in by_id.values() if r.get("container_truth", "").lower() != "invalid"]


def score_distribution(rows: list[dict[str, Any]], truth_key: str, score_key: str) -> list[dict[str, Any]]:
    grouped: dict[str, list[float]] = defaultdict(list)
    for row in rows:
        truth = str(row.get(truth_key, "")).strip().lower()
        score = number(row.get(score_key))
        if truth in ("positive", "negative", "observe") and score is not None:
            grouped[truth].append(score)
    result = []
    for truth in ("positive", "negative", "observe"):
        vals = sorted(grouped.get(truth, []))
        if vals:
            p90_index = min(len(vals) - 1, max(0, math.ceil(len(vals) * .9) - 1))
            result.append({
                "truth": truth, "score": score_key, "n": len(vals),
                "min": vals[0], "median": statistics.median(vals),
                "p90": vals[p90_index], "max": vals[-1],
            })
    return result


def make_quality_reports(rows: list[dict[str, Any]], out: Path) -> dict[str, Any]:
    threshold_rows: list[dict[str, Any]] = []
    dist_rows: list[dict[str, Any]] = []
    for score_key, thresholds in GRIDS.items():
        truth_key = "blockiness_truth" if score_key == "blockiness_score" else "blur_truth"
        for threshold in thresholds:
            truth_type = "blockiness" if truth_key == "blockiness_truth" else "blur"
            threshold_rows.append({
                "truth_type": truth_type, "score": score_key, "threshold": threshold,
                **metric(rows, truth_key, score_key, float(threshold)),
            })
        dist_rows.extend(score_distribution(rows, truth_key, score_key))

    category_rows = []
    for category in sorted({str(r.get("category", "")) for r in rows}):
        subset = [r for r in rows if r.get("category", "") == category]
        for kind, truth_key, score_key, threshold in (
            ("blur", "blur_truth", "blur_score", CURRENT["blur"]),
            ("blockiness", "blockiness_truth", "blockiness_score", CURRENT["blockiness"]),
        ):
            category_rows.append({
                "category": category, "truth_type": kind, "threshold": threshold,
                **metric(subset, truth_key, score_key, threshold),
            })

    format_rows = []
    for fmt in sorted({str(r.get("format", "")).lower() for r in rows}):
        subset = [r for r in rows if str(r.get("format", "")).lower() == fmt]
        for kind, truth_key, score_key, threshold in (
            ("blur", "blur_truth", "blur_score", CURRENT["blur"]),
            ("blockiness", "blockiness_truth", "blockiness_score", CURRENT["blockiness"]),
        ):
            format_rows.append({
                "format": fmt, "truth_type": kind, "threshold": threshold,
                **metric(subset, truth_key, score_key, threshold),
            })

    cols = ["positive_n", "negative_n", "tp", "fp", "tn", "fn", "precision", "recall",
            "specificity", "f1", "recall_95ci_low", "recall_95ci_high",
            "specificity_95ci_low", "specificity_95ci_high"]
    write_csv(out / "quality_fixed_thresholds.csv", ["truth_type", "score", "threshold", *cols], threshold_rows)
    write_csv(out / "quality_category_performance.csv", ["category", "truth_type", "threshold", *cols], category_rows)
    write_csv(out / "quality_format_performance.csv", ["format", "truth_type", "threshold", *cols], format_rows)
    write_csv(out / "quality_score_distributions.csv",
              ["truth", "score", "n", "min", "median", "p90", "max"], dist_rows)

    return {
        "rows": len(rows),
        "blur_positive": sum(r.get("blur_truth") == "positive" for r in rows),
        "blur_negative": sum(r.get("blur_truth") == "negative" for r in rows),
        "blockiness_positive": sum(r.get("blockiness_truth") == "positive" for r in rows),
        "blockiness_negative": sum(r.get("blockiness_truth") == "negative" for r in rows),
        "threshold_rows": threshold_rows,
    }


def make_copydays_report(
    summary_path: Optional[Path],
    operating_path: Optional[Path],
    cv_path: Optional[Path],
    out: Path,
) -> list[dict[str, Any]]:
    result: list[dict[str, Any]] = []
    if summary_path:
        for r in read_csv(summary_path):
            result.append({
                "source": "native_baseline", "validation": "full_dataset_fixed_threshold",
                "method": r.get("algorithm"), "operating_point": "current_regression_threshold",
                "threshold": r.get("threshold"), "tp": r.get("true_positive"), "fp": r.get("false_positive"),
                "tn": r.get("true_negative"), "fn": r.get("false_negative"), "precision": r.get("precision"),
                "recall": r.get("recall"), "specificity": r.get("specificity"), "f1": r.get("f1"),
                "note": "Existing Native baseline; not held out.",
            })
    if operating_path:
        for r in read_csv(operating_path):
            point = r.get("operating_point", "")
            if point not in ("maximum_f1", "maximum_recall_at_precision_99pct",
                             "maximum_recall_at_specificity_9999pct"):
                continue
            result.append({
                "source": "native_threshold_sweep", "validation": "same_full_dataset",
                "method": r.get("algorithm"), "operating_point": point, "threshold": r.get("threshold"),
                "tp": r.get("true_positive"), "fp": r.get("false_positive"),
                "tn": r.get("true_negative"), "fn": r.get("false_negative"),
                "precision": r.get("precision"), "recall": r.get("recall"),
                "specificity": r.get("specificity"), "f1": r.get("f1"),
                "note": "Exploratory operating point selected on the same full dataset; not a deployment recommendation.",
            })
    if cv_path:
        for r in read_csv(cv_path):
            if r.get("fold") != "aggregate_oof":
                continue
            result.append({
                "source": "external_feature_research", "validation": r.get("validation_mode"),
                "method": r.get("method"), "operating_point": "aggregate_oof",
                "threshold": r.get("threshold_from_training"), "tp": r.get("tp"), "fp": r.get("fp"),
                "tn": r.get("tn"), "fn": r.get("fn"), "precision": r.get("precision"),
                "recall": r.get("recall"), "specificity": r.get("specificity"), "f1": r.get("f1"),
                "note": "Research-only descriptor; not the production Native comparer.",
            })
    if result:
        write_csv(out / "copydays_evidence_summary.csv", [
            "source", "validation", "method", "operating_point", "threshold", "tp", "fp", "tn", "fn",
            "precision", "recall", "specificity", "f1", "note",
        ], result)
    return result


def fmt(value: Any) -> str:
    n = number(value)
    return "n/a" if n is None else f"{n:.3f}"


def make_markdown(out: Path, quality: dict[str, Any], copydays: list[dict[str, Any]]) -> None:
    lines = [
        "# AntiDupl accuracy evidence review", "",
        "This report summarizes existing artifacts only. It does not change production code or thresholds.", "",
        "## Label coverage", "",
        f"- Valid-container rows: **{quality['rows']}**",
        f"- Blur: **{quality['blur_positive']} positive / {quality['blur_negative']} negative**",
        f"- Blockiness: **{quality['blockiness_positive']} positive / {quality['blockiness_negative']} negative**", "",
        "`observe` rows are excluded from binary confusion matrices. A small negative set cannot establish a low real-world false-positive rate.", "",
        "## Current production operating points", "",
        "| Detector | Threshold | TP | FP | FN | TN | Recall | Specificity |",
        "|---|---:|---:|---:|---:|---:|---:|---:|",
    ]
    for kind, score, threshold in (("blur", "blur_score", 4), ("blockiness", "blockiness_score", 10)):
        row = next((r for r in quality["threshold_rows"]
                    if r["score"] == score and float(r["threshold"]) == threshold), None)
        if row:
            lines.append(f"| {kind} | {threshold} | {row['tp']} | {row['fp']} | {row['fn']} | {row['tn']} | "
                         f"{fmt(row['recall'])} | {fmt(row['specificity'])} |")

    lines += [
        "", "## Interpretation safeguards", "",
        "1. Do not choose a production threshold by maximizing F1 on this same small synthetic dataset.",
        "2. Keep `observe` cases out of the binary truth set.",
        "3. Inspect category and format breakdowns before changing thresholds.",
        "4. Use the Wilson interval columns when the positive or negative sample count is small.",
        "5. TID2013 MOS describes human-rated quality; do not silently convert MOS to binary blur/blockiness truth.",
        "6. Copydays full-dataset threshold-sweep operating points are exploratory. Keep them separate from held-out results.",
        "7. HOG/PDQ external feature research is not the production AntiDupl Native algorithm.",
        "",
        "## Output files", "",
        "- `quality_fixed_thresholds.csv`: fixed threshold grid; no automatic threshold selection.",
        "- `quality_category_performance.csv`: category-wise performance at current thresholds.",
        "- `quality_format_performance.csv`: format-wise performance at current thresholds.",
        "- `quality_score_distributions.csv`: positive/negative/observe score distributions.",
        "- `copydays_evidence_summary.csv`: Native baseline, threshold sweep, and group OOF kept separate.",
        "",
    ]
    if copydays:
        lines += [
            "## Copydays selected evidence", "",
            "| Source | Validation | Method | Operating point | TP | FP | Recall | Precision |",
            "|---|---|---|---|---:|---:|---:|---:|",
        ]
        chosen = [r for r in copydays if r["source"] == "native_baseline" or
                  (r["source"] == "external_feature_research" and r["method"] == "HOG_8x8x8")]
        for r in chosen:
            lines.append(f"| {r['source']} | {r['validation']} | {r['method']} | {r['operating_point']} | "
                         f"{r['tp']} | {r['fp']} | {fmt(r['recall'])} | {fmt(r['precision'])} |")
        lines.append("")
    (out / "accuracy_review.md").write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--quality-csv", type=Path, required=True)
    parser.add_argument("--experimental-csv", type=Path)
    parser.add_argument("--copydays-summary", type=Path)
    parser.add_argument("--copydays-operating-points", type=Path)
    parser.add_argument("--copydays-group-cv", type=Path)
    parser.add_argument("--output-dir", type=Path, default=Path("AntiDupl-Accuracy-Evidence"))
    args = parser.parse_args()
    measurements = read_csv(args.quality_csv)
    diagnostics = read_csv(args.experimental_csv) if args.experimental_csv else None
    quality_rows = merge_quality(measurements, diagnostics)
    args.output_dir.mkdir(parents=True, exist_ok=True)
    quality = make_quality_reports(quality_rows, args.output_dir)
    copydays = make_copydays_report(args.copydays_summary, args.copydays_operating_points,
                                    args.copydays_group_cv, args.output_dir)
    make_markdown(args.output_dir, quality, copydays)
    print(f"Valid-container rows: {quality['rows']}")
    print(f"Blur labels: {quality['blur_positive']} positive / {quality['blur_negative']} negative")
    print(f"Blockiness labels: {quality['blockiness_positive']} positive / {quality['blockiness_negative']} negative")
    print(f"Evidence report: {args.output_dir.resolve()}")
    print("No production threshold was selected or changed.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except (OSError, ValueError) as exc:
        raise SystemExit(f"ERROR: {exc}")
