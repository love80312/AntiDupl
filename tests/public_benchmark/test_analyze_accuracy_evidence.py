#!/usr/bin/env python3
"""Unit tests for analyze_accuracy_evidence.py (standard library only)."""
from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import analyze_accuracy_evidence as evidence  # noqa: E402


class AccuracyEvidenceTests(unittest.TestCase):
    def test_wilson_interval_is_bounded_and_empty_is_none(self):
        low, high = evidence.wilson(8, 14)
        self.assertLessEqual(low, 8 / 14)
        self.assertGreaterEqual(high, 8 / 14)
        self.assertEqual(evidence.wilson(0, 0), (None, None))

    def test_confusion_matrix_uses_strict_greater_than_threshold(self):
        rows = [
            {"truth": "positive", "score": "4.0"},
            {"truth": "positive", "score": "4.1"},
            {"truth": "negative", "score": "3.9"},
            {"truth": "negative", "score": "4.1"},
            {"truth": "observe", "score": "100"},
        ]
        result = evidence.metric(rows, "truth", "score", 4.0)
        self.assertEqual((result["tp"], result["fp"], result["tn"], result["fn"]), (1, 1, 1, 1))
        self.assertEqual(result["positive_n"], 2)
        self.assertEqual(result["negative_n"], 2)

    def test_merge_joins_by_case_id_and_skips_invalid_container(self):
        measurements = [
            {"case_id": "a", "container_truth": "valid", "blur_truth": "positive"},
            {"case_id": "b", "container_truth": "invalid", "blur_truth": "positive"},
        ]
        diagnostics = [
            {"case_id": "a", "spatial_blur_strongest_tile_score": "2.5"},
            {"case_id": "b", "spatial_blur_strongest_tile_score": "9.5"},
        ]
        merged = evidence.merge_quality(measurements, diagnostics)
        self.assertEqual(len(merged), 1)
        self.assertEqual(merged[0]["case_id"], "a")
        self.assertEqual(merged[0]["spatial_blur_strongest_tile_score"], "2.5")

    def test_duplicate_case_ids_are_rejected(self):
        with self.assertRaisesRegex(ValueError, "Empty or duplicate"):
            evidence.merge_quality([
                {"case_id": "a", "container_truth": "valid"},
                {"case_id": "a", "container_truth": "valid"},
            ], None)


if __name__ == "__main__":
    unittest.main(verbosity=2)
