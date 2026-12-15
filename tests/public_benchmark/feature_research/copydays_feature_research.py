#!/usr/bin/env python3
"""Isolated Copydays feature research; does not call or modify AntiDupl production code."""
from __future__ import annotations

import argparse
import csv
import math
import platform
import time
import tempfile
from collections import Counter
from pathlib import Path
from typing import Any, Iterable

import numpy as np
from PIL import Image, ImageOps, __version__ as PILLOW_VERSION

IMAGE_RESAMPLING = Image.Resampling.LANCZOS
# Keep descriptor orientation labels and ordering identical to pdqhash.compute_dihedral().
ORIENTATION_NAMES = (
    "R0", "R90", "R180", "R270",
    "VFlip", "HFlip", "R90_VFlip", "R90_HFlip",
)
PDQ_ORIENTATION_NAMES = ORIENTATION_NAMES
METHODS = (
    "DHash64",
    "PHash64",
    "PDQ256",
    "PDQ256_Quality50",
    "Gray32_MAE",
    "Gray_MultiScale_32_64_128",
    "GradientMagnitude32_MAE",
    "HOG_8x8x8",
    "GrayEdge_Hybrid_70_30",
)


def log(message: str) -> None:
    print(message, flush=True)


def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def write_csv(path: Path, fieldnames: list[str], rows: Iterable[dict[str, object]]) -> int:
    path.parent.mkdir(parents=True, exist_ok=True)
    count = 0
    with path.open("w", encoding="utf-8-sig", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=fieldnames, extrasaction="ignore")
        writer.writeheader()
        for row in rows:
            writer.writerow(row)
            count += 1
    return count


def dct_matrix(size: int, keep: int) -> np.ndarray:
    """Orthonormal DCT-II basis; only the lowest `keep` frequencies are retained."""
    x = np.arange(size, dtype=np.float32)
    k = np.arange(keep, dtype=np.float32)[:, None]
    matrix = np.cos((np.pi / (2.0 * size)) * k * (2.0 * x[None, :] + 1.0)).astype(np.float32)
    matrix[0, :] *= math.sqrt(1.0 / size)
    if keep > 1:
        matrix[1:, :] *= math.sqrt(2.0 / size)
    return matrix


DCT32_8 = dct_matrix(32, 8)
DCT128_16 = dct_matrix(128, 16)
POPCOUNT_TABLE = np.asarray([int(i).bit_count() for i in range(256)], dtype=np.uint8)


def pack_pdq_hash(value: Any) -> np.ndarray:
    """Normalize the pdqhash binding's 256-bit output into exactly 32 bytes."""
    if isinstance(value, str):
        raw = bytes.fromhex(value.strip())
        if len(raw) != 32:
            raise RuntimeError(f"PDQ hex hash must be 32 bytes, received {len(raw)}.")
        return np.frombuffer(raw, dtype=np.uint8).copy()
    if isinstance(value, (bytes, bytearray, memoryview)):
        raw = bytes(value)
        if len(raw) == 32:
            return np.frombuffer(raw, dtype=np.uint8).copy()
    array = np.asarray(value)
    if array.size == 256:
        bits = np.asarray(array, dtype=np.uint8).reshape(-1)
        if np.any(bits > 1):
            raise RuntimeError("PDQ 256-element hash vector must contain only 0/1 bits.")
        return np.packbits(bits, bitorder="big")
    if array.size == 32 and array.dtype.itemsize == 1:
        return np.asarray(array, dtype=np.uint8).reshape(32).copy()
    if array.size == 16 and array.dtype.itemsize == 2:
        words = np.asarray(array, dtype="<u2").reshape(16)
        return words.view(np.uint8).copy()
    raise RuntimeError(
        "Unsupported pdqhash hash representation: "
        f"type={type(value).__name__}, dtype={array.dtype}, shape={array.shape}."
    )


def hash_distance_matrix(first: np.ndarray, second: np.ndarray) -> np.ndarray:
    """Return normalized Hamming distances for [batch] vs [batch, orientations]."""
    xor = np.bitwise_xor(first[:, None, :], second)
    byte_view = xor.reshape(xor.shape[0], xor.shape[1], 32)
    return POPCOUNT_TABLE[byte_view].sum(axis=2, dtype=np.uint16).astype(np.float32) / 256.0


def dhash64(gray32: np.ndarray) -> np.uint64:
    small = np.asarray(
        Image.fromarray(np.uint8(np.clip(gray32 * 255.0, 0, 255))).resize((9, 8), IMAGE_RESAMPLING),
        dtype=np.uint8,
    )
    bits = (small[:, 1:] > small[:, :-1]).reshape(-1)
    value = 0
    for bit in bits:
        value = (value << 1) | int(bit)
    return np.uint64(value)


def phash64(gray32: np.ndarray) -> np.uint64:
    coefficients = DCT32_8 @ gray32 @ DCT32_8.T
    low = coefficients.reshape(-1)
    median = float(np.median(low[1:]))
    bits = low > median
    value = 0
    for bit in bits:
        value = (value << 1) | int(bit)
    return np.uint64(value)


def popcount64_distance(first: np.ndarray, second: np.ndarray) -> np.ndarray:
    xor = np.bitwise_xor(first[:, None], second)
    raw = xor.view(np.uint8).reshape(xor.shape[0], xor.shape[1], 8)
    return POPCOUNT_TABLE[raw].sum(axis=2, dtype=np.uint16).astype(np.float32) / 64.0


def sobel_magnitude(image: np.ndarray) -> np.ndarray:
    padded = np.pad(image, 1, mode="reflect")
    top, middle, bottom = padded[:-2], padded[1:-1], padded[2:]
    gx = ((top[:, 2:] + 2.0 * middle[:, 2:] + bottom[:, 2:]) -
          (top[:, :-2] + 2.0 * middle[:, :-2] + bottom[:, :-2])) * 0.25
    gy = ((bottom[:, :-2] + 2.0 * bottom[:, 1:-1] + bottom[:, 2:]) -
          (top[:, :-2] + 2.0 * top[:, 1:-1] + top[:, 2:])) * 0.25
    return np.clip(np.sqrt(gx * gx + gy * gy) / math.sqrt(2.0), 0.0, 1.0).astype(np.float32)


def hog_8x8x8(gray32: np.ndarray) -> np.ndarray:
    padded = np.pad(gray32, 1, mode="reflect")
    top, middle, bottom = padded[:-2], padded[1:-1], padded[2:]
    gx = ((top[:, 2:] + 2.0 * middle[:, 2:] + bottom[:, 2:]) -
          (top[:, :-2] + 2.0 * middle[:, :-2] + bottom[:, :-2])) * 0.25
    gy = ((bottom[:, :-2] + 2.0 * bottom[:, 1:-1] + bottom[:, 2:]) -
          (top[:, :-2] + 2.0 * top[:, 1:-1] + top[:, 2:])) * 0.25
    magnitude = np.sqrt(gx * gx + gy * gy)
    angle = np.mod(np.arctan2(gy, gx), np.pi)
    bins = np.minimum(7, np.floor(angle * (8.0 / np.pi)).astype(np.int32))
    result = np.zeros((8, 8, 8), dtype=np.float32)
    for cy in range(8):
        for cx in range(8):
            y0, x0 = cy * 4, cx * 4
            hist = np.bincount(
                bins[y0:y0 + 4, x0:x0 + 4].reshape(-1),
                weights=magnitude[y0:y0 + 4, x0:x0 + 4].reshape(-1),
                minlength=8,
            ).astype(np.float32)
            norm = float(hist.sum())
            if norm > 1e-8:
                hist /= norm
            result[cy, cx] = hist
    return result.reshape(-1)


def load_pdq_module():
    try:
        import pdqhash  # type: ignore[import-not-found]
    except ImportError as exc:
        raise RuntimeError(
            "The pinned PDQ research dependency is missing. Install "
            "tests/public_benchmark/feature_research/requirements.txt."
        ) from exc
    if not hasattr(pdqhash, "compute_dihedral"):
        raise RuntimeError("Installed pdqhash package does not expose compute_dihedral().")
    return pdqhash


def get_pdq_dihedral(pdq_module: Any, rgb: np.ndarray) -> tuple[np.ndarray, int]:
    raw_hashes, quality = pdq_module.compute_dihedral(np.ascontiguousarray(rgb, dtype=np.uint8), resample=True)
    if len(raw_hashes) != 8:
        raise RuntimeError(f"PDQ compute_dihedral must return 8 orientations, got {len(raw_hashes)}.")
    packed = np.stack([pack_pdq_hash(value) for value in raw_hashes], axis=0)
    q = int(np.asarray(quality).reshape(-1)[0])
    if q < 0 or q > 100:
        raise RuntimeError(f"PDQ quality value outside [0,100]: {q}")
    return packed, q


def extract_image_descriptors(image_path: Path, pdq_module: Any) -> dict[str, np.ndarray | int]:
    with Image.open(image_path) as opened:
        image = ImageOps.exif_transpose(opened).convert("RGB")
        if image.width <= 0 or image.height <= 0:
            raise RuntimeError(f"Invalid image dimensions: {image_path}")
        rgb128 = np.asarray(image.resize((128, 128), IMAGE_RESAMPLING), dtype=np.uint8)
        gray128 = np.asarray(Image.fromarray(rgb128).convert("L"), dtype=np.float32) / 255.0
        gray64 = np.asarray(Image.fromarray(rgb128).convert("L").resize((64, 64), IMAGE_RESAMPLING), dtype=np.float32) / 255.0
        gray32 = np.asarray(Image.fromarray(rgb128).convert("L").resize((32, 32), IMAGE_RESAMPLING), dtype=np.float32) / 255.0
        # PDQ is calculated from the decoded RGB image; use the library's own
        # dihedral implementation to avoid re-implementing Meta's Jarosz/DCT path.
        pdq_hashes, pdq_quality = get_pdq_dihedral(pdq_module, np.asarray(image, dtype=np.uint8))

    gray32_o, gray64_o, dct128_o, edge32_o, hog_o = [], [], [], [], []
    dhash_o, phash_o = [], []
    def dihedral_views(image: np.ndarray) -> list[np.ndarray]:
        r0 = image
        r90 = np.rot90(image, 1)
        r180 = np.rot90(image, 2)
        r270 = np.rot90(image, 3)
        return [
            r0, r90, r180, r270,
            np.flipud(image), np.fliplr(image),
            np.flipud(r90), np.fliplr(r90),
        ]

    views32 = dihedral_views(gray32)
    views64 = dihedral_views(gray64)
    views128 = dihedral_views(gray128)
    for g32, g64, g128 in zip(views32, views64, views128):
        g32 = np.ascontiguousarray(g32, dtype=np.float32)
        g64 = np.ascontiguousarray(g64, dtype=np.float32)
        g128 = np.ascontiguousarray(g128, dtype=np.float32)
        gray32_o.append(g32)
        gray64_o.append(g64)
        # 16x16 low-frequency spectral descriptor from the 128x128 level.
        dct128_o.append((DCT128_16 @ g128 @ DCT128_16.T).reshape(-1).astype(np.float32))
        edge32_o.append(sobel_magnitude(g32).reshape(-1))
        hog_o.append(hog_8x8x8(g32))
        dhash_o.append(dhash64(g32))
        phash_o.append(phash64(g32))

    return {
        "gray32": np.stack(gray32_o),
        "gray64": np.stack(gray64_o),
        "dct128": np.stack(dct128_o),
        "edge32": np.stack(edge32_o),
        "hog": np.stack(hog_o),
        "dhash": np.asarray(dhash_o, dtype=np.uint64),
        "phash": np.asarray(phash_o, dtype=np.uint64),
        "pdq": pdq_hashes,
        "pdq_quality": pdq_quality,
    }


def calc_counts(labels: np.ndarray, predicted: np.ndarray) -> dict[str, float | int]:
    tp = int(np.count_nonzero(labels & predicted))
    fp = int(np.count_nonzero(~labels & predicted))
    fn = int(np.count_nonzero(labels & ~predicted))
    tn = int(np.count_nonzero(~labels & ~predicted))
    precision = tp / (tp + fp) if tp + fp else 0.0
    recall = tp / (tp + fn) if tp + fn else 0.0
    specificity = tn / (tn + fp) if tn + fp else 0.0
    f1 = 2.0 * precision * recall / (precision + recall) if precision + recall else 0.0
    return {
        "tp": tp, "fp": fp, "tn": tn, "fn": fn,
        "precision": precision, "recall": recall,
        "specificity": specificity, "f1": f1,
    }


def operating_point(
    scores: np.ndarray, labels: np.ndarray, mode: str, score_ceiling: float | None = None
) -> tuple[float | None, dict[str, float | int]]:
    if scores.size != labels.size or scores.size == 0:
        raise RuntimeError("Operating-point arrays are empty or have different lengths.")
    if not np.all(np.isfinite(scores)):
        raise RuntimeError("Operating-point scores contain NaN or infinity.")
    order = np.argsort(scores, kind="mergesort")
    sorted_scores = scores[order]
    sorted_labels = labels[order].astype(np.int64)
    unique = np.unique(sorted_scores)
    if score_ceiling is not None:
        unique = unique[unique <= score_ceiling + 1e-12]
        if unique.size == 0:
            return None, {}
    # Evaluate only at actual score events; equal scores are included together.
    cumulative_tp = np.cumsum(sorted_labels)
    cumulative_fp = np.cumsum(1 - sorted_labels)
    right = np.searchsorted(sorted_scores, unique, side="right") - 1
    tp = cumulative_tp[right]
    fp = cumulative_fp[right]
    total_pos = int(labels.sum())
    total_neg = int(labels.size - total_pos)
    fn = total_pos - tp
    tn = total_neg - fp
    precision = np.divide(tp, tp + fp, out=np.zeros_like(tp, dtype=np.float64), where=(tp + fp) > 0)
    recall = tp / total_pos if total_pos else np.zeros_like(tp, dtype=np.float64)
    specificity = tn / total_neg if total_neg else np.ones_like(tn, dtype=np.float64)
    f1 = np.divide(2.0 * precision * recall, precision + recall,
                   out=np.zeros_like(precision), where=(precision + recall) > 0)

    if mode == "maximum_f1":
        candidates = np.flatnonzero(np.isclose(f1, np.max(f1), rtol=0.0, atol=1e-15))
        # Match the native analyzer's deterministic tie-break: higher precision,
        # then the lower (more conservative) threshold.
        index = int(candidates[np.lexsort((unique[candidates], -precision[candidates]))[0]])
    elif mode.startswith("precision_"):
        minimum = float(mode.split("_", 1)[1])
        valid = np.flatnonzero(precision + 1e-15 >= minimum)
        if valid.size == 0:
            return None, {}
        best_recall = np.max(recall[valid])
        best = valid[np.isclose(recall[valid], best_recall, rtol=0.0, atol=1e-15)]
        index = int(best[np.lexsort((unique[best], -precision[best]))[0]])
    elif mode.startswith("specificity_"):
        minimum = float(mode.split("_", 1)[1])
        valid = np.flatnonzero(specificity + 1e-15 >= minimum)
        if valid.size == 0:
            return None, {}
        best_recall = np.max(recall[valid])
        best = valid[np.isclose(recall[valid], best_recall, rtol=0.0, atol=1e-15)]
        index = int(best[np.lexsort((unique[best], -precision[best]))[0]])
    elif mode == "zero_fp":
        valid = np.flatnonzero(fp == 0)
        if valid.size == 0:
            return None, {}
        best_recall = np.max(recall[valid])
        best = valid[np.isclose(recall[valid], best_recall, rtol=0.0, atol=1e-15)]
        index = int(best[np.lexsort((unique[best], -precision[best]))[0]])
    else:
        raise ValueError(f"Unknown operating-point mode: {mode}")

    threshold = float(unique[index])
    counts = {
        "tp": int(tp[index]), "fp": int(fp[index]), "tn": int(tn[index]), "fn": int(fn[index]),
        "precision": float(precision[index]), "recall": float(recall[index]),
        "specificity": float(specificity[index]), "f1": float(f1[index]),
    }
    return threshold, counts


def average_precision(scores: np.ndarray, labels: np.ndarray) -> float:
    positives = int(labels.sum())
    if positives == 0:
        return 0.0
    order = np.argsort(scores, kind="mergesort")
    sorted_scores = scores[order]
    sorted_labels = labels[order].astype(np.int64)
    unique = np.unique(sorted_scores)
    right = np.searchsorted(sorted_scores, unique, side="right") - 1
    cum_tp = np.cumsum(sorted_labels)[right]
    cum_fp = np.cumsum(1 - sorted_labels)[right]
    precision = cum_tp / np.maximum(1, cum_tp + cum_fp)
    positive_events = np.diff(np.concatenate(([0], cum_tp)))
    return float(np.sum((positive_events / positives) * precision))


def score_pairs(
    descriptors: list[dict[str, np.ndarray | int]],
    pair_i: np.ndarray,
    pair_j: np.ndarray,
    chunk_size: int,
) -> tuple[dict[str, np.ndarray], dict[str, np.ndarray], dict[str, np.ndarray]]:
    scores = {method: np.empty(pair_i.size, dtype=np.float32) for method in METHODS}
    best_orientations = {method: np.empty(pair_i.size, dtype=np.uint8) for method in METHODS}
    orientation_margins = {method: np.empty(pair_i.size, dtype=np.float32) for method in METHODS}
    arrays: dict[str, np.ndarray] = {}
    for key in ("gray32", "gray64", "dct128", "edge32", "hog", "dhash", "phash", "pdq"):
        arrays[key] = np.stack([np.asarray(row[key]) for row in descriptors], axis=0)
    qualities = np.asarray([int(row["pdq_quality"]) for row in descriptors], dtype=np.uint8)

    for start in range(0, pair_i.size, chunk_size):
        stop = min(pair_i.size, start + chunk_size)
        ai, bi = pair_i[start:stop], pair_j[start:stop]
        # The eight dihedral transforms form a closed group. Fix image A at its
        # original orientation and compare it with all eight transforms of B;
        # this gives the minimum relative-orientation distance without an 8x8
        # Cartesian product.
        a32, b32 = arrays["gray32"][ai, 0], arrays["gray32"][bi]
        a64, b64 = arrays["gray64"][ai, 0], arrays["gray64"][bi]
        a128, b128 = arrays["dct128"][ai, 0], arrays["dct128"][bi]
        ae, be = arrays["edge32"][ai, 0], arrays["edge32"][bi]
        ah, bh = arrays["hog"][ai, 0], arrays["hog"][bi]

        d32 = np.abs(a32[:, None, :, :] - b32).mean(axis=(2, 3), dtype=np.float32)
        d64 = np.abs(a64[:, None, :, :] - b64).mean(axis=(2, 3), dtype=np.float32)
        # For a full-scale constant luminance change of 1.0, the mean absolute
        # difference of the 16x16 orthonormal low-frequency DCT coefficients is 0.5.
        d128 = np.abs(a128[:, None, :] - b128).mean(axis=2, dtype=np.float32) / 0.5
        dedge = np.abs(ae[:, None, :] - be).mean(axis=2, dtype=np.float32)
        dhog = np.abs(ah[:, None, :] - bh).reshape(stop - start, 8, 64, 8).sum(axis=3).mean(axis=2) * 0.5

        d_multi = 0.4 * d32 + 0.4 * d64 + 0.2 * d128
        d_hybrid = 0.7 * d_multi + 0.3 * dedge
        d_dhash = popcount64_distance(arrays["dhash"][ai, 0], arrays["dhash"][bi])
        d_phash = popcount64_distance(arrays["phash"][ai, 0], arrays["phash"][bi])
        d_pdq = hash_distance_matrix(arrays["pdq"][ai, 0], arrays["pdq"][bi])

        method_distances = {
            "DHash64": d_dhash,
            "PHash64": d_phash,
            "PDQ256": d_pdq,
            "PDQ256_Quality50": np.where(np.minimum(qualities[ai], qualities[bi])[:, None] >= 50, d_pdq, 1.000001),
            "Gray32_MAE": d32,
            "Gray_MultiScale_32_64_128": d_multi,
            "GradientMagnitude32_MAE": dedge,
            "HOG_8x8x8": dhog,
            "GrayEdge_Hybrid_70_30": d_hybrid,
        }
        for method, values in method_distances.items():
            best = np.argmin(values, axis=1)
            ordered = np.partition(values, kth=1, axis=1)
            margin = ordered[:, 1] - ordered[:, 0]
            if method == "PDQ256_Quality50":
                rejected_quality = np.minimum(qualities[ai], qualities[bi]) < 50
                best[rejected_quality] = 255  # No orientation was evaluated for rejected pairs.
                margin[rejected_quality] = np.nan
            scores[method][start:stop] = values[np.arange(stop - start), best.clip(max=7)]
            best_orientations[method][start:stop] = best.astype(np.uint8)
            orientation_margins[method][start:stop] = margin
        if (start // chunk_size) % 50 == 0:
            log(f"Scored pairs: {stop:,}/{pair_i.size:,}")

    return scores, best_orientations, orientation_margins


def write_metrics(
    labels: np.ndarray,
    scores: dict[str, np.ndarray],
    group_folds_a: np.ndarray,
    group_folds_b: np.ndarray,
    pair_owner_fold: np.ndarray,
    output_dir: Path,
) -> tuple[list[dict[str, object]], list[dict[str, object]]]:
    op_rows: list[dict[str, object]] = []
    cv_rows: list[dict[str, object]] = []
    modes = (
        ("maximum_f1", "maximum_f1"),
        ("precision_99pct", "precision_0.99"),
        ("precision_999pct", "precision_0.999"),
        ("specificity_999pct", "specificity_0.999"),
        ("specificity_9999pct", "specificity_0.9999"),
        ("zero_fp", "zero_fp"),
    )
    for method, values in scores.items():
        ap = average_precision(values, labels)
        for mode_name, mode in modes:
            threshold, counts = operating_point(
                values, labels, mode, score_ceiling=1.0 if method == "PDQ256_Quality50" else None
            )
            op_rows.append({
                "method": method,
                "operating_point": mode_name,
                "available": "yes" if threshold is not None else "no",
                "threshold": "" if threshold is None else threshold,
                "average_precision": ap,
                **counts,
                "population": "all_pairs_oracle",
            })
        if method in ("PDQ256", "PDQ256_Quality50"):
            # Meta's documented starting point is Hamming distance <=31/256;
            # Quality50 additionally rejects hashes with quality <=49.
            reference_threshold = 31.0 / 256.0
            reference_counts = calc_counts(labels, values <= reference_threshold)
            op_rows.append({
                "method": method,
                "operating_point": "meta_reference_31_bits",
                "available": "yes",
                "threshold": reference_threshold,
                "average_precision": ap,
                **reference_counts,
                "population": "fixed_external_reference",
            })

        # Full-coverage group-holdout OOF: every pair is assigned once to one
        # endpoint's held-out source-group fold. Training excludes every pair
        # touching that fold. The pair's other endpoint may belong to a group
        # represented by separate training pairs, but this exact pair never
        # appears in both training and test. This retains the full 74,305-pair
        # prevalence while testing on at least one unseen source group.
        for validation_mode in ("full_oof_group_holdout", "strict_both_groups_held_out"):
            oof_labels: list[np.ndarray] = []
            oof_predictions: list[np.ndarray] = []
            for fold in range(5):
                train_mask = (group_folds_a != fold) & (group_folds_b != fold)
                if validation_mode == "full_oof_group_holdout":
                    test_mask = pair_owner_fold == fold
                else:
                    # Strict secondary analysis: both source groups in a
                    # negative pair must be in the same held-out fold.
                    test_mask = (group_folds_a == fold) & (group_folds_b == fold)
                if not np.any(test_mask) or not np.any(train_mask):
                    raise RuntimeError(
                        f"{validation_mode} fold {fold} has an empty train or test partition."
                    )
                if np.any(train_mask & test_mask):
                    raise RuntimeError(f"{validation_mode} fold {fold} leaks pair rows between train and test.")
                threshold, _ = operating_point(
                    values[train_mask], labels[train_mask], "maximum_f1",
                    score_ceiling=1.0 if method == "PDQ256_Quality50" else None,
                )
                if threshold is None:
                    raise RuntimeError(f"{validation_mode} fold {fold} has no train threshold.")
                prediction = values[test_mask] <= threshold + 1e-12
                test_counts = calc_counts(labels[test_mask], prediction)
                cv_rows.append({
                    "validation_mode": validation_mode,
                    "method": method,
                    "fold": fold,
                    "threshold_from_training": threshold,
                    "train_pairs": int(np.count_nonzero(train_mask)),
                    "train_positive_pairs": int(np.count_nonzero(labels[train_mask])),
                    "test_pairs": int(np.count_nonzero(test_mask)),
                    "test_positive_pairs": int(np.count_nonzero(labels[test_mask])),
                    "test_negative_pairs": int(np.count_nonzero(~labels[test_mask])),
                    **test_counts,
                })
                oof_labels.append(labels[test_mask])
                oof_predictions.append(prediction)
            oof = calc_counts(np.concatenate(oof_labels), np.concatenate(oof_predictions))
            cv_rows.append({
                "validation_mode": validation_mode,
                "method": method,
                "fold": "aggregate_oof",
                "threshold_from_training": "per_fold",
                "train_pairs": "",
                "train_positive_pairs": "",
                "test_pairs": int(sum(len(x) for x in oof_labels)),
                "test_positive_pairs": int(sum(int(x.sum()) for x in oof_labels)),
                "test_negative_pairs": int(sum(int(len(x) - x.sum()) for x in oof_labels)),
                **oof,
            })

    write_csv(output_dir / "copydays_feature_research_operating_points.csv",
              ["method", "operating_point", "available", "threshold", "average_precision", "tp", "fp", "tn", "fn",
               "precision", "recall", "specificity", "f1", "population"], op_rows)
    write_csv(output_dir / "copydays_feature_research_group_cv.csv",
              ["validation_mode", "method", "fold", "threshold_from_training", "train_pairs", "train_positive_pairs",
               "test_pairs", "test_positive_pairs", "test_negative_pairs", "tp", "fp", "tn", "fn",
               "precision", "recall", "specificity", "f1"], cv_rows)
    return op_rows, cv_rows


def load_native_baseline(path: Path | None) -> list[dict[str, str]]:
    if path is None or not path.is_file():
        return []
    rows = read_csv(path)
    return [row for row in rows if row.get("algorithm") == "BlockSSIM" and row.get("available", "yes") == "yes"]



def build_group_folds(group_counts: Counter[str], fold_count: int = 5) -> tuple[dict[str, int], dict[str, int]]:
    """Balance complete source groups across folds; never split variants of a source."""
    if fold_count < 2 or len(group_counts) < fold_count:
        raise RuntimeError(f"Need at least {fold_count} source groups for group validation.")
    fold_images = [0] * fold_count
    fold_positive_pairs = [0] * fold_count
    assignments: dict[str, int] = {}
    # Largest groups first; stable group-ID tie-break makes the split reproducible.
    ordered = sorted(group_counts.items(), key=lambda item: (-item[1], item[0]))
    for group, image_count in ordered:
        fold = min(range(fold_count), key=lambda idx: (fold_images[idx], fold_positive_pairs[idx], idx))
        assignments[group] = fold
        fold_images[fold] += image_count
        fold_positive_pairs[fold] += image_count * (image_count - 1) // 2
    group_ranks = {group: rank for rank, group in enumerate(sorted(group_counts))}
    return assignments, group_ranks

def analyse(dataset_root: Path, manifest_path: Path, output_dir: Path,
            native_operating_points: Path | None, chunk_size: int) -> dict[str, object]:
    started = time.perf_counter()
    manifest = read_csv(manifest_path)
    required = {"relative_path", "group_id", "split_type", "is_reference"}
    if not manifest or not required.issubset(manifest[0]):
        raise RuntimeError(f"Copydays manifest must contain {sorted(required)}.")
    seen: set[str] = set()
    records: list[dict[str, str]] = []
    for row in manifest:
        relative = row["relative_path"].replace("\\", "/")
        key = relative.casefold()
        if key in seen:
            raise RuntimeError(f"Duplicate Copydays relative path: {relative}")
        seen.add(key)
        row["relative_path"] = relative
        image_path = dataset_root / Path(*relative.split("/"))
        if not image_path.is_file():
            raise RuntimeError(f"Copydays image is missing: {image_path}")
        records.append(row)
    records.sort(key=lambda row: row["relative_path"].casefold())
    groups = [row["group_id"] for row in records]
    group_counts = Counter(groups)
    positive_pairs = sum(n * (n - 1) // 2 for n in group_counts.values())
    total_pairs = len(records) * (len(records) - 1) // 2
    negative_pairs = total_pairs - positive_pairs
    if len(records) != 386 or positive_pairs != 314 or negative_pairs != 73991:
        raise RuntimeError(
            "Unexpected Copydays Original+Strong population. Expected 386 images, 314 positive and "
            f"73,991 negative pairs; received images={len(records)}, positive={positive_pairs}, "
            f"negative={negative_pairs}. Do not compare this run with the fixed Native baseline."
        )

    pdq_module = load_pdq_module()
    log(f"Preparing descriptors for {len(records)} Copydays images...")
    descriptors: list[dict[str, np.ndarray | int]] = []
    extraction_started = time.perf_counter()
    for index, row in enumerate(records, 1):
        source = dataset_root / Path(*row["relative_path"].split("/"))
        try:
            descriptors.append(extract_image_descriptors(source, pdq_module))
        except Exception as exc:
            raise RuntimeError(f"Failed to extract features for {row['relative_path']}: {exc}") from exc
        if index % 50 == 0 or index == len(records):
            log(f"Extracted image descriptors: {index}/{len(records)}")
    extraction_seconds = time.perf_counter() - extraction_started

    pair_i, pair_j = np.triu_indices(len(records), k=1)
    pair_labels = np.asarray([groups[i] == groups[j] for i, j in zip(pair_i, pair_j)], dtype=bool)
    if int(pair_labels.sum()) != positive_pairs or pair_labels.size != total_pairs:
        raise RuntimeError("Pair generation did not reproduce the Copydays manifest ground truth.")

    log(f"Scoring all {total_pairs:,} pairs across eight orientations...")
    scoring_started = time.perf_counter()
    scores, orientations, orientation_margins = score_pairs(descriptors, pair_i, pair_j, chunk_size)
    scoring_seconds = time.perf_counter() - scoring_started

    # Deterministically balance complete source groups across five folds.
    group_fold, group_rank = build_group_folds(group_counts, fold_count=5)
    fold_a = np.asarray([group_fold[groups[i]] for i in pair_i], dtype=np.uint8)
    fold_b = np.asarray([group_fold[groups[j]] for j in pair_j], dtype=np.uint8)
    rank_a = np.asarray([group_rank[groups[i]] for i in pair_i], dtype=np.uint32)
    rank_b = np.asarray([group_rank[groups[j]] for j in pair_j], dtype=np.uint32)
    # A cross-fold negative pair is assigned to exactly one of its two endpoint
    # folds using stable group ranks. Same-fold pairs naturally stay in that fold.
    choose_a = ((rank_a + rank_b) & 1) == 0
    pair_owner_fold = np.where(fold_a == fold_b, fold_a, np.where(choose_a, fold_a, fold_b)).astype(np.uint8)
    if np.unique(pair_owner_fold, return_counts=True)[1].sum() != total_pairs:
        raise RuntimeError("Group-fold pair ownership failed to cover the full pair population.")
    owner_counts = np.bincount(pair_owner_fold, minlength=5)
    strict_counts = np.asarray([
        np.count_nonzero((fold_a == fold) & (fold_b == fold)) for fold in range(5)
    ], dtype=np.int64)
    if int(owner_counts.sum()) != total_pairs or int(strict_counts.sum()) == 0:
        raise RuntimeError("Group validation split has incomplete or empty coverage.")

    score_rows: list[dict[str, object]] = []
    for position, (i, j) in enumerate(zip(pair_i, pair_j)):
        row: dict[str, object] = {
            "image_a": records[int(i)]["relative_path"],
            "image_b": records[int(j)]["relative_path"],
            "group_a": groups[int(i)], "group_b": groups[int(j)],
            "split_a": records[int(i)]["split_type"], "split_b": records[int(j)]["split_type"],
            "truth": "positive" if pair_labels[position] else "negative",
        }
        for method in METHODS:
            row[f"{method}_distance"] = f"{float(scores[method][position]):.9f}"
            orientation_index = int(orientations[method][position])
            orientation_names = PDQ_ORIENTATION_NAMES if method.startswith("PDQ256") else ORIENTATION_NAMES
            row[f"{method}_best_orientation"] = (
                "NOT_EVALUATED_LOW_QUALITY" if orientation_index == 255
                else orientation_names[orientation_index]
            )
            margin = float(orientation_margins[method][position])
            row[f"{method}_orientation_margin"] = "" if not math.isfinite(margin) else f"{margin:.9f}"
        row["pdq_min_quality"] = min(int(descriptors[int(i)]["pdq_quality"]), int(descriptors[int(j)]["pdq_quality"]))
        score_rows.append(row)
    score_fields = ["image_a", "image_b", "group_a", "group_b", "split_a", "split_b", "truth"]
    for method in METHODS:
        score_fields.extend([
            f"{method}_distance", f"{method}_best_orientation", f"{method}_orientation_margin"
        ])
    score_fields.append("pdq_min_quality")
    write_csv(output_dir / "copydays_feature_research_pair_scores.csv", score_fields, score_rows)

    op_rows, cv_rows = write_metrics(pair_labels, scores, fold_a, fold_b, pair_owner_fold, output_dir)
    native_rows = load_native_baseline(native_operating_points)
    if native_operating_points is not None:
        if not native_rows:
            raise RuntimeError(
                "The exact-commit Native BlockSSIM operating-point report is missing or contains no available rows."
            )
        if not any(row.get("operating_point") == "maximum_f1" for row in native_rows):
            raise RuntimeError("The Native BlockSSIM report has no available maximum_f1 baseline row.")
    baseline_rows = [{
        "method": "AntiDupl_Native_BlockSSIM",
        "operating_point": row.get("operating_point", ""),
        "threshold": row.get("threshold", ""),
        "average_precision": "not_available_from_native_threshold_report",
        "tp": row.get("true_positive", ""), "fp": row.get("false_positive", ""),
        "tn": row.get("true_negative", ""), "fn": row.get("false_negative", ""),
        "precision": row.get("precision", ""), "recall": row.get("recall", ""),
        "specificity": row.get("specificity", ""), "f1": row.get("f1", ""),
        "population": "native_anti_dupl_diagnostic_scan",
    } for row in native_rows]
    write_csv(output_dir / "copydays_feature_research_comparison.csv",
              ["method", "operating_point", "threshold", "average_precision", "tp", "fp", "tn", "fn",
               "precision", "recall", "specificity", "f1", "population"],
              [dict(row) for row in op_rows] + baseline_rows)

    duration = time.perf_counter() - started
    validation = [
        {"metric": "image_count", "value": len(records), "note": "Copydays Original + Strong images."},
        {"metric": "source_group_count", "value": len(group_counts), "note": "Pairs from the same group are positive."},
        {"metric": "total_pair_count", "value": total_pairs, "note": "All unordered image pairs were scored."},
        {"metric": "positive_pair_count", "value": positive_pairs, "note": "Complete same-source pair population."},
        {"metric": "negative_pair_count", "value": negative_pairs, "note": "Complete different-source pair population."},
        {"metric": "orientation_count_per_pair", "value": 8, "note": "All dihedral orientations; minimum distance retained."},
        {"metric": "orientation_margin_definition", "value": "second_best_distance_minus_best_distance", "note": "Descriptive ambiguity indicator; not a calibrated confidence probability."},
        {"metric": "pair_orientation_evaluations", "value": total_pairs * 8, "note": "For each metric, all eight orientations were compared."},
        {"metric": "group_holdout_oof_pair_count", "value": int(owner_counts.sum()), "note": "Every possible pair is assigned to exactly one held-out endpoint fold."},
        {"metric": "strict_same_fold_pair_count", "value": int(strict_counts.sum()), "note": "Secondary strict mode; only pairs with both source groups in the same fold."},
        {"metric": "fold_image_counts", "value": ";".join(str(x) for x in [sum(1 for row in records if group_fold[row["group_id"]] == f) for f in range(5)]), "note": "Image counts in folds 0 through 4; complete source groups stay together."},
        {"metric": "feature_extraction_seconds", "value": f"{extraction_seconds:.6f}", "note": "Includes PDQ dihedral hash generation."},
        {"metric": "pair_scoring_seconds", "value": f"{scoring_seconds:.6f}", "note": "All pairs and all feature metrics."},
        {"metric": "total_elapsed_seconds", "value": f"{duration:.6f}", "note": "Feature extraction, pair scoring and report writing."},
        {"metric": "python_version", "value": platform.python_version(), "note": platform.platform()},
        {"metric": "numpy_version", "value": np.__version__, "note": "Test-only research dependency."},
        {"metric": "pillow_version", "value": PILLOW_VERSION, "note": "Test-only image decoding/resampling."},
        {"metric": "pdqhash_version", "value": getattr(pdq_module, "__version__", "package metadata not exported"), "note": "Pinned to pdqhash 0.2.10 in requirements.txt."},
        {"metric": "image_retention", "value": "none", "note": "Workflow deletes downloaded Copydays image files before upload."},
    ]
    write_csv(output_dir / "copydays_feature_research_validation.csv", ["metric", "value", "note"], validation)

    lines = [
        "AntiDupl Copydays Feature Research — isolated, non-production experiment",
        "",
        f"Images: {len(records)} | Groups: {len(group_counts)}",
        f"Pairs: {total_pairs:,} | Positive: {positive_pairs:,} | Negative: {negative_pairs:,}",
        f"Orientations evaluated per pair and metric: 8 ({total_pairs * 8:,} evaluations)",
        f"Feature extraction: {extraction_seconds:.3f} s | Pair scoring: {scoring_seconds:.3f} s | Total: {duration:.3f} s",
        "",
        "Methods (all distances: lower is more similar):",
        "- DHash64 / PHash64: standard 64-bit perceptual hash baselines.",
        "- PDQ256: Meta PDQ 256-bit hash using the pdqhash compute_dihedral implementation; also reports Meta's suggested starting threshold of 31/256.",
        "- PDQ256_Quality50: same PDQ distance, but pair is always rejected when either quality score is below 50; its threshold sweep is capped at 1.0 so the sentinel cannot re-include rejected pairs.",
        "- Gray32_MAE: mean absolute luminance distance at 32x32.",
        "- Gray_MultiScale_32_64_128: fixed 0.4*Gray32 + 0.4*Gray64 + 0.2*mean absolute difference of 16x16 low-frequency 128x128 orthonormal DCT coefficients / 0.5.",
        "- GradientMagnitude32_MAE: Sobel gradient-magnitude distance at 32x32.",
        "- HOG_8x8x8: 8x8 spatial cells with 8 unsigned gradient-orientation bins; cell histograms L1-normalized.",
        "- GrayEdge_Hybrid_70_30: fixed 0.7*multi-scale grayscale + 0.3*gradient-magnitude distance.",
        "",
        "Each metric independently selects its best of eight dihedral orientations. The best orientation and the second-best-minus-best distance margin are recorded per pair; a small margin indicates orientation ambiguity, not a calibrated probability.",
        "All 74,305 unordered pairs are included. The feature methods are independent Python research implementations, not AntiDupl production scores.",
        "All-pairs operating points are in-sample dataset-oracle thresholds and are descriptive only; they must not be interpreted as generalization performance.",
        "average_precision is pairwise AP over this complete pair ranking; it is not the image-retrieval mAP reported by Copydays/SSCD papers and is not directly comparable to those figures.",
        "Full-coverage 5-fold group-holdout OOF assigns every pair exactly once to one endpoint's held-out source-group fold; training excludes every pair touching that fold. A pair's other endpoint can occur in separate training pairs, but the exact pair is never shared. This preserves the complete pair prevalence.",
        "A secondary strict_both_groups_held_out mode evaluates only pairs where both source groups are in the same held-out fold. It has a different positive/negative prevalence and must not be compared directly with full-population precision.",
        "The Native BlockSSIM rows in the comparison CSV are measured through the exact-commit AntiDupl DLL; other methods are independent feature metrics.",
        "PDQ is provided by the pinned pdqhash binding. Meta suggests starting with Hamming distance <=31 and discarding quality <=49; these fixed-reference rows are kept separate from the Copydays-derived oracle operating points.",
        "Meta notes that eight dihedral PDQ hashes are not guaranteed to be exactly rotation-invariant; small DCT-grid alignment differences can remain.",
        "PDQ output can vary slightly with image decoding/resampling implementations; this run uses Pillow RGB decode and resample=True.",
        "No changes to src/, formal thresholds, candidate retrieval or production algorithm were made.",
        "",
        "See pair_scores.csv for every pair, every metric score and the best orientation; see operating_points.csv and group_cv.csv for metrics.",
    ]
    if native_rows:
        lines += ["", "Native BlockSSIM reference operating points:"]
        for row in native_rows:
            lines.append(
                f"- {row.get('operating_point')}: threshold={row.get('threshold')}, "
                f"TP={row.get('tp')}, FP={row.get('fp')}, TN={row.get('tn')}, FN={row.get('fn')}, "
                f"Precision={row.get('precision')}, Recall={row.get('recall')}, F1={row.get('f1')}"
            )
    (output_dir / "README_Copydays_Feature_Research.txt").write_text("\n".join(lines) + "\n", encoding="utf-8")

    return {
        "images": len(records), "groups": len(group_counts), "pairs": total_pairs,
        "positive_pairs": positive_pairs, "negative_pairs": negative_pairs,
        "feature_extraction_seconds": extraction_seconds,
        "pair_scoring_seconds": scoring_seconds,
        "total_elapsed_seconds": duration,
    }


def self_test() -> int:
    # Deterministic, dependency-light checks for descriptor shape, invariance
    # bookkeeping, hash distances, HOG normalization and operating-point math.
    assert ORIENTATION_NAMES == PDQ_ORIENTATION_NAMES
    assert len(ORIENTATION_NAMES) == 8 and len(set(ORIENTATION_NAMES)) == 8
    base = np.zeros((32, 32), dtype=np.float32)
    base[4:28, 7:25] = 0.8
    rotated = np.rot90(base)
    assert dhash64(base) == dhash64(np.ascontiguousarray(base))
    assert phash64(base) == phash64(np.ascontiguousarray(base))
    assert 0.0 <= float(sobel_magnitude(base).min()) <= 1.0
    hog = hog_8x8x8(base).reshape(8, 8, 8)
    assert hog.shape == (8, 8, 8)
    assert np.all(hog.sum(axis=2) <= 1.00001)
    assert np.all(hog.sum(axis=2) >= 0.0)
    packed = pack_pdq_hash(np.asarray([i % 2 for i in range(256)], dtype=np.uint8))
    assert packed.shape == (32,)
    assert np.all(hash_distance_matrix(packed[None, :], packed[None, None, :]) == 0.0)
    # A square image rotated by 90 degrees is compared in the same orientation set.
    rotated_variants = [np.rot90(rotated, k) for k in range(4)]
    min_mae = min(float(np.abs(base - candidate).mean()) for candidate in rotated_variants)
    assert min_mae == 0.0
    labels = np.asarray([True, True, False, False])
    scores = np.asarray([0.01, 0.10, 0.50, 0.90], dtype=np.float32)
    threshold, counts = operating_point(scores, labels, "maximum_f1")
    assert threshold is not None and abs(threshold - 0.10) < 1e-7 and counts["tp"] == 2 and counts["fp"] == 0
    unavailable_threshold, unavailable_counts = operating_point(
        np.asarray([0.01, 0.10], dtype=np.float32),
        np.asarray([False, True]), "precision_1.0"
    )
    assert unavailable_threshold is None and unavailable_counts == {}
    quality_scores = np.asarray([0.10, 0.20, 1.000001, 1.000001], dtype=np.float32)
    quality_labels = np.asarray([True, False, True, False])
    quality_threshold, quality_counts = operating_point(
        quality_scores, quality_labels, "maximum_f1", score_ceiling=1.0
    )
    assert quality_threshold is not None and quality_threshold <= 1.0
    assert quality_counts["tp"] == 1 and quality_counts["fp"] == 0 and quality_counts["fn"] == 1
    assert average_precision(scores, labels) == 1.0

    # Verify full-coverage group-holdout ownership: every unordered pair is
    # assigned exactly once, every positive stays with its complete source
    # group, and held-out pairs never enter the corresponding training fold.
    synthetic_group_counts: Counter[str] = Counter({
        "g00": 3, "g01": 2, "g02": 4, "g03": 2, "g04": 3,
        "g05": 2, "g06": 4, "g07": 2, "g08": 3, "g09": 2,
    })
    synthetic_folds, synthetic_ranks = build_group_folds(synthetic_group_counts, 5)
    synthetic_groups = [group for group, count in sorted(synthetic_group_counts.items()) for _ in range(count)]
    si, sj = np.triu_indices(len(synthetic_groups), k=1)
    sa = np.asarray([synthetic_folds[synthetic_groups[i]] for i in si], dtype=np.uint8)
    sb = np.asarray([synthetic_folds[synthetic_groups[j]] for j in sj], dtype=np.uint8)
    sra = np.asarray([synthetic_ranks[synthetic_groups[i]] for i in si], dtype=np.uint32)
    srb = np.asarray([synthetic_ranks[synthetic_groups[j]] for j in sj], dtype=np.uint32)
    owner_a = ((sra + srb) & 1) == 0
    owners = np.where(sa == sb, sa, np.where(owner_a, sa, sb)).astype(np.uint8)
    assert owners.size == len(synthetic_groups) * (len(synthetic_groups) - 1) // 2
    for fold in range(5):
        train_mask = (sa != fold) & (sb != fold)
        test_mask = owners == fold
        assert np.any(train_mask) and np.any(test_mask)
        assert not np.any(train_mask & test_mask)
        assert np.all((sa[test_mask] == fold) | (sb[test_mask] == fold))
    positive_mask = np.asarray([synthetic_groups[i] == synthetic_groups[j] for i, j in zip(si, sj)])
    assert np.all(owners[positive_mask] == sa[positive_mask])
    with tempfile.TemporaryDirectory(prefix="antidupl-feature-cv-smoke-") as temp_dir:
        synthetic_scores = np.where(positive_mask, 0.10, 0.90).astype(np.float32)
        _, synthetic_cv = write_metrics(
            positive_mask,
            {"Synthetic": synthetic_scores},
            sa,
            sb,
            owners,
            Path(temp_dir),
        )
        full_oof = next(
            row for row in synthetic_cv
            if row["validation_mode"] == "full_oof_group_holdout" and row["fold"] == "aggregate_oof"
        )
        strict_oof = next(
            row for row in synthetic_cv
            if row["validation_mode"] == "strict_both_groups_held_out" and row["fold"] == "aggregate_oof"
        )
        assert full_oof["test_pairs"] == len(synthetic_groups) * (len(synthetic_groups) - 1) // 2
        assert full_oof["test_positive_pairs"] == int(positive_mask.sum())
        assert full_oof["test_negative_pairs"] == int((~positive_mask).sum())
        assert strict_oof["test_pairs"] < full_oof["test_pairs"]

    # Exercise the complete batched scorer with a tiny synthetic two-image pair.
    orientations = np.stack([np.rot90(base, k) for k in range(4)] +
                            [np.fliplr(np.rot90(base, k)) for k in range(4)])
    gray64 = np.stack([np.repeat(np.repeat(item, 2, axis=0), 2, axis=1) for item in orientations])
    features = {
        "gray32": orientations.astype(np.float32),
        "gray64": gray64.astype(np.float32),
        "dct128": np.zeros((8, 256), dtype=np.float32),
        "edge32": np.stack([sobel_magnitude(item).reshape(-1) for item in orientations]),
        "hog": np.stack([hog_8x8x8(item) for item in orientations]),
        "dhash": np.asarray([dhash64(item) for item in orientations], dtype=np.uint64),
        "phash": np.asarray([phash64(item) for item in orientations], dtype=np.uint64),
        "pdq": np.zeros((8, 32), dtype=np.uint8),
        "pdq_quality": 90,
    }
    pair_scores, pair_orientations, pair_margins = score_pairs(
        [features, features], np.asarray([0]), np.asarray([1]), 8
    )
    assert all(abs(float(value[0])) < 1e-7 for value in pair_scores.values())
    assert all(int(value[0]) == 0 for value in pair_orientations.values())
    assert all(abs(float(value[0])) < 1e-7 for value in pair_margins.values() if np.isfinite(value[0]))
    log("PASS: feature research math, batched scoring and descriptor smoke tests.")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dataset-root", type=Path, help="Copydays folder containing raw/.")
    parser.add_argument("--manifest", type=Path, help="Copydays images.csv manifest.")
    parser.add_argument("--output-dir", type=Path, help="Numeric-only report output directory.")
    parser.add_argument("--native-operating-points", type=Path,
                        help="Native copydays_threshold_operating_points.csv for BlockSSIM comparison.")
    parser.add_argument("--chunk-size", type=int, default=128,
                        help="Pair chunk size; lower values reduce peak memory (default: 128).")
    parser.add_argument("--self-test", action="store_true", help="Run offline deterministic math checks.")
    args = parser.parse_args()
    if args.self_test:
        return self_test()
    missing = [name for name in ("dataset_root", "manifest", "output_dir") if getattr(args, name) is None]
    if missing:
        parser.error("required arguments missing: " + ", ".join("--" + name.replace("_", "-") for name in missing))
    if args.chunk_size < 8 or args.chunk_size > 1024:
        parser.error("--chunk-size must be between 8 and 1024.")
    try:
        result = analyse(args.dataset_root, args.manifest, args.output_dir,
                         args.native_operating_points, args.chunk_size)
    except Exception as exc:  # noqa: BLE001 - CLI must preserve actionable failure details.
        parser.exit(1, f"ERROR: {exc}\n")
    print("COPYDAYS FEATURE RESEARCH COMPLETE")
    for key, value in result.items():
        print(f"{key}={value}")
    print(f"WROTE {args.output_dir}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
