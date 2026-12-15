#!/usr/bin/env python3
"""Select the exact Copydays pair set used by the prior BlockSSIM audit."""
from __future__ import annotations
import argparse
import csv
import itertools
from collections import defaultdict
from pathlib import Path, PurePosixPath, PureWindowsPath

TRANSFORMS = {
    "0": "TURN_0", "1": "TURN_90", "2": "TURN_180", "3": "TURN_270",
    "4": "MIRROR_TURN_0", "5": "MIRROR_TURN_90",
    "6": "MIRROR_TURN_180", "7": "MIRROR_TURN_270", "-1": "UNCERTAIN",
}

def read_csv(path: Path) -> list[dict[str, str]]:
    with path.open("r", newline="", encoding="utf-8-sig") as stream:
        return list(csv.DictReader(stream))

def norm(value: str) -> str:
    value = value.replace("\\", "/")
    p = PurePosixPath(value)
    w = PureWindowsPath(value)
    if p.is_absolute() or w.is_absolute() or w.drive:
        raise RuntimeError(f"Expected relative path, got {value!r}")
    if any(part in ("", ".", "..") for part in p.parts):
        raise RuntimeError(f"Unsafe relative path: {value!r}")
    return p.as_posix()

def key(value: str) -> str:
    return norm(value).casefold()

def pair_key(a: str, b: str) -> tuple[str, str]:
    ka, kb = key(a), key(b)
    return (ka, kb) if ka <= kb else (kb, ka)

def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--manifest", type=Path, required=True)
    ap.add_argument("--pair-scores", type=Path, required=True)
    ap.add_argument("--operating-points", type=Path, required=True)
    ap.add_argument("--output", type=Path, required=True)
    args = ap.parse_args()

    manifest = read_csv(args.manifest)
    required = {"relative_path", "group_id", "split_type", "is_reference"}
    if not manifest or not required.issubset(manifest[0]):
        raise RuntimeError("Copydays manifest is missing required fields")

    images: dict[str, dict[str, str]] = {}
    refs: dict[str, str] = {}
    strong: dict[str, list[str]] = defaultdict(list)
    for row in manifest:
        rel = norm(row["relative_path"])
        k = key(rel)
        if k in images:
            raise RuntimeError(f"Duplicate manifest path: {rel}")
        row["relative_path"] = rel
        images[k] = row
        if row["is_reference"] == "1":
            if row["split_type"].lower() != "original":
                raise RuntimeError(f"Reference image is not in Original split: {rel}")
            if row["group_id"] in refs:
                raise RuntimeError(f"Multiple references for group {row['group_id']}")
            refs[row["group_id"]] = rel
        if row["split_type"].lower() == "strong":
            strong[row["group_id"]].append(rel)

    for group in strong:
        if group not in refs:
            raise RuntimeError(f"Strong group has no Original reference: {group}")

    points = read_csv(args.operating_points)
    max_f1 = next((r for r in points if r.get("algorithm") == "BlockSSIM"
                   and r.get("operating_point") == "maximum_f1"
                   and r.get("available") == "yes"), None)
    if max_f1 is None:
        raise RuntimeError("Missing BlockSSIM maximum_f1 operating point")
    max_f1_threshold = float(max_f1["threshold"])

    score_rows = [r for r in read_csv(args.pair_scores) if r.get("algorithm") == "BlockSSIM"]
    pairs: dict[tuple[str, str], dict[str, object]] = {}

    def add(a: str, b: str, label: str, native: dict[str, str] | None = None) -> None:
        a, b = norm(a), norm(b)
        if key(a) not in images or key(b) not in images or key(a) == key(b):
            raise RuntimeError(f"Pair path is missing or self-referential: {a}, {b}")
        ident = pair_key(a, b)
        if ident not in pairs:
            pairs[ident] = {"image_a": a, "image_b": b, "labels": set(), "native": None}
        item = pairs[ident]
        item["labels"].add(label)
        if native is not None:
            item["native"] = native

    candidate_count = 0
    native_positive_candidate_count = 0
    native_negative_candidate_count = 0
    false_positive_count = 0
    seen_native_pairs: set[tuple[str, str]] = set()
    for row in score_rows:
        a, b = norm(row["image_a"]), norm(row["image_b"])
        if key(a) not in images or key(b) not in images or key(a) == key(b):
            raise RuntimeError(f"Native score references an unknown or self pair: {a}, {b}")
        ia, ib = images[key(a)], images[key(b)]
        if row.get("group_a") != ia["group_id"] or row.get("group_b") != ib["group_id"]:
            raise RuntimeError(f"Group mismatch between score CSV and manifest: {a}, {b}")
        if row.get("split_a") != ia["split_type"] or row.get("split_b") != ib["split_type"]:
            raise RuntimeError(f"Split mismatch between score CSV and manifest: {a}, {b}")
        expected_truth = "positive" if ia["group_id"] == ib["group_id"] else "negative"
        if row.get("truth") != expected_truth:
            raise RuntimeError(f"Truth mismatch between score CSV and manifest: {a}, {b}")
        ident = pair_key(a, b)
        if ident in seen_native_pairs:
            raise RuntimeError(f"Duplicate Native BlockSSIM pair in source report: {a}, {b}")
        seen_native_pairs.add(ident)
        candidate_count += 1
        if row.get("truth") == "positive":
            native_positive_candidate_count += 1
        else:
            native_negative_candidate_count += 1
        add(a, b, "BlockSSIM_returned_at_scan50", row)
        score = float(row["threshold_score_estimate"])
        if row.get("truth") == "negative" and score <= max_f1_threshold + 1e-12:
            false_positive_count += 1
            add(a, b, "false_positive_at_maxF1", row)

    # Include every reference-to-Strong positive pair, not only the pairs
    # returned by the broad Native scan. This is the missing Original-Strong
    # population identified by the first 119-pair audit.
    original_strong_pairs = 0
    strong_strong_pairs = 0
    for group, paths in sorted(strong.items()):
        reference = refs[group]
        for strong_path in sorted(paths):
            original_strong_pairs += 1
            add(reference, strong_path, "OriginalStrong_ground_truth_positive")
        for a, b in itertools.combinations(sorted(paths), 2):
            strong_strong_pairs += 1
            add(a, b, "StrongStrong_ground_truth_positive")

    positive_pair_count = original_strong_pairs + strong_strong_pairs
    negative_pair_count = sum(
        1 for item in pairs.values()
        if images[key(str(item["image_a"]))]["group_id"] !=
           images[key(str(item["image_b"]))]["group_id"]
    )

    fields = [
        "pair_id", "image_a", "image_b", "group_a", "group_b", "split_a", "split_b",
        "truth", "pair_labels", "original_reference_a", "original_reference_b",
        "native_reported_difference", "native_threshold_score", "native_transform_enum",
        "native_transform_name", "native_candidate",
    ]
    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        for index, (_, item) in enumerate(sorted(pairs.items()), 1):
            a, b = str(item["image_a"]), str(item["image_b"])
            ia, ib = images[key(a)], images[key(b)]
            native = item["native"]
            enum = native.get("transform", "") if native else ""
            enum = str(int(float(enum))) if enum != "" else ""
            writer.writerow({
                "pair_id": f"P{index:04d}",
                "image_a": a,
                "image_b": b,
                "group_a": ia["group_id"],
                "group_b": ib["group_id"],
                "split_a": ia["split_type"],
                "split_b": ib["split_type"],
                "truth": "positive" if ia["group_id"] == ib["group_id"] else "negative",
                "pair_labels": ";".join(sorted(item["labels"])),
                "original_reference_a": refs.get(ia["group_id"], ""),
                "original_reference_b": refs.get(ib["group_id"], ""),
                "native_reported_difference": native.get("reported_difference", "") if native else "",
                "native_threshold_score": native.get("threshold_score_estimate", "") if native else "",
                "native_transform_enum": enum,
                "native_transform_name": TRANSFORMS.get(enum, "") if enum != "" else "",
                "native_candidate": "1" if native else "0",
            })

    print(f"manifest_images={len(manifest)}")
    print(f"native_blockssim_candidates={candidate_count}")
    print(f"native_blockssim_positive_candidates={native_positive_candidate_count}")
    print(f"native_blockssim_negative_candidates={native_negative_candidate_count}")
    print(f"false_positives_at_maxF1={false_positive_count}")
    print(f"originalstrong_positive_pairs={original_strong_pairs}")
    print(f"strongstrong_positive_pairs={strong_strong_pairs}")
    print(f"positive_pairs={positive_pair_count}")
    print(f"negative_pairs_from_native_scan={negative_pair_count}")
    print(f"false_positives_at_maxF1={false_positive_count}")
    print(f"diagnostic_pairs={len(pairs)}")
    print(f"expected_orientation_rows={len(pairs) * 8}")
    print(f"expected_region_scores={len(pairs) * 8 * 16}")
    print(f"max_f1_threshold={max_f1_threshold:.12f}")
    print(f"output={args.output}")
    if (len(manifest) != 386 or candidate_count != 36 or
            native_positive_candidate_count != 23 or native_negative_candidate_count != 13 or
            original_strong_pairs != 229 or strong_strong_pairs != 85 or
            positive_pair_count != 314 or negative_pair_count != 13 or
            false_positive_count != 12 or len(pairs) != 327):
        raise RuntimeError(
            "Selected pair set differs from the verified Copydays Original+Strong "
            "baseline (386 images / 229 Original-Strong / 85 Strong-Strong / "
            "36 Native candidates / 327 unique pairs)."
        )
    return 0

if __name__ == "__main__":
    raise SystemExit(main())
