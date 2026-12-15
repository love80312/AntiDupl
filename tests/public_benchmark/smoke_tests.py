#!/usr/bin/env python3
"""Offline smoke tests for the public-dataset preparation and reporting tools."""
from __future__ import annotations

import csv
import importlib.util
import subprocess
import sys
import tarfile
import tempfile
from pathlib import Path

SCRIPT_DIR = Path(__file__).resolve().parent
PREPARE_PATH = SCRIPT_DIR / "prepare_public_benchmarks.py"
ANALYZE_PATH = SCRIPT_DIR / "analyze_tid2013_quality.py"
ANALYZE_COPYDAYS_SWEEP_PATH = SCRIPT_DIR / "analyze_copydays_threshold_sweep.py"
WORKFLOW_PATH = SCRIPT_DIR.parents[1] / ".github" / "workflows" / "A_PublicDatasetBenchmark.yml"
COPYDAYS_CPP_PATH = SCRIPT_DIR / "native_copydays_benchmark.cpp"


def load_module(path: Path, module_name: str):
    spec = importlib.util.spec_from_file_location(module_name, path)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Could not load test module: {path}")
    module = importlib.util.module_from_spec(spec)
    sys.modules[module_name] = module
    spec.loader.exec_module(module)
    return module


def write_csv(path: Path, fields: list[str], rows: list[dict[str, object]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=fields)
        writer.writeheader()
        writer.writerows(rows)


def test_workflow_build_lookup() -> None:
    workflow = WORKFLOW_PATH.read_text(encoding="utf-8-sig")
    required = (
        "/actions/runs?head_sha=$env:GITHUB_SHA&per_page=100",
        '$_.path -eq ".github/workflows/A_CI.yml"',
        '$_.head_sha -eq $env:GITHUB_SHA',
        '$_.status -eq "completed"',
        '$_.conclusion -eq "success"',
        "$maxWaitMinutes = 45",
        "$pollIntervalSeconds = 15",
        "Start-Sleep -Seconds $pollIntervalSeconds",
        "while ((Get-Date) -lt $deadline)",
        'Where-Object { $_.status -ne "completed" }',
        "Timed out after $maxWaitMinutes minutes waiting for a successful A_CI.yml WinForms build",
        "actions: read",
    )
    missing = [fragment for fragment in required if fragment not in workflow]
    assert not missing, f"Public benchmark workflow build wait is missing required checks: {missing}"
    assert "/actions/workflows/A_CI.yml/runs?head_sha=" not in workflow, (
        "The previous filename-scoped workflow query must not return."
    )
    print("PASS exact-commit WinForms build lookup waits for queued/in-progress A_CI.yml runs")


def test_copydays_cpp_header_dependencies() -> None:
    source = COPYDAYS_CPP_PATH.read_text(encoding="utf-8-sig")
    assert "#include <array>" in source, (
        "Copydays native benchmark uses std::array and must include <array> directly."
    )
    assert "const std::array<AlgorithmCase, 5> algorithms" in source, (
        "The five-algorithm benchmark table was not found in the Copydays native source."
    )
    assert "double baselineThreshold;" in source and "double scanThreshold;" in source, (
        "Copydays scan and legacy operating thresholds must be separate."
    )
    assert "candidate_pair_scores_csv" in source or "candidatePairScoresPath" in source, (
        "Copydays native benchmark must emit broad-scan candidate scores."
    )
    assert "Require(argc == 7" in source, "Copydays executable must accept the third candidate-score output path."
    assert "{ AD_COMPARING_SQUARED_SUM, 1.0, 15.0" in source, (
        "SquaredSum broad scan must not exceed its 15-point option normalization boundary."
    )
    for algorithm in ("SSIM", "LOCAL_COLOR", "BLOCK_SSIM", "HYBRID"):
        assert f"AD_COMPARING_{algorithm}," in source and ", 50.0," in source, (
            f"{algorithm} broad scan must use the configured 50-point maximum."
        )
    assert "result.difference > test.baselineThreshold + 0.000001" in source, (
        "Legacy regression metrics must be filtered at their existing per-algorithm baseline thresholds."
    )
    assert "std::setprecision(17) << result.difference" in source, (
        "Broad-scan score CSV should retain enough precision for round-trip parsing."
    )
    assert "searched_images,compared_images,scan_threshold,scan_pairs" in source, (
        "Legacy summary must identify the broad scan threshold and candidate count."
    )
    print("PASS Copydays native source separates baseline and broad-scan thresholds")


def test_copydays_cpp_crlf_handling() -> None:
    source = COPYDAYS_CPP_PATH.read_text(encoding="utf-8-sig")
    helper = "void StripTrailingCarriageReturn(std::string& line)"
    assert helper in source, "Copydays CSV parser must normalize CRLF line endings."
    helper_start = source.index(helper)
    helper_end = source.index("    }", helper_start)
    helper_body = source[helper_start:helper_end]
    assert "line.back() == '\\r'" in helper_body, (
        "The CSV line-ending helper must detect a trailing carriage return."
    )
    assert "line.pop_back();" in helper_body, (
        "The CSV line-ending helper must remove the trailing carriage return."
    )

    manifest_start = source.index("ReadCopydaysManifest(")
    manifest_end = source.index("std::wstring NormalizePath", manifest_start)
    manifest_body = source[manifest_start:manifest_end]
    header_read = manifest_body.index("std::getline(input, line)")
    header_trim = manifest_body.index("StripTrailingCarriageReturn(line);", header_read)
    header_parse = manifest_body.index("ParseCsvRecord(line)", header_read)
    assert header_read < header_trim < header_parse, (
        "The Copydays header must be CRLF-normalized before CSV field validation."
    )
    assert manifest_body.count("StripTrailingCarriageReturn(line);") >= 2, (
        "Both the CSV header and data rows must use the same line-ending normalization."
    )
    print("PASS Copydays native CSV parser strips CRLF from header and data rows")


def test_tid2013_native_executable_output_switch() -> None:
    workflow = WORKFLOW_PATH.read_text(encoding="utf-8-sig")
    marker = "      - name: Compile and run Native TID2013 quality measurements"
    start = workflow.index(marker)
    end = workflow.index("      - name: Analyze TID2013 MOS correlations", start)
    block = workflow[start:end]
    required = " /Fe:\"' + $exe + '\""
    assert required in block, (
        "TID2013 native compilation must use cl.exe /Fe to name the executable output."
    )
    assert " /OUT:\"' + $exe + '\"" not in block, (
        "TID2013 cl.exe command must not pass linker-only /OUT before /link."
    )
    print("PASS TID2013 native compiler uses /Fe for executable output")


def test_safe_archive_extraction(prepare) -> None:
    with tempfile.TemporaryDirectory(prefix="antidupl-tar-safe-") as temp:
        root = Path(temp)
        good = root / "good.tar.gz"
        with tarfile.open(good, "w:gz") as archive:
            payload = root / "source.bin"
            payload.write_bytes(b"dataset")
            archive.add(payload, arcname="nested/source.bin")
        output = root / "out"
        extracted = prepare.safe_extract_tar(good, output)
        assert extracted == 1
        assert (output / "nested/source.bin").read_bytes() == b"dataset"

        bad = root / "bad.tar.gz"
        with tarfile.open(bad, "w:gz") as archive:
            payload = root / "escape.txt"
            payload.write_text("no", encoding="utf-8")
            archive.add(payload, arcname="../escape.txt")
        try:
            prepare.safe_extract_tar(bad, root / "bad-out")
        except RuntimeError as exc:
            assert "Unsafe archive member path" in str(exc)
        else:
            raise AssertionError("Path-traversal archive member was not rejected")
    print("PASS safe archive extraction and path-traversal rejection")


def test_copydays_manifest(prepare) -> None:
    with tempfile.TemporaryDirectory(prefix="antidupl-copydays-smoke-") as temp:
        root = Path(temp)
        for split in ("original", "strong"):
            (root / "Copydays" / "raw" / split).mkdir(parents=True)
        files = {
            "original": ["200000.jpg", "200100.jpg"],
            "strong": ["200001.jpg", "200002.jpg", "200101.jpg"],
        }
        for split, names in files.items():
            for name in names:
                (root / "Copydays" / "raw" / split / name).write_bytes(b"fake-image")
        count = prepare.prepare_copydays(root, include_jpeg=False, download=False)
        assert count == 5
        manifest = list(csv.DictReader((root / "Copydays" / "images.csv").open(encoding="utf-8-sig")))
        assert len(manifest) == 5
        assert sum(row["is_reference"] == "1" for row in manifest) == 2
        assert {row["group_id"] for row in manifest} == {"2000", "2001"}
        info = (root / "Copydays" / "DATASET_INFO.txt").read_text(encoding="utf-8")
        assert "Expected same-source positive pairs: 4" in info
        assert (root / "Copydays" / "SHA256SUMS.txt").is_file()
    print("PASS Copydays grouping, references, pair ground truth and checksums")


def test_tid2013_and_spearman(prepare, analyze) -> None:
    with tempfile.TemporaryDirectory(prefix="antidupl-tid2013-smoke-") as temp:
        root = Path(temp)
        source = root / "TID2013" / "extracted"
        references = source / "reference_images"
        distorted = source / "distorted_images"
        references.mkdir(parents=True)
        distorted.mkdir(parents=True)

        for reference_index in range(1, 26):
            (references / f"i{reference_index:02}.bmp").write_bytes(b"BM")

        mos_path = source / "mos_with_names.txt"
        with mos_path.open("w", encoding="utf-8") as stream:
            for reference_index in range(1, 26):
                for distortion_id in range(1, 25):
                    for level in range(1, 6):
                        filename = f"i{reference_index:02}_{distortion_id:02}_{level}.bmp"
                        (distorted / filename).write_bytes(b"BM")
                        mos = 9.0 - distortion_id / 24.0 - level / 10.0 - reference_index / 100.0
                        # The official text layout is MOS first, then image filename.
                        stream.write(f"{mos:.4f} {filename}\n")

        count = prepare.prepare_tid2013(root, source)
        assert count == 3025
        dataset = root / "TID2013_AntiDupl"
        manifest = list(csv.DictReader((dataset / "manifest.csv").open(encoding="utf-8-sig")))
        mos_rows = list(csv.DictReader((dataset / "tid2013_mos.csv").open(encoding="utf-8-sig")))
        assert len(manifest) == 3025
        assert len(mos_rows) == 3000
        assert mos_rows[0]["filename"] == "i01_01_1.bmp"
        assert all(row["blur_truth"] == "observe" for row in manifest)
        assert all(row["blockiness_truth"] == "observe" for row in manifest)
        assert all((dataset / row["filename"]).is_file() for row in manifest)
        assert (dataset / "SHA256SUMS.txt").is_file()

        measurement_rows = []
        for row in manifest:
            # Include all 25 references as well as the 3,000 distorted images,
            # matching the native measurement executable's output cardinality.
            base = {
                "case_id": row["case_id"],
                "decode_status": "0",
                "blur_score": "1.0",
                "blockiness_score": "2.0",
            }
            measurement_rows.append(base)
        mos_by_case = {row["case_id"]: float(row["mos"]) for row in mos_rows}
        for row in measurement_rows:
            if row["case_id"] in mos_by_case:
                score = mos_by_case[row["case_id"]]
                row["blur_score"] = f"{9.0 - score:.6f}"
                row["blockiness_score"] = f"{score * 2.0:.6f}"

        measurements_path = root / "native-measurements.csv"
        write_csv(measurements_path,
            ["case_id", "decode_status", "blur_score", "blockiness_score"], measurement_rows)
        report_dir = root / "reports"
        result = subprocess.run([
            sys.executable, str(ANALYZE_PATH),
            "--measurements", str(measurements_path),
            "--mos", str(dataset / "tid2013_mos.csv"),
            "--output-dir", str(report_dir),
        ], capture_output=True, text=True, check=False)
        if result.returncode != 0:
            raise RuntimeError(f"TID2013 analyzer smoke test failed:\n{result.stdout}\n{result.stderr}")
        joined = list(csv.DictReader((report_dir / "tid2013_joined_measurements.csv").open(encoding="utf-8-sig")))
        summary = list(csv.DictReader((report_dir / "tid2013_spearman_summary.csv").open(encoding="utf-8-sig")))
        assert len(joined) == 3000
        all_row = next(row for row in summary if row["subset"] == "ALL_DISTORTIONS")
        assert all_row["spearman_blur_vs_mos"] == "-1.000000"
        assert all_row["spearman_blockiness_vs_mos"] == "1.000000"
        assert len(summary) == 1 + 24 * 6
    print("PASS TID2013 naming, 3,000 MOS joins, observe labels and Spearman report")


def test_copydays_threshold_sweep(workflow: str, analyze_sweep) -> None:
    required_workflow = (
        '$candidatePairs = Join-Path $env:PUBLIC_BENCHMARK_REPORT_ROOT "copydays_threshold_candidate_pairs.csv"',
        "+ $candidatePairs +",
        "Analyze Copydays threshold sweep (diagnostic only)",
        "analyze_copydays_threshold_sweep.py",
        '--candidate-pairs (Join-Path $env:PUBLIC_BENCHMARK_REPORT_ROOT "copydays_threshold_candidate_pairs.csv")',
    )
    missing = [value for value in required_workflow if value not in workflow]
    assert not missing, f"Copydays threshold-sweep workflow wiring is incomplete: {missing}"

    with tempfile.TemporaryDirectory(prefix="antidupl-copydays-sweep-smoke-") as temp:
        root = Path(temp)
        manifest_path = root / "Copydays_images.csv"
        manifest_rows = [
            {"image_id": "orig_a", "relative_path": "raw/original/a1.jpg", "group_id": "A001", "split_type": "original"},
            {"image_id": "strong_a", "relative_path": "raw/strong/a2.jpg", "group_id": "A001", "split_type": "strong"},
            {"image_id": "orig_b", "relative_path": "raw/original/b1.jpg", "group_id": "B001", "split_type": "original"},
        ]
        write_csv(manifest_path,
            ["image_id", "relative_path", "group_id", "split_type"], manifest_rows)

        candidate_path = root / "copydays_threshold_candidate_pairs.csv"
        candidate_fields = [
            "algorithm", "scan_threshold", "image_a", "image_b", "group_a", "group_b",
            "split_a", "split_b", "truth", "difference", "transform",
        ]
        algorithm_maxima = {
            "SquaredSum": 15.0, "SSIM": 50.0, "LocalColor": 50.0,
            "BlockSSIM": 50.0, "Hybrid": 50.0,
        }
        pair_fixtures = [
            ("raw/original/a1.jpg", "raw/strong/a2.jpg", "A001", "A001", "original", "strong", "positive", 0.100001),
            ("raw/original/a1.jpg", "raw/original/b1.jpg", "A001", "B001", "original", "original", "negative", 0.200001),
            ("raw/strong/a2.jpg", "raw/original/b1.jpg", "A001", "B001", "strong", "original", "negative", 0.500001),
        ]
        candidate_rows = []
        for algorithm, scan_threshold in algorithm_maxima.items():
            for index, pair in enumerate(pair_fixtures):
                (image_a, image_b, group_a, group_b, split_a, split_b, truth, difference) = pair
                candidate_rows.append({
                    "algorithm": algorithm,
                    "scan_threshold": str(scan_threshold),
                    "image_a": image_a,
                    "image_b": image_b,
                    "group_a": group_a,
                    "group_b": group_b,
                    "split_a": split_a,
                    "split_b": split_b,
                    "truth": truth,
                    "difference": f"{difference:.6f}",
                    "transform": str(index),
                })
        write_csv(candidate_path, candidate_fields, candidate_rows)

        report_dir = root / "reports"
        counts = analyze_sweep.analyze(manifest_path, candidate_path, report_dir)
        assert counts["images"] == 3
        assert counts["positive_pairs"] == 1
        assert counts["negative_pairs"] == 2
        assert counts["candidate_rows"] == 15
        assert counts["unmatched_positive_rows"] == 0

        curve_path = report_dir / "copydays_threshold_sweep.csv"
        curve = list(csv.DictReader(curve_path.open(encoding="utf-8-sig")))
        row = next(row for row in curve if row["algorithm"] == "SSIM" and abs(float(row["threshold"]) - 0.1) < 1e-9)
        assert row["true_positive"] == "1" and row["false_positive"] == "0"
        assert row["false_negative"] == "0" and row["true_negative"] == "2"
        assert abs(float(row["precision"]) - 1.0) < 1e-12
        assert abs(float(row["recall"]) - 1.0) < 1e-12

        scan_info = list(csv.DictReader((report_dir / "copydays_threshold_scan_info.csv").open(encoding="utf-8-sig")))
        assert len(scan_info) == 5
        assert all(row["candidate_pairs_returned"] == "3" for row in scan_info)
        assert all(row["positive_pairs_not_returned"] == "0" for row in scan_info)
        split = list(csv.DictReader((report_dir / "copydays_threshold_split_breakdown.csv").open(encoding="utf-8-sig")))
        assert any(row["pair_scope"] == "original__strong" and row["true_positive"] == "1" for row in split)
        assert any(row["pair_scope"] == "ALL" and row["true_positive"] == "1" for row in split)

        expected_files = (
            "copydays_threshold_sweep.csv",
            "copydays_threshold_pair_scores.csv",
            "copydays_threshold_operating_points.csv",
            "copydays_threshold_split_breakdown.csv",
            "copydays_threshold_unmatched_positives.csv",
            "copydays_threshold_scan_info.csv",
            "copydays_threshold_analysis.txt",
        )
        assert all((report_dir / name).is_file() for name in expected_files)

        # A header-only candidate file is valid and must not be mistaken for a
        # truncated run. It should report zero predictions and retain all
        # positive pairs as not returned at the scan maximum.
        empty_candidate_path = root / "copydays_no_candidates.csv"
        write_csv(empty_candidate_path, candidate_fields, [])
        empty_report_dir = root / "empty-reports"
        empty_counts = analyze_sweep.analyze(manifest_path, empty_candidate_path, empty_report_dir)
        assert empty_counts["candidate_rows"] == 0
        assert empty_counts["unmatched_positive_rows"] == 5
        empty_info = list(csv.DictReader((empty_report_dir / "copydays_threshold_scan_info.csv").open(encoding="utf-8-sig")))
        assert all(row["candidate_pairs_returned"] == "0" for row in empty_info)
    print("PASS Copydays threshold sweep metrics, empty scans, split breakdown and report outputs")


def main() -> int:
    test_workflow_build_lookup()
    test_copydays_cpp_header_dependencies()
    test_copydays_cpp_crlf_handling()
    test_tid2013_native_executable_output_switch()
    prepare = load_module(PREPARE_PATH, "antidupl_prepare_public_benchmarks")
    analyze = load_module(ANALYZE_PATH, "antidupl_analyze_tid2013_quality")
    analyze_sweep = load_module(ANALYZE_COPYDAYS_SWEEP_PATH, "antidupl_analyze_copydays_threshold_sweep")
    workflow = WORKFLOW_PATH.read_text(encoding="utf-8-sig")
    test_copydays_threshold_sweep(workflow, analyze_sweep)
    test_safe_archive_extraction(prepare)
    test_copydays_manifest(prepare)
    test_tid2013_and_spearman(prepare, analyze)
    print("ALL PUBLIC DATASET BENCHMARK SMOKE TESTS PASSED")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
