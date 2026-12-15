#!/usr/bin/env python3
"""Evaluate HOG mutual-neighbour candidate gating on a generated UKBench subset.

This is offline diagnostic analysis only. It reads pair-score CSVs and does not call,
patch or modify AntiDupl production code. It uses only the standard library + NumPy.
"""
from __future__ import annotations

import argparse
import csv
import math
import time
from collections import Counter
from pathlib import Path
from typing import Iterable

import numpy as np

SCAN_MAX = 50.0
NO_NATIVE_MATCH = 50.00001
K_VALUES = range(1, 21)


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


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


def metrics(labels: np.ndarray, predicted: np.ndarray) -> dict[str, float | int]:
    tp = int(np.count_nonzero(labels & predicted))
    fp = int(np.count_nonzero(~labels & predicted))
    fn = int(np.count_nonzero(labels & ~predicted))
    tn = int(np.count_nonzero(~labels & ~predicted))
    precision = tp / (tp + fp) if tp + fp else 0.0
    recall = tp / (tp + fn) if tp + fn else 0.0
    specificity = tn / (tn + fp) if tn + fp else 0.0
    f1 = 2.0 * precision * recall / (precision + recall) if precision + recall else 0.0
    return {"tp": tp, "fp": fp, "tn": tn, "fn": fn,
            "precision": precision, "recall": recall,
            "specificity": specificity, "f1": f1}


def select_threshold(scores: np.ndarray, labels: np.ndarray) -> tuple[float | None, dict[str, float | int]]:
    """Maximum-F1 score event; ties prefer higher precision, then lower threshold."""
    if scores.size == 0 or labels.size != scores.size:
        return None, {}
    valid_scores = scores[np.isfinite(scores) & (scores <= SCAN_MAX + 1e-12)]
    unique = np.unique(valid_scores)
    if unique.size == 0 or int(labels.sum()) == 0:
        return None, {}
    order = np.argsort(scores, kind="mergesort")
    sorted_scores = scores[order]
    sorted_labels = labels[order].astype(np.int64)
    cumulative_tp = np.cumsum(sorted_labels)
    cumulative_fp = np.cumsum(1 - sorted_labels)
    event_index = np.searchsorted(sorted_scores, unique, side="right") - 1
    tp = cumulative_tp[event_index]
    fp = cumulative_fp[event_index]
    fn = int(labels.sum()) - tp
    tn = int(len(labels) - labels.sum()) - fp
    precision = np.divide(tp, tp + fp, out=np.zeros(len(tp), float), where=(tp + fp) > 0)
    recall = tp / int(labels.sum())
    f1 = np.divide(2 * precision * recall, precision + recall,
                   out=np.zeros(len(tp), float), where=(precision + recall) > 0)
    best = np.flatnonzero(np.isclose(f1, np.max(f1), rtol=0.0, atol=1e-15))
    chosen = int(best[np.lexsort((unique[best], -precision[best]))[0]])
    threshold = float(unique[chosen])
    return threshold, {
        "tp": int(tp[chosen]), "fp": int(fp[chosen]), "tn": int(tn[chosen]), "fn": int(fn[chosen]),
        "precision": float(precision[chosen]), "recall": float(recall[chosen]),
        "f1": float(f1[chosen]),
    }


def build_group_folds(group_counts: Counter[str], fold_count: int = 5):
    if fold_count < 2 or len(group_counts) < fold_count:
        raise RuntimeError(f"At least {fold_count} source groups are required for group validation.")
    fold_images = [0] * fold_count
    fold_positive_pairs = [0] * fold_count
    assignments: dict[str, int] = {}
    for group, image_count in sorted(group_counts.items(), key=lambda item: (-item[1], item[0])):
        fold = min(range(fold_count), key=lambda idx: (fold_images[idx], fold_positive_pairs[idx], idx))
        assignments[group] = fold
        fold_images[fold] += image_count
        fold_positive_pairs[fold] += image_count * (image_count - 1) // 2
    group_ranks = {group: rank for rank, group in enumerate(sorted(group_counts))}
    return assignments, group_ranks


def pair_key(a: str, b: str) -> tuple[str, str]:
    return (a, b) if a <= b else (b, a)


def analyse(manifest_path: Path, feature_pairs_path: Path, native_pairs_path: Path, output_dir: Path) -> dict[str, object]:
    started = time.perf_counter()
    manifest = read_csv(manifest_path)
    required_manifest = {"relative_path", "group_id"}
    if not manifest or not required_manifest.issubset(manifest[0]):
        raise RuntimeError("UKBench manifest must contain relative_path and group_id.")
    image_paths = [row["relative_path"] for row in manifest]
    if len(set(image_paths)) != len(image_paths):
        raise RuntimeError("UKBench manifest contains duplicate relative paths.")
    group_counts: Counter[str] = Counter(row["group_id"] for row in manifest)
    image_count = len(manifest)
    total_pairs = image_count * (image_count - 1) // 2
    positive_count = sum(n * (n - 1) // 2 for n in group_counts.values())
    negative_count = total_pairs - positive_count

    pair_rows = read_csv(feature_pairs_path)
    if len(pair_rows) != total_pairs:
        raise RuntimeError(f"Feature pair count mismatch: expected {total_pairs}, found {len(pair_rows)}.")
    required_pairs = {"image_a", "image_b", "group_a", "group_b", "truth",
                      "HOG_8x8x8_distance", "HOG_8x8x8_best_orientation",
                      "HOG_8x8x8_orientation_margin"}
    if not pair_rows or not required_pairs.issubset(pair_rows[0]):
        raise RuntimeError("Feature pair CSV is missing required HOG fields.")

    path_to_group = {row["relative_path"]: row["group_id"] for row in manifest}
    image_a = [row["image_a"] for row in pair_rows]
    image_b = [row["image_b"] for row in pair_rows]
    group_a = [row["group_a"] for row in pair_rows]
    group_b = [row["group_b"] for row in pair_rows]
    labels = np.asarray([row["truth"] == "positive" for row in pair_rows], dtype=bool)
    hog_scores = np.asarray([float(row["HOG_8x8x8_distance"]) for row in pair_rows], dtype=np.float64)
    if not np.all(np.isfinite(hog_scores)):
        raise RuntimeError("HOG pair-score data contains NaN or infinity.")

    # Guard the ground truth and pair identities against malformed or mismatched CSVs.
    seen_pairs: set[tuple[str, str]] = set()
    for a, b, ga, gb, label in zip(image_a, image_b, group_a, group_b, labels):
        if a not in path_to_group or b not in path_to_group or a == b:
            raise RuntimeError(f"Feature pair references an unknown/invalid image: {a!r}, {b!r}")
        if path_to_group[a] != ga or path_to_group[b] != gb:
            raise RuntimeError(f"Feature pair group labels disagree with manifest for {a!r}, {b!r}")
        if bool(ga == gb) != bool(label):
            raise RuntimeError(f"Feature pair truth label disagrees with source groups: {a!r}, {b!r}")
        key = pair_key(a, b)
        if key in seen_pairs:
            raise RuntimeError(f"Duplicate unordered image pair: {key}")
        seen_pairs.add(key)
    if int(labels.sum()) != positive_count or total_pairs - int(labels.sum()) != negative_count:
        raise RuntimeError("Pair labels do not match the manifest's positive/negative pair totals.")

    native_rows_all = read_csv(native_pairs_path)
    if native_rows_all and not {"algorithm", "image_a", "image_b", "threshold_score_estimate"}.issubset(native_rows_all[0]):
        raise RuntimeError("Native threshold-pair CSV does not match the expected schema.")
    native_rows = [row for row in native_rows_all if row["algorithm"] == "BlockSSIM"]
    native_map: dict[tuple[str, str], float] = {}
    for row in native_rows:
        key = pair_key(row["image_a"], row["image_b"])
        if key in native_map:
            raise RuntimeError(f"Duplicate Native BlockSSIM scan pair: {key}")
        score = float(row["threshold_score_estimate"])
        if not math.isfinite(score) or score < 0 or score > SCAN_MAX + 1e-5:
            raise RuntimeError(f"Invalid Native BlockSSIM score for {key}: {score}")
        native_map[key] = score
    native_scores = np.asarray([native_map.get(pair_key(a, b), NO_NATIVE_MATCH) for a, b in zip(image_a, image_b)],
                               dtype=np.float64)

    group_fold, group_rank = build_group_folds(group_counts, 5)
    fold_a = np.asarray([group_fold[g] for g in group_a], dtype=np.uint8)
    fold_b = np.asarray([group_fold[g] for g in group_b], dtype=np.uint8)
    rank_a_group = np.asarray([group_rank[g] for g in group_a], dtype=np.uint32)
    rank_b_group = np.asarray([group_rank[g] for g in group_b], dtype=np.uint32)
    choose_a = ((rank_a_group + rank_b_group) & 1) == 0
    owner = np.where(fold_a == fold_b, fold_a,
                     np.where(choose_a, fold_a, fold_b)).astype(np.uint8)

    # Build correct per-image ranks by merging every appearance as endpoint A and B.
    endpoints: list[tuple[str, float, str]] = []
    for a, b, score in zip(image_a, image_b, hog_scores):
        endpoints.append((a, float(score), b))
        endpoints.append((b, float(score), a))
    endpoints.sort(key=lambda row: (row[0], row[1], row[2]))
    rank_map: dict[tuple[str, str], int] = {}
    previous_image = None
    rank = 0
    for image, _score, other in endpoints:
        if image != previous_image:
            previous_image = image
            rank = 1
        else:
            rank += 1
        rank_map[(image, other)] = rank
    rank_a = np.asarray([rank_map[(a, b)] for a, b in zip(image_a, image_b)], dtype=np.int32)
    rank_b = np.asarray([rank_map[(b, a)] for a, b in zip(image_a, image_b)], dtype=np.int32)
    candidate_masks = {
        (mode, k): ((rank_a <= k) & (rank_b <= k)) if mode == "mutual"
                    else ((rank_a <= k) | (rank_b <= k))
        for mode in ("mutual", "either") for k in K_VALUES
    }

    # Full-population Native BlockSSIM OOF baseline.
    baseline_prediction = np.zeros(total_pairs, dtype=bool)
    baseline_thresholds: list[float] = []
    for fold in range(5):
        train = (fold_a != fold) & (fold_b != fold)
        test = owner == fold
        threshold, _ = select_threshold(native_scores[train], labels[train])
        # A dataset may have no BlockSSIM outputs at the broad scan limit.
        # Treat that fold as "predict none" rather than failing the whole run.
        if threshold is None:
            threshold = -1.0
        baseline_thresholds.append(threshold)
        baseline_prediction[test] = native_scores[test] <= threshold + 1e-12
    baseline_metrics = metrics(labels, baseline_prediction)

    # Fixed-K OOF sensitivity; K is not selected from the test fold.
    fixed_rows: list[dict[str, object]] = []
    fixed_fold_rows: list[dict[str, object]] = []
    for mode in ("mutual", "either"):
        for k in K_VALUES:
            candidate = candidate_masks[(mode, k)]
            oof_prediction = np.zeros(total_pairs, dtype=bool)
            fold_thresholds: list[float] = []
            for fold in range(5):
                train = (fold_a != fold) & (fold_b != fold)
                test = owner == fold
                train_candidates = train & candidate
                test_candidates = test & candidate
                threshold, train_stats = select_threshold(native_scores[train_candidates], labels[train_candidates])
                if threshold is None:
                    threshold = -1.0
                    train_stats = {"tp": 0, "fp": 0, "tn": int(train_candidates.sum()), "fn": int(labels[train_candidates].sum()),
                                   "precision": 0.0, "recall": 0.0, "f1": 0.0}
                fold_thresholds.append(threshold)
                oof_prediction[test_candidates] = native_scores[test_candidates] <= threshold + 1e-12
                fixed_fold_rows.append({
                    "candidate_mode": mode, "k_per_image": k, "fold": fold,
                    "train_candidates": int(train_candidates.sum()), "test_candidates": int(test_candidates.sum()),
                    "threshold_from_training": threshold, "train_tp": train_stats["tp"],
                    "train_fp": train_stats["fp"], **metrics(labels[test], oof_prediction[test]),
                })
            fixed_rows.append({
                "candidate_mode": mode, "k_per_image": k,
                "candidate_pairs": int(candidate.sum()), "candidate_reduction": 1.0 - float(candidate.mean()),
                "positive_candidates": int((candidate & labels).sum()),
                "positive_candidate_recall": float((candidate & labels).sum() / labels.sum()),
                "negative_candidates": int((candidate & ~labels).sum()),
                "fold_thresholds": ";".join(f"{v:.6f}" for v in fold_thresholds),
                **metrics(labels, oof_prediction),
            })

    # Nested CV: choose K inside each outer training fold, then evaluate only on outer test pairs.
    nested_fold_rows: list[dict[str, object]] = []
    nested_by_mode: dict[str, list[dict[str, object]]] = {"mutual": [], "either": []}
    for mode in ("mutual", "either"):
        for outer in range(5):
            outer_train = (fold_a != outer) & (fold_b != outer)
            outer_test = owner == outer
            inner_metrics: dict[int, dict[str, float | int]] = {}
            for k in K_VALUES:
                candidate = candidate_masks[(mode, k)]
                inner_oof = np.zeros(total_pairs, dtype=bool)
                for inner in range(5):
                    if inner == outer:
                        continue
                    inner_train = outer_train & (fold_a != inner) & (fold_b != inner)
                    inner_test = outer_train & (owner == inner)
                    threshold, _ = select_threshold(native_scores[inner_train & candidate], labels[inner_train & candidate])
                    if threshold is not None:
                        target = inner_test & candidate
                        inner_oof[target] = native_scores[target] <= threshold + 1e-12
                inner_metrics[k] = metrics(labels[outer_train], inner_oof[outer_train])
            selected_k = sorted(K_VALUES, key=lambda k: (
                -inner_metrics[k]["f1"], -inner_metrics[k]["precision"],
                int(candidate_masks[(mode, k)].sum()), k
            ))[0]
            selected_candidate = candidate_masks[(mode, selected_k)]
            threshold, train_stats = select_threshold(
                native_scores[outer_train & selected_candidate], labels[outer_train & selected_candidate]
            )
            if threshold is None:
                threshold = -1.0
                train_stats = {"tp": 0, "fp": 0, "tn": int((outer_train & selected_candidate).sum()),
                               "fn": int(labels[outer_train & selected_candidate].sum()),
                               "precision": 0.0, "recall": 0.0, "f1": 0.0}
            prediction = np.zeros(total_pairs, dtype=bool)
            target = outer_test & selected_candidate
            prediction[target] = native_scores[target] <= threshold + 1e-12
            fold_result = {
                "candidate_mode": mode, "outer_fold": outer, "selected_k": selected_k,
                "inner_oof_f1": inner_metrics[selected_k]["f1"],
                "inner_oof_precision": inner_metrics[selected_k]["precision"],
                "outer_threshold": threshold,
                "outer_train_candidates": int((outer_train & selected_candidate).sum()),
                "outer_test_pairs": int(outer_test.sum()),
                "outer_test_candidates": int(target.sum()),
                "outer_test_positive_candidates": int((target & labels).sum()),
                "train_tp": train_stats["tp"], "train_fp": train_stats["fp"],
                **metrics(labels[outer_test], prediction[outer_test]),
            }
            nested_fold_rows.append(fold_result)
            nested_by_mode[mode].append({
                "fold": outer, "selected_k": selected_k, "candidate": selected_candidate.copy(),
                "threshold": threshold, "prediction": prediction,
            })

    nested_summary_rows: list[dict[str, object]] = []
    nested_oof_predictions: dict[str, np.ndarray] = {}
    nested_oof_candidates: dict[str, np.ndarray] = {}
    selected_k_by_pair: dict[str, np.ndarray] = {}
    threshold_by_pair: dict[str, np.ndarray] = {}
    for mode, fold_results in nested_by_mode.items():
        prediction = np.zeros(total_pairs, dtype=bool)
        candidate_full = np.zeros(total_pairs, dtype=bool)
        selected_k_full = np.full(total_pairs, -1, dtype=np.int32)
        threshold_full = np.full(total_pairs, np.nan, dtype=np.float64)
        for fr in fold_results:
            test = owner == fr["fold"]
            prediction[test] = fr["prediction"][test]
            candidate_full[test] = fr["candidate"][test]
            selected_k_full[test] = int(fr["selected_k"])
            threshold_full[test] = float(fr["threshold"])
        nested_oof_predictions[mode] = prediction
        nested_oof_candidates[mode] = candidate_full
        selected_k_by_pair[mode] = selected_k_full
        threshold_by_pair[mode] = threshold_full
        nested_summary_rows.append({
            "candidate_mode": mode,
            "outer_selected_k_by_fold": "/".join(str(fr["selected_k"]) for fr in fold_results),
            "outer_threshold_by_fold": "/".join(f"{float(fr['threshold']):.6f}" for fr in fold_results),
            "candidate_pairs": int(candidate_full.sum()),
            "candidate_reduction": 1.0 - float(candidate_full.mean()),
            "positive_candidates": int((candidate_full & labels).sum()),
            "positive_candidate_recall": float((candidate_full & labels).sum() / labels.sum()),
            "negative_candidates": int((candidate_full & ~labels).sum()),
            **metrics(labels, prediction),
        })

    # Candidate-level artifacts for inspection; original copyrighted photos are not copied.
    output_dir.mkdir(parents=True, exist_ok=True)
    write_csv(output_dir / "FixedK_OOF_Sensitivity.csv", list(fixed_rows[0]), fixed_rows)
    write_csv(output_dir / "FixedK_OOF_Folds.csv", list(fixed_fold_rows[0]), fixed_fold_rows)
    write_csv(output_dir / "Nested_Candidate_OOF_Summary.csv", list(nested_summary_rows[0]), nested_summary_rows)
    write_csv(output_dir / "Nested_Candidate_OOF_Folds.csv", list(nested_fold_rows[0]), nested_fold_rows)

    mode = "mutual"
    detail_fields = ["image_a", "image_b", "group_a", "group_b", "split_a", "split_b", "truth",
                     "HOG_8x8x8_distance", "HOG_8x8x8_best_orientation", "HOG_8x8x8_orientation_margin",
                     "HOG_rank_a", "HOG_rank_b", "outer_fold", "selected_k", "native_score_at_scan50",
                     "outer_native_threshold", "oof_predicted_match", "oof_class"]
    candidate_detail_rows: list[dict[str, object]] = []
    selected = nested_oof_candidates[mode]
    selected_prediction = nested_oof_predictions[mode]
    for i in np.flatnonzero(selected):
        row = pair_rows[int(i)]
        pred = bool(selected_prediction[i])
        truth = bool(labels[i])
        score = native_map.get(pair_key(image_a[i], image_b[i]))
        candidate_detail_rows.append({
            "image_a": image_a[i], "image_b": image_b[i], "group_a": group_a[i], "group_b": group_b[i],
            "split_a": row.get("split_a", ""), "split_b": row.get("split_b", ""), "truth": row["truth"],
            "HOG_8x8x8_distance": row["HOG_8x8x8_distance"],
            "HOG_8x8x8_best_orientation": row["HOG_8x8x8_best_orientation"],
            "HOG_8x8x8_orientation_margin": row["HOG_8x8x8_orientation_margin"],
            "HOG_rank_a": int(rank_a[i]), "HOG_rank_b": int(rank_b[i]),
            "outer_fold": int(owner[i]), "selected_k": int(selected_k_by_pair[mode][i]),
            "native_score_at_scan50": "" if score is None else score,
            "outer_native_threshold": float(threshold_by_pair[mode][i]),
            "oof_predicted_match": pred,
            "oof_class": "TP" if pred and truth else "FP" if pred else "FN" if truth else "TN",
        })
    write_csv(output_dir / "Nested_OOF_Selected_CandidatePairs.csv", detail_fields, candidate_detail_rows)

    fixed12 = candidate_masks[("mutual", 12)]
    fixed12_rows = []
    for i in np.flatnonzero(fixed12):
        row = pair_rows[int(i)]
        score = native_map.get(pair_key(image_a[i], image_b[i]))
        fixed12_rows.append({
            "image_a": image_a[i], "image_b": image_b[i], "group_a": group_a[i], "group_b": group_b[i],
            "truth": row["truth"], "HOG_distance": row["HOG_8x8x8_distance"],
            "HOG_rank_a": int(rank_a[i]), "HOG_rank_b": int(rank_b[i]),
            "native_score_at_scan50": "" if score is None else score,
        })
    write_csv(output_dir / "Fixed_Mutual_Top12_Candidates.csv",
              ["image_a", "image_b", "group_a", "group_b", "truth", "HOG_distance",
               "HOG_rank_a", "HOG_rank_b", "native_score_at_scan50"], fixed12_rows)

    native_coverage_rows = []
    for row in native_rows:
        a, b = row["image_a"], row["image_b"]
        if (a, b) in rank_map:
            ra, rb = rank_map[(a, b)], rank_map[(b, a)]
        else:
            ra, rb = rank_map[(b, a)], rank_map[(a, b)]
        item: dict[str, object] = dict(row)
        item["HOG_rank_a"] = ra
        item["HOG_rank_b"] = rb
        for k in (3, 9, 12):
            item[f"HOG_mutual_top{k}"] = (ra <= k and rb <= k)
        native_coverage_rows.append(item)
    if native_coverage_rows:
        write_csv(output_dir / "Native_BroadScan_CandidateCoverage.csv",
                  list(native_coverage_rows[0]), native_coverage_rows)

    write_csv(output_dir / "Native_Baseline_OOF.csv",
              ["method", "fold_thresholds", "candidate_pairs", "candidate_reduction", *baseline_metrics.keys()], [{
                  "method": "Native BlockSSIM OOF baseline",
                  "fold_thresholds": ";".join(f"{v:.6f}" for v in baseline_thresholds),
                  "candidate_pairs": total_pairs, "candidate_reduction": 0.0, **baseline_metrics,
              }])

    elapsed = time.perf_counter() - started
    summary = {
        "image_count": image_count, "group_count": len(group_counts),
        "total_pairs": total_pairs, "positive_pairs": positive_count, "negative_pairs": negative_count,
        "native_blockssim_pairs_at_scan50": len(native_rows),
        "hog_nested_mutual_candidate_pairs": int(nested_oof_candidates["mutual"].sum()),
        "hog_nested_mutual_reduction": 1.0 - float(nested_oof_candidates["mutual"].mean()),
        "analysis_seconds": elapsed,
    }
    write_csv(output_dir / "Analysis_Runtime.csv", ["metric", "value"],
              [{"metric": key, "value": value} for key, value in summary.items()])

    report_lines = [
        "# UKBench 獨立資料集：HOG 候選篩選驗證",
        "",
        "## 資料規模",
        f"- 圖片：{image_count:,} 張；來源群組：{len(group_counts):,} 組。",
        f"- 全配對：{total_pairs:,}；正例：{positive_count:,}；負例：{negative_count:,}。",
        f"- Native BlockSSIM 在 50 掃描上限回報：{len(native_rows):,} 組。",
        "",
        "## 五折巢狀交叉驗證",
        "| 方法 | TP | FP | Precision | Recall | F1 | 候選數 | 候選縮減 |",
        "|---|---:|---:|---:|---:|---:|---:|---:|",
        f"| Native BlockSSIM | {baseline_metrics['tp']} | {baseline_metrics['fp']} | {baseline_metrics['precision']:.4%} | {baseline_metrics['recall']:.4%} | {baseline_metrics['f1']:.4f} | {total_pairs:,} | 0% |",
    ]
    for row in nested_summary_rows:
        report_lines.append(
            f"| HOG mutual + Native ({row['outer_selected_k_by_fold']}) | {row['tp']} | {row['fp']} | "
            f"{row['precision']:.4%} | {row['recall']:.4%} | {row['f1']:.4f} | "
            f"{row['candidate_pairs']:,} | {row['candidate_reduction']:.2%} |"
        )
    report_lines += [
        "",
        "注意：本表是離線候選集合模擬。Native BlockSSIM 的分數來自整批圖片的廣泛掃描；這不是已改造的實際兩階段產品流程，也不是速度提升的實測。",
        "HOG 特徵本身仍以全配對距離產生排名；若要真正減少 CPU，還必須設計並量測可擴展的索引／近似近鄰候選產生器。",
        "",
        f"候選分析耗時：{elapsed:.3f} 秒。",
    ]
    (output_dir / "UKBench_HOG_Gate_Report.md").write_text("\n".join(report_lines) + "\n", encoding="utf-8")
    print("UKBENCH HOG CANDIDATE ANALYSIS COMPLETE")
    for key, value in summary.items():
        print(f"{key}={value}")
    return summary


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", type=Path, required=True)
    parser.add_argument("--feature-pairs", type=Path, required=True)
    parser.add_argument("--native-pairs", type=Path, required=True)
    parser.add_argument("--output-dir", type=Path, required=True)
    args = parser.parse_args()
    try:
        analyse(args.manifest, args.feature_pairs, args.native_pairs, args.output_dir)
    except Exception as exc:  # noqa: BLE001 - retain concise actionable CLI failures.
        parser.exit(1, f"UKBENCH HOG CANDIDATE ANALYSIS FAILED: {exc}\n")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
