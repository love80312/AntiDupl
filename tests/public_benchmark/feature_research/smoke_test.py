#!/usr/bin/env python3
"""Offline contract tests for the isolated Copydays feature-research harness."""
from __future__ import annotations

import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import copydays_feature_research as research  # noqa: E402


def main() -> int:
    research.self_test()

    import pdqhash  # type: ignore[import-not-found]

    # Validate the exact third-party API contract used by the full benchmark.
    yy, xx = np.mgrid[0:96, 0:96]
    rgb = np.zeros((96, 96, 3), dtype=np.uint8)
    rgb[..., 0] = (xx * 3) % 256
    rgb[..., 1] = (yy * 2) % 256
    rgb[..., 2] = ((xx + yy) * 2) % 256
    raw_hashes, quality = pdqhash.compute_dihedral(rgb, resample=True)
    if len(raw_hashes) != 8:
        raise RuntimeError(f"pdqhash.compute_dihedral returned {len(raw_hashes)} variants instead of 8.")
    packed = np.stack([research.pack_pdq_hash(item) for item in raw_hashes])
    if packed.shape != (8, 32):
        raise RuntimeError(f"PDQ packing produced shape {packed.shape}; expected (8, 32).")
    q = int(np.asarray(quality).reshape(-1)[0])
    if not 0 <= q <= 100:
        raise RuntimeError(f"PDQ quality out of range: {q}.")

    pdq_module = research.load_pdq_module()
    tmp = HERE / "_smoke_input.png"
    try:
        Image.fromarray(rgb).save(tmp)
        features = research.extract_image_descriptors(tmp, pdq_module)
        expected = {
            "gray32": (8, 32, 32), "gray64": (8, 64, 64), "dct128": (8, 256),
            "edge32": (8, 1024), "hog": (8, 512), "dhash": (8,), "phash": (8,), "pdq": (8, 32),
        }
        for key, shape in expected.items():
            actual = np.asarray(features[key]).shape
            if actual != shape:
                raise RuntimeError(f"Feature {key} has shape {actual}; expected {shape}.")
    finally:
        tmp.unlink(missing_ok=True)

    print(f"PASS: PDQ package {getattr(pdqhash, '__version__', 'version metadata unavailable')} API and all descriptor shapes.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
