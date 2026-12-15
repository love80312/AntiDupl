#!/usr/bin/env python3
"""Build score-event Copydays threshold curves from broad native scan scores.

This is diagnostic-only analysis. It does not update production thresholds.
"""
from __future__ import annotations

import argparse
import csv
import math
from collections import defaultdict
from pathlib import Path
from typing import Any

ALGORITHMS = ("SquaredSum", "SSIM", "LocalColor", "BlockSSIM", "Hybrid")
BASELINE_THRESHOLDS = {
    "SquaredSum": 1.0,
    "SSIM": 1.0,
    "LocalColor": 4.0,
    "BlockSSIM": 1.0,
    "Hybrid": 4.0,
}
SCAN_THRESHOLDS = {
    "SquaredSum": 15.0,
    "SSIM": 50.0,
    "LocalColor": 50.0,
    "BlockSSIM": 50.0,
    "Hybrid": 50.0,
}
RESULT_CAP = 100_000
# AntiDupl adds this tiny CRC32-difference penalty after a pair passes the
# configured threshold. It is removed when constructing the threshold axis.
CRC32_POST_ACCEPTANCE_BONUS = 0.000001

PAIR_SCORE_FIELDS = (
    "algorithm", "scan_threshold", "image_a", "image_b", "group_a", "group_b",
    "split_a", "split_b", "truth", "difference", "transform",
)


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", newline="", encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))


def write_csv(path: Path, fields: list[str], rows: list[dict[str, Any]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields, extrasaction="ignore")
        writer.writeheader()
        writer.writerows(rows)


def ratio(numerator: int, denominator: int) -> float:
    return numerator / denominator if denominator else 0.0


def pair_scope(split_a: str, split_b: str) -> str:
    return "__".join(sorted((split_a, split_b)))


def metric_values(tp: int, fp: int, positive_total: int, negative_total: int) -> dict[str, Any]:
    fn = positive_total - tp
    tn = negative_total - fp
    if fn < 0 or tn < 0:
        raise RuntimeError("Predicted pair counts exceed the corresponding Copydays ground-truth totals.")
    precision = ratio(tp, tp + fp)
    recall = ratio(tp, positive_total)
    specificity = ratio(tn, negative_total)
    f1 = 2.0 * precision * recall / (precision + recall) if precision + recall else 0.0
    return {
        "true_positive": tp,
        "false_positive": fp,
        "true_negative": tn,
        "false_negative": fn,
        "predicted_pairs": tp + fp,
        "precision": precision,
        "recall": recall,
        "specificity": specificity,
        "f1": f1,
    }


def analyze(manifest_path: Path, candidate_pairs_path: Path, output_dir: Path) -> dict[str, int]:
    manifest = read_csv(manifest_path)
    required_manifest = {"relative_path", "group_id", "split_type"}
    if not manifest or not required_manifest.issubset(manifest[0]):
        raise RuntimeError("Copydays manifest is empty or does not contain relative_path/group_id/split_type.")

    image_by_path: dict[str, dict[str, str]] = {}
    for row in manifest:
        path = row["relative_path"]
        if not path or path in image_by_path:
            raise RuntimeError(f"Copydays manifest contains an empty or duplicate path: {path!r}")
        if not row["group_id"] or not row["split_type"]:
            raise RuntimeError(f"Copydays manifest has an empty group/split value for {path}")
        image_by_path[path] = row

    # Count every possible positive and negative pair in the manifest, grouped
    # by its two source partitions (original/original, original/strong, etc.).
    scope_totals: dict[str, dict[str, int]] = defaultdict(lambda: {"positive": 0, "negative": 0})
    all_positive_pairs: list[tuple[str, str, str, str, str]] = []
    images = list(image_by_path.values())
    for first_index, first in enumerate(images):
        for second_index in range(first_index + 1, len(images)):
            second = images[second_index]
            positive = first["group_id"] == second["group_id"]
            scope = pair_scope(first["split_type"], second["split_type"])
            scope_totals[scope]["positive" if positive else "negative"] += 1
            if positive:
                all_positive_pairs.append((
                    first["relative_path"], second["relative_path"],
                    first["group_id"], second["group_id"], scope,
                ))
    positive_total = len(all_positive_pairs)
    negative_total = sum(values["negative"] for values in scope_totals.values())
    possible_pairs = positive_total + negative_total
    scope_totals["ALL"] = {"positive": positive_total, "negative": negative_total}
    if possible_pairs != len(images) * (len(images) - 1) // 2:
        raise RuntimeError("Copydays pair total does not match n*(n-1)/2.")

    candidate_rows = read_csv(candidate_pairs_path)
    if candidate_rows and not set(PAIR_SCORE_FIELDS).issubset(candidate_rows[0]):
        raise RuntimeError("Native candidate-pair CSV does not match the expected 11-column schema.")

    pairs_by_algorithm: dict[str, list[dict[str, Any]]] = {name: [] for name in ALGORITHMS}
    pair_keys_by_algorithm: dict[str, set[tuple[str, str]]] = {name: set() for name in ALGORITHMS}
    returned_counts = {name: 0 for name in ALGORITHMS}
    for row in candidate_rows:
        algorithm = row["algorithm"]
        if algorithm not in pairs_by_algorithm:
            raise RuntimeError(f"Unknown algorithm in native candidate-pair CSV: {algorithm}")
        path_a, path_b = row["image_a"], row["image_b"]
        first = image_by_path.get(path_a)
        second = image_by_path.get(path_b)
        if first is None or second is None or path_a == path_b:
            raise RuntimeError(f"Native result contains a path not present in the Copydays manifest: {path_a}, {path_b}")
        if row["group_a"] != first["group_id"] or row["group_b"] != second["group_id"]:
            raise RuntimeError(f"Native result group IDs disagree with the manifest for {path_a}, {path_b}")
        if row["split_a"] != first["split_type"] or row["split_b"] != second["split_type"]:
            raise RuntimeError(f"Native result split types disagree with the manifest for {path_a}, {path_b}")
        expected_truth = "positive" if first["group_id"] == second["group_id"] else "negative"
        if row["truth"] != expected_truth:
            raise RuntimeError(f"Native result truth label disagrees with the manifest for {path_a}, {path_b}")
        try:
            reported_difference = float(row["difference"])
            scan_threshold = float(row["scan_threshold"])
        except (TypeError, ValueError) as exc:
            raise RuntimeError(f"Invalid score/scan threshold for {algorithm}: {row}") from exc
        if not math.isfinite(reported_difference) or reported_difference < 0:
            raise RuntimeError(f"Invalid reported difference for {algorithm}: {reported_difference}")
        if reported_difference > scan_threshold + CRC32_POST_ACCEPTANCE_BONUS + 1e-9:
            raise RuntimeError(
                f"Candidate score exceeds its configured scan threshold for {algorithm}: "
                f"score={reported_difference}, scan_threshold={scan_threshold}"
            )
        if abs(scan_threshold - SCAN_THRESHOLDS[algorithm]) > 1e-8:
            raise RuntimeError(
                f"Unexpected scan threshold for {algorithm}: {scan_threshold}; "
                f"expected {SCAN_THRESHOLDS[algorithm]}"
            )

        key = tuple(sorted((path_a, path_b)))
        if key in pair_keys_by_algorithm[algorithm]:
            raise RuntimeError(f"Duplicate native result pair for {algorithm}: {path_a}, {path_b}")
        pair_keys_by_algorithm[algorithm].add(key)

        # Reverse the post-acceptance 1e-6 CRC32 annotation to get the
        # threshold-axis estimate. The raw API value remains in the CSV.
        threshold_score = max(0.0, reported_difference - CRC32_POST_ACCEPTANCE_BONUS)
        item = {
            "algorithm": algorithm,
            "scan_threshold": scan_threshold,
            "image_a": path_a,
            "image_b": path_b,
            "group_a": row["group_a"],
            "group_b": row["group_b"],
            "split_a": row["split_a"],
            "split_b": row["split_b"],
            "pair_scope": pair_scope(row["split_a"], row["split_b"]),
            "truth": expected_truth,
            "reported_difference": reported_difference,
            "threshold_score_estimate": threshold_score,
            "transform": row["transform"],
        }
        pairs_by_algorithm[algorithm].append(item)
        returned_counts[algorithm] += 1

    # An empty candidate file is valid: it means no pairs were emitted at the
    # scan maximum. In that case, every ground-truth positive remains listed
    # as unmatched and all operating points correctly report zero predictions.

    sweep_rows: list[dict[str, Any]] = []
    curve_by_algorithm: dict[str, list[dict[str, Any]]] = {}
    unmatched_rows: list[dict[str, Any]] = []
    scan_info_rows: list[dict[str, Any]] = []
    for algorithm in ALGORITHMS:
        pairs = pairs_by_algorithm[algorithm]
        if returned_counts[algorithm] >= RESULT_CAP:
            raise RuntimeError(
                f"{algorithm} reached resultCountMax={RESULT_CAP}; threshold sweep is truncated and cannot be trusted."
            )
        if returned_counts[algorithm] > possible_pairs:
            raise RuntimeError(f"{algorithm} returned more pairs than the dataset can contain.")

        curve_pairs = sorted(pairs, key=lambda item: (item["threshold_score_estimate"], item["image_a"], item["image_b"]))
        thresholds = {0.0, BASELINE_THRESHOLDS[algorithm], SCAN_THRESHOLDS[algorithm]}
        thresholds.update(item["threshold_score_estimate"] for item in curve_pairs)
        threshold_values = sorted(value for value in thresholds if value <= SCAN_THRESHOLDS[algorithm] + 1e-9)

        tp = fp = 0
        cursor = 0
        curve_rows: list[dict[str, Any]] = []
        for threshold in threshold_values:
            while cursor < len(curve_pairs) and curve_pairs[cursor]["threshold_score_estimate"] <= threshold + 1e-12:
                item = curve_pairs[cursor]
                if item["truth"] == "positive":
                    tp += 1
                else:
                    fp += 1
                cursor += 1
            metrics = metric_values(tp, fp, positive_total, negative_total)
            record = {
                "algorithm": algorithm,
                "threshold": threshold,
                **metrics,
                "source_images": len(images),
                "source_groups": len({row["group_id"] for row in images}),
                "candidate_pairs_returned_at_scan_max": returned_counts[algorithm],
                "scan_threshold": SCAN_THRESHOLDS[algorithm],
            }
            curve_rows.append(record)
            sweep_rows.append(record)
        curve_by_algorithm[algorithm] = curve_rows

        positive_candidates = sum(1 for item in pairs if item["truth"] == "positive")
        returned_positive_keys = {
            tuple(sorted((item["image_a"], item["image_b"])))
            for item in pairs if item["truth"] == "positive"
        }
        for path_a, path_b, group_a, group_b, scope in all_positive_pairs:
            if tuple(sorted((path_a, path_b))) not in returned_positive_keys:
                unmatched_rows.append({
                    "algorithm": algorithm,
                    "scan_threshold": SCAN_THRESHOLDS[algorithm],
                    "image_a": path_a,
                    "image_b": path_b,
                    "group_id": group_a,
                    "pair_scope": scope,
                    "reason": "not_returned_at_scan_max",
                })

        scan_info_rows.append({
            "algorithm": algorithm,
            "baseline_threshold": BASELINE_THRESHOLDS[algorithm],
            "scan_threshold": SCAN_THRESHOLDS[algorithm],
            "source_images": len(images),
            "possible_pairs": possible_pairs,
            "expected_positive_pairs": positive_total,
            "expected_negative_pairs": negative_total,
            "candidate_pairs_returned": returned_counts[algorithm],
            "positive_pairs_returned": positive_candidates,
            "positive_pairs_not_returned": positive_total - positive_candidates,
            "returned_fraction_of_all_possible_pairs": ratio(returned_counts[algorithm], possible_pairs),
            "result_count_cap": RESULT_CAP,
            "cap_reached": "no",
        })

    # Derive operating points from the exact score-event PR curve.
    operating_rows: list[dict[str, Any]] = []
    selected_points: dict[str, list[dict[str, Any]]] = defaultdict(list)
    for algorithm in ALGORITHMS:
        curve = curve_by_algorithm[algorithm]
        definitions: list[tuple[str, Any]] = [
            ("current_regression_threshold", lambda row: abs(float(row["threshold"]) - BASELINE_THRESHOLDS[algorithm]) < 1e-9),
            ("maximum_f1", None),
            ("maximum_recall_at_precision_99pct", ("precision", 0.99)),
            ("maximum_recall_at_precision_999pct", ("precision", 0.999)),
            ("maximum_recall_at_precision_9999pct", ("precision", 0.9999)),
            ("maximum_recall_at_specificity_99pct", ("specificity", 0.99)),
            ("maximum_recall_at_specificity_999pct", ("specificity", 0.999)),
            ("maximum_recall_at_specificity_9999pct", ("specificity", 0.9999)),
        ]
        for point_name, rule in definitions:
            chosen: dict[str, Any] | None
            if point_name == "current_regression_threshold":
                chosen = next((row for row in curve if rule(row)), None)
            elif point_name == "maximum_f1":
                chosen = max(curve, key=lambda row: (
                    float(row["f1"]), float(row["precision"]), -float(row["threshold"])
                ))
            else:
                metric_name, floor = rule
                eligible = [row for row in curve if float(row[metric_name]) + 1e-12 >= floor]
                chosen = max(eligible, key=lambda row: (
                    float(row["recall"]), float(row["precision"]), -float(row["threshold"])
                )) if eligible else None

            output = {
                "algorithm": algorithm,
                "operating_point": point_name,
                "available": "yes" if chosen is not None else "no",
            }
            if chosen is not None:
                output.update({key: chosen[key] for key in (
                    "threshold", "true_positive", "false_positive", "true_negative", "false_negative",
                    "predicted_pairs", "precision", "recall", "specificity", "f1",
                )})
                selected_points[algorithm].append({"operating_point": point_name, **chosen})
            else:
                output.update({key: "" for key in (
                    "threshold", "true_positive", "false_positive", "true_negative", "false_negative",
                    "predicted_pairs", "precision", "recall", "specificity", "f1",
                )})
            operating_rows.append(output)

    # Breakdown at selected points, so the detailed split report remains small
    # while still exposing whether Strong/Strong pairs behave differently from
    # Original/Strong pairs.
    split_rows: list[dict[str, Any]] = []
    for algorithm in ALGORITHMS:
        pairs = pairs_by_algorithm[algorithm]
        for point in selected_points[algorithm]:
            threshold = float(point["threshold"])
            hits: dict[str, dict[str, int]] = defaultdict(lambda: {"tp": 0, "fp": 0})
            for item in pairs:
                if item["threshold_score_estimate"] <= threshold + 1e-12:
                    target = "tp" if item["truth"] == "positive" else "fp"
                    hits[item["pair_scope"]][target] += 1
                    hits["ALL"][target] += 1
            for scope in ["ALL", *sorted(key for key in scope_totals if key != "ALL")]:
                totals = scope_totals[scope]
                found = hits[scope]
                split_rows.append({
                    "algorithm": algorithm,
                    "operating_point": point["operating_point"],
                    "threshold": threshold,
                    "pair_scope": scope,
                    "positive_pairs": totals["positive"],
                    "negative_pairs": totals["negative"],
                    **metric_values(found["tp"], found["fp"], totals["positive"], totals["negative"]),
                })

    # Make the broad score list easy to inspect in spreadsheet software.
    normalized_pairs = []
    for algorithm in ALGORITHMS:
        normalized_pairs.extend(pairs_by_algorithm[algorithm])
    normalized_pairs.sort(key=lambda row: (row["algorithm"], row["threshold_score_estimate"], row["image_a"], row["image_b"]))

    output_dir.mkdir(parents=True, exist_ok=True)
    write_csv(output_dir / "copydays_threshold_sweep.csv", [
        "algorithm", "threshold", "true_positive", "false_positive", "true_negative", "false_negative",
        "predicted_pairs", "precision", "recall", "specificity", "f1", "source_images", "source_groups",
        "candidate_pairs_returned_at_scan_max", "scan_threshold",
    ], sweep_rows)
    write_csv(output_dir / "copydays_threshold_pair_scores.csv", [
        "algorithm", "scan_threshold", "image_a", "image_b", "group_a", "group_b", "split_a", "split_b",
        "pair_scope", "truth", "reported_difference", "threshold_score_estimate", "transform",
    ], normalized_pairs)
    write_csv(output_dir / "copydays_threshold_operating_points.csv", [
        "algorithm", "operating_point", "available", "threshold", "true_positive", "false_positive",
        "true_negative", "false_negative", "predicted_pairs", "precision", "recall", "specificity", "f1",
    ], operating_rows)
    write_csv(output_dir / "copydays_threshold_split_breakdown.csv", [
        "algorithm", "operating_point", "threshold", "pair_scope", "positive_pairs", "negative_pairs",
        "true_positive", "false_positive", "true_negative", "false_negative", "predicted_pairs",
        "precision", "recall", "specificity", "f1",
    ], split_rows)
    write_csv(output_dir / "copydays_threshold_unmatched_positives.csv", [
        "algorithm", "scan_threshold", "image_a", "image_b", "group_id", "pair_scope", "reason",
    ], unmatched_rows)
    write_csv(output_dir / "copydays_threshold_scan_info.csv", [
        "algorithm", "baseline_threshold", "scan_threshold", "source_images", "possible_pairs",
        "expected_positive_pairs", "expected_negative_pairs", "candidate_pairs_returned",
        "positive_pairs_returned", "positive_pairs_not_returned", "returned_fraction_of_all_possible_pairs",
        "result_count_cap", "cap_reached",
    ], scan_info_rows)

    lines = [
        "AntiDupl Copydays threshold sweep (diagnostic only)",
        "",
        f"Images: {len(images)}",
        f"Source groups: {len({row['group_id'] for row in images})}",
        f"Positive pairs: {positive_total}",
        f"Negative pairs: {negative_total}",
        f"Possible pairs: {possible_pairs}",
        "",
        "Scan maxima: SquaredSum=15; SSIM/LocalColor/BlockSSIM/Hybrid=50.",
        "The SquaredSum maximum is limited to 15 because the current options import normalizes higher values.",
        "Every unique serialized candidate score is used as a threshold event, plus the existing regression thresholds and scan maximum.",
        "The API result difference may include a 0.000001 post-acceptance CRC32 penalty; threshold_score_estimate subtracts this amount as an approximation because the API does not expose the per-pair CRC flag.",
        "A positive pair not returned at scan maximum may be above the scan limit or rejected by candidate retrieval; it is not proof that the production algorithm can never match it.",
        "The broad scan changes only the test harness comparison threshold. Production code and saved defaults are not changed.",
        "Do not adopt a new production threshold from this dataset alone; check pair examples and validate on an independent holdout first.",
        "",
        "Current operating points:",
    ]
    for row in operating_rows:
        if row["operating_point"] in ("current_regression_threshold", "maximum_f1", "maximum_recall_at_precision_999pct"):
            if row["available"] == "yes":
                lines.append(
                    f"{row['algorithm']} / {row['operating_point']}: threshold={float(row['threshold']):.6f}, "
                    f"TP={row['true_positive']}, FP={row['false_positive']}, FN={row['false_negative']}, "
                    f"precision={float(row['precision']):.6f}, recall={float(row['recall']):.6f}, "
                    f"specificity={float(row['specificity']):.6f}, F1={float(row['f1']):.6f}"
                )
            else:
                lines.append(f"{row['algorithm']} / {row['operating_point']}: no qualifying operating point")
    (output_dir / "copydays_threshold_analysis.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")

    return {
        "images": len(images),
        "positive_pairs": positive_total,
        "negative_pairs": negative_total,
        "candidate_rows": len(normalized_pairs),
        "sweep_rows": len(sweep_rows),
        "unmatched_positive_rows": len(unmatched_rows),
    }


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", type=Path, required=True, help="Copydays images.csv copied into the report artifact.")
    parser.add_argument("--candidate-pairs", type=Path, required=True,
                        help="Broad-scan candidate CSV emitted by AntiDuplCopydaysBenchmark.exe.")
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    try:
        counts = analyze(args.manifest, args.candidate_pairs, args.output_dir)
    except Exception as exc:  # noqa: BLE001 - CLI presents one actionable error
        parser.exit(1, f"ERROR: {exc}\n")
    print(
        "COPYDAYS THRESHOLD SWEEP COMPLETE: "
        f"images={counts['images']}, positivePairs={counts['positive_pairs']}, "
        f"negativePairs={counts['negative_pairs']}, candidateRows={counts['candidate_rows']}, "
        f"sweepRows={counts['sweep_rows']}, unmatchedPositiveRows={counts['unmatched_positive_rows']}"
    )
    for name in (
        "copydays_threshold_sweep.csv", "copydays_threshold_pair_scores.csv",
        "copydays_threshold_operating_points.csv", "copydays_threshold_split_breakdown.csv",
        "copydays_threshold_unmatched_positives.csv", "copydays_threshold_scan_info.csv",
        "copydays_threshold_analysis.txt",
    ):
        print(f"WROTE {args.output_dir / name}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
