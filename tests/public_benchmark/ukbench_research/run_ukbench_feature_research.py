#!/usr/bin/env python3
"""Run the shared feature-research implementation against the UKBench sample.

The shared Copydays research script deliberately validates the published
Copydays population (386 images / 314 positive / 73,991 negative pairs).
This adapter creates a temporary copy with only that dataset-specific guard
changed to the selected UKBench population. Feature extraction, feature
descriptors, scoring, eight-orientation selection, fold assignment,
cross-validation and threshold calculations are not changed. The checked-out
shared source file is never modified.
"""
from __future__ import annotations

import argparse
import subprocess
import sys
import tempfile
from pathlib import Path

UKBENCH_IMAGE_COUNT = 432
UKBENCH_POSITIVE_PAIRS = 1728
UKBENCH_NEGATIVE_PAIRS = 91368

ORIGINAL_GUARD = """    if len(records) != 386 or positive_pairs != 314 or negative_pairs != 73991:
        raise RuntimeError(
            "Unexpected Copydays Original+Strong population. Expected 386 images, 314 positive and "
            f"73,991 negative pairs; received images={len(records)}, positive={positive_pairs}, "
            f"negative={negative_pairs}. Do not compare this run with the fixed Native baseline."
        )
"""

ORIGINAL_PAIR_COMMENT = """        # appears in both training and test. This retains the full 74,305-pair
        # prevalence while testing on at least one unseen source group.
"""

REPLACEMENT_PAIR_COMMENT = """        # appears in both training and test. This retains the complete pair
        # prevalence while testing on at least one unseen source group.
"""

ORIGINAL_REPORT_LINE = (
    '"All 74,305 unordered pairs are included. The feature methods are independent '
    'Python research implementations, not AntiDupl production scores.",'
)
REPLACEMENT_REPORT_LINE = (
    'f"All {total_pairs:,} unordered pairs are included. The feature methods are independent '
    'Python research implementations, not AntiDupl production scores.",'
)


def make_replacement_guard(image_count: int, positive_pairs: int, negative_pairs: int) -> str:
    """Build the dataset population guard for the requested sample size."""
    if image_count < 2 or positive_pairs < 0 or negative_pairs < 0:
        raise ValueError("Expected population counts must be non-negative and contain at least two images.")
    expected_total = image_count * (image_count - 1) // 2
    if positive_pairs + negative_pairs != expected_total:
        raise ValueError(
            "Expected positive and negative pair counts must sum to image_count*(image_count-1)/2."
        )
    return f'''    if len(records) != {image_count} or positive_pairs != {positive_pairs} or negative_pairs != {negative_pairs}:
        raise RuntimeError(
            "Unexpected UKBench transformed-sample population. Expected {image_count} images, "
            "{positive_pairs:,} positive and {negative_pairs:,} negative pairs; received "
            f"images={{len(records)}}, positive={{positive_pairs}}, negative={{negative_pairs}}. "
            "Do not compare this run with the Native baseline."
        )
'''


REPLACEMENT_GUARD = make_replacement_guard(
    UKBENCH_IMAGE_COUNT, UKBENCH_POSITIVE_PAIRS, UKBENCH_NEGATIVE_PAIRS
)


def make_ukbench_source(
    source: str,
    *,
    expected_image_count: int = UKBENCH_IMAGE_COUNT,
    expected_positive_pairs: int = UKBENCH_POSITIVE_PAIRS,
    expected_negative_pairs: int = UKBENCH_NEGATIVE_PAIRS,
) -> str:
    """Adapt the exact shared source and fail closed if its expected text drifted."""
    replacement_guard = make_replacement_guard(
        expected_image_count, expected_positive_pairs, expected_negative_pairs
    )
    expected = {
        "population guard": (ORIGINAL_GUARD, 1),
        "pair-count comment": (ORIGINAL_PAIR_COMMENT, 1),
        "report pair-count line": (ORIGINAL_REPORT_LINE, 1),
    }
    for label, (needle, count) in expected.items():
        actual = source.count(needle)
        if actual != count:
            raise RuntimeError(
                f"Expected exactly {count} occurrence of the {label}; found {actual}. "
                "The checked-out feature script may have changed; refusing to patch it."
            )

    patched = source.replace(ORIGINAL_GUARD, replacement_guard, 1)
    patched = patched.replace(ORIGINAL_PAIR_COMMENT, REPLACEMENT_PAIR_COMMENT, 1)
    patched = patched.replace(ORIGINAL_REPORT_LINE, REPLACEMENT_REPORT_LINE, 1)

    # Rename dataset-specific report prose without changing stable CSV filenames.
    patched = patched.replace("Copydays", "UKBench").replace("COPYDAYS", "UKBENCH")
    # This sentence is about external Copydays/SSCD literature, not the active dataset.
    patched = patched.replace(
        "reported by UKBench/SSCD papers",
        "reported by Copydays/SSCD papers",
    )
    patched = patched.replace(
        "UKBench folder containing raw/.",
        "UKBench folder containing images/.",
    )
    patched = patched.replace(
        "UKBench Original + Strong images.",
        "UKBench transformed-sample images.",
    )
    patched = patched.replace(
        "Workflow deletes downloaded UKBench image files before upload.",
        "Workflow deletes downloaded source images and generated UKBench images before upload.",
    )

    if ORIGINAL_GUARD in patched or ORIGINAL_REPORT_LINE in patched or ORIGINAL_PAIR_COMMENT in patched:
        raise RuntimeError("A Copydays-only population literal remains after UKBench adaptation.")
    if replacement_guard not in patched or REPLACEMENT_REPORT_LINE not in patched:
        raise RuntimeError("The UKBench population guard/report replacement was not preserved.")
    return patched


def self_test() -> int:
    fixture = (
        "# Copydays feature research fixture\n"
        + ORIGINAL_GUARD
        + ORIGINAL_PAIR_COMMENT
        + ORIGINAL_REPORT_LINE + "\n"
        + '"README_Copydays_Feature_Research.txt"\n'
        + '"average_precision is pairwise AP; mAP reported by Copydays/SSCD papers."\n'
    )
    patched = make_ukbench_source(fixture)
    assert patched.count(REPLACEMENT_GUARD) == 1
    assert patched.count(REPLACEMENT_PAIR_COMMENT) == 1
    assert patched.count(REPLACEMENT_REPORT_LINE) == 1
    assert "len(records) != 432" in patched
    assert "positive_pairs != 1728" in patched
    assert "negative_pairs != 91368" in patched
    assert REPLACEMENT_REPORT_LINE in patched
    assert "README_UKBench_Feature_Research.txt" in patched
    assert "reported by Copydays/SSCD papers" in patched
    assert ORIGINAL_GUARD not in patched

    # The same adapter must support a small end-to-end fixture without changing
    # the production UKBench population defaults.
    small_guard = make_replacement_guard(45, 180, 810)
    small = make_ukbench_source(
        fixture,
        expected_image_count=45,
        expected_positive_pairs=180,
        expected_negative_pairs=810,
    )
    assert small_guard in small
    assert "len(records) != 45" in small
    assert "positive_pairs != 180" in small
    assert "negative_pairs != 810" in small
    compile("def _guard(records, positive_pairs, negative_pairs):\n" + REPLACEMENT_GUARD,
            "<ukbench-default-guard>", "exec")
    compile("def _guard(records, positive_pairs, negative_pairs):\n" + small_guard,
            "<ukbench-small-guard>", "exec")

    # Any unexpected source drift or inconsistent fixture population must fail closed.
    try:
        make_ukbench_source(fixture.replace("386", "387", 1))
    except RuntimeError:
        pass
    else:
        raise AssertionError("Adapter must reject changed source guard text.")
    try:
        make_replacement_guard(45, 180, 811)
    except ValueError:
        pass
    else:
        raise AssertionError("Adapter must reject inconsistent population counts.")

    print("PASS: UKBench adapter population replacement, source-drift guard and small-fixture counts.")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-script", type=Path)
    parser.add_argument("--dataset-root", type=Path)
    parser.add_argument("--manifest", type=Path)
    parser.add_argument("--output-dir", type=Path)
    parser.add_argument("--native-operating-points", type=Path)
    parser.add_argument("--chunk-size", type=int, default=64)
    parser.add_argument("--self-test", action="store_true")
    parser.add_argument("--expected-image-count", type=int, default=UKBENCH_IMAGE_COUNT, help=argparse.SUPPRESS)
    parser.add_argument("--expected-positive-pairs", type=int, default=UKBENCH_POSITIVE_PAIRS, help=argparse.SUPPRESS)
    parser.add_argument("--expected-negative-pairs", type=int, default=UKBENCH_NEGATIVE_PAIRS, help=argparse.SUPPRESS)
    args = parser.parse_args()

    if args.self_test:
        return self_test()

    required = (
        "source_script",
        "dataset_root",
        "manifest",
        "output_dir",
        "native_operating_points",
    )
    missing = [name for name in required if getattr(args, name) is None]
    if missing:
        parser.error(
            "required arguments missing: "
            + ", ".join("--" + name.replace("_", "-") for name in missing)
        )
    if not 8 <= args.chunk_size <= 1024:
        parser.error("--chunk-size must be between 8 and 1024.")

    for name in required:
        value = getattr(args, name)
        if name == "source_script":
            if not value.is_file():
                parser.error(f"--source-script does not exist: {value}")
        elif not value.exists():
            parser.error(f"--{name.replace('_', '-')} does not exist: {value}")

    try:
        original_source = args.source_script.read_text(encoding="utf-8")
        adapted_source = make_ukbench_source(
            original_source,
            expected_image_count=args.expected_image_count,
            expected_positive_pairs=args.expected_positive_pairs,
            expected_negative_pairs=args.expected_negative_pairs,
        )
        compile(adapted_source, str(args.source_script), "exec")
        with tempfile.TemporaryDirectory(prefix="antidupl-ukbench-feature-") as temp_dir:
            runtime_script = Path(temp_dir) / "ukbench_feature_research_runtime.py"
            runtime_script.write_text(adapted_source, encoding="utf-8", newline="\n")
            command = [
                sys.executable,
                str(runtime_script),
                "--dataset-root", str(args.dataset_root),
                "--manifest", str(args.manifest),
                "--output-dir", str(args.output_dir),
                "--native-operating-points", str(args.native_operating_points),
                "--chunk-size", str(args.chunk_size),
            ]
            print(
                "UKBench adapter: running the shared feature scorer with its "
                f"{args.expected_image_count:,} / {args.expected_positive_pairs:,} / "
                f"{args.expected_negative_pairs:,} population guard.",
                flush=True,
            )
            result = subprocess.run(command, check=False)
            return int(result.returncode)
    except Exception as exc:  # noqa: BLE001 - preserve the exact adaptation failure.
        print(f"UKBENCH FEATURE ADAPTER FAILED: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
