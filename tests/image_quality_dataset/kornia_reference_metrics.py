#!/usr/bin/env python3
"""Optional CPU-only Kornia reference metrics for the image-quality dataset.

This is an independent diagnostic report, not AntiDupl's production detector
and not a CI pass/fail threshold. Large images are downsampled before metrics.
Kornia 0.9.2 currently declares Python 3.11-3.13 support; use a supported
Python environment for this optional tool, not the user's Python 3.14 install.
"""
from __future__ import annotations

import argparse
import csv
import sys
from pathlib import Path

from PIL import Image, ImageOps, UnidentifiedImageError

COLUMNS = [
    "case_id", "category", "filename", "format", "transformation", "status",
    "width", "height", "psnr_db", "ssim_mean", "sobel_mean",
    "laplacian_abs_mean", "candidate_edge_ratio", "candidate_laplacian_ratio",
    "kornia_version", "torch_version", "note",
]


def load_rgb(path: Path, max_side: int) -> tuple[Image.Image, tuple[str, ...]]:
    with Image.open(path) as source:
        source.load()
        bands = source.getbands()
        image = ImageOps.exif_transpose(source).convert("RGB")
    if image.width <= 0 or image.height <= 0:
        raise ValueError("invalid decoded dimensions")
    if max(image.size) > max_side:
        scale = max_side / max(image.size)
        size = (max(1, round(image.width * scale)), max(1, round(image.height * scale)))
        image = image.resize(size, Image.Resampling.LANCZOS)
    return image, bands


def tensor_from_rgb(image: Image.Image, torch):
    import numpy as np
    array = np.asarray(image, dtype=np.uint8).copy()
    return torch.from_numpy(array).permute(2, 0, 1).unsqueeze(0).to(dtype=torch.float32).div_(255.0)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--dataset-root", type=Path, required=True)
    parser.add_argument("--output", type=Path, default=Path("kornia-reference-metrics.csv"))
    parser.add_argument("--max-side", type=int, default=256)
    parser.add_argument("--threads", type=int, default=1)
    args = parser.parse_args()
    if args.max_side < 64 or args.max_side > 1024:
        parser.error("--max-side must be between 64 and 1024")
    if args.threads < 1 or args.threads > 8:
        parser.error("--threads must be between 1 and 8")

    try:
        import torch
        import kornia
    except ImportError as exc:
        print("Kornia reference metrics are optional. Install tests/image_quality_dataset/requirements-kornia.txt first.",
              file=sys.stderr)
        print(f"Missing dependency: {exc}", file=sys.stderr)
        return 2

    root = args.dataset_root.resolve()
    manifest = root / "manifest.csv"
    reference_path = root / "source_reference.png"
    if not manifest.is_file() or not reference_path.is_file():
        print("Dataset must contain manifest.csv and source_reference.png.", file=sys.stderr)
        return 2

    torch.set_num_threads(args.threads)
    reference, reference_bands = load_rgb(reference_path, args.max_side)
    reference_tensor = tensor_from_rgb(reference, torch)
    reference_sobel = kornia.filters.sobel(reference_tensor)
    reference_laplacian = kornia.filters.laplacian(reference_tensor, kernel_size=3)
    reference_edge = float(reference_sobel.mean().item())
    reference_laplacian_energy = float(reference_laplacian.abs().mean().item())

    with manifest.open("r", newline="", encoding="utf-8-sig") as handle:
        rows = list(csv.DictReader(handle))
    results: list[dict[str, str]] = []
    for row in rows:
        record = {column: "" for column in COLUMNS}
        for key in ("case_id", "category", "filename", "format", "transformation"):
            record[key] = row.get(key, "")
        path = root / row.get("filename", "")
        try:
            candidate, bands = load_rgb(path, args.max_side)
        except (OSError, ValueError, UnidentifiedImageError) as exc:
            record["status"] = "decode_error"
            record["note"] = str(exc).replace("\n", " ")[:240]
            results.append(record)
            continue

        record["width"] = str(candidate.width)
        record["height"] = str(candidate.height)
        if candidate.size != reference.size:
            record["status"] = "shape_mismatch"
            record["note"] = "PSNR/SSIM require a matched image grid; geometry is not silently stretched."
            results.append(record)
            continue
        if "A" in bands or "A" in reference_bands:
            record["status"] = "alpha_channel_skipped"
            record["note"] = "RGB reference metrics do not score alpha or hidden RGB; inspect alpha cases separately."
            results.append(record)
            continue

        candidate_tensor = tensor_from_rgb(candidate, torch)
        with torch.inference_mode():
            psnr = kornia.metrics.psnr(candidate_tensor, reference_tensor, max_val=1.0)
            ssim_map = kornia.metrics.ssim(candidate_tensor, reference_tensor, window_size=11,
                                           max_val=1.0, padding="same")
            sobel = kornia.filters.sobel(candidate_tensor)
            laplacian = kornia.filters.laplacian(candidate_tensor, kernel_size=3)
        sobel_mean = float(sobel.mean().item())
        laplacian_abs_mean = float(laplacian.abs().mean().item())
        record.update({
            "status": "measured",
            "psnr_db": f"{float(psnr.item()):.8f}",
            "ssim_mean": f"{float(ssim_map.mean().item()):.8f}",
            "sobel_mean": f"{sobel_mean:.8f}",
            "laplacian_abs_mean": f"{laplacian_abs_mean:.8f}",
            "candidate_edge_ratio": f"{(sobel_mean / reference_edge) if reference_edge > 0 else 0.0:.8f}",
            "candidate_laplacian_ratio": (
                f"{(laplacian_abs_mean / reference_laplacian_energy) if reference_laplacian_energy > 0 else 0.0:.8f}"
            ),
            "kornia_version": getattr(kornia, "__version__", "unknown"),
            "torch_version": str(torch.__version__),
            "note": f"reference_laplacian_abs_mean={reference_laplacian_energy:.8f}; cpu; max_side={args.max_side}",
        })
        results.append(record)

    args.output.parent.mkdir(parents=True, exist_ok=True)
    with args.output.open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.DictWriter(handle, fieldnames=COLUMNS, lineterminator="\n")
        writer.writeheader()
        writer.writerows(results)

    measured = sum(row["status"] == "measured" for row in results)
    print(f"KORNIA REFERENCE REPORT: {measured}/{len(results)} cases measured; output={args.output}")
    print("NOTE: Metrics are diagnostic only; no AntiDupl threshold or pass/fail criterion was changed.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
