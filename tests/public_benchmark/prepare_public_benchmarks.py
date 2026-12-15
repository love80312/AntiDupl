#!/usr/bin/env python3
"""Prepare local, normalized manifests for INRIA Copydays and TID2013.

Images remain in the downloaded dataset folders. This script does not redistribute
or re-encode third-party images. All generated paths are relative and CSV is UTF-8.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import os
import re
import shutil
import sys
import tarfile
import time
import urllib.request
from pathlib import Path, PurePosixPath, PureWindowsPath
from typing import Iterable

COPYDAYS_URLS = {
    "original": "https://dl.fbaipublicfiles.com/vissl/datasets/copydays_original.tar.gz",
    "strong": "https://dl.fbaipublicfiles.com/vissl/datasets/copydays_strong.tar.gz",
    # Official INRIA link listed on the Copydays project page.
    "jpeg": "https://pascal.inrialpes.fr/data2/holidays/copydays_jpeg.tar.gz",
}
TID2013_URL = "https://www.ponomarenko.info/tid2013/tid2013.rar"
IMAGE_EXTENSIONS = {".jpg", ".jpeg", ".png", ".bmp"}
COPYDAYS_NAME = re.compile(r"^(\d{6})\.(?:jpe?g|png|bmp)$", re.IGNORECASE)
TID_NAME = re.compile(r"^(i\d{2})_(\d{2})_(\d{1,2})$", re.IGNORECASE)
TID_DISTORTIONS = {
    1: "additive_gaussian_noise",
    2: "chromatic_noise",
    3: "spatially_correlated_noise",
    4: "masked_noise",
    5: "high_frequency_noise",
    6: "impulse_noise",
    7: "quantization_noise",
    8: "gaussian_blur",
    9: "image_denoising",
    10: "jpeg_compression",
    11: "jpeg2000_compression",
    12: "jpeg_transmission_errors",
    13: "jpeg2000_transmission_errors",
    14: "non_eccentricity_pattern_noise",
    15: "local_blockwise_distortion",
    16: "mean_shift",
    17: "contrast_change",
    18: "saturation_change",
    19: "multiplicative_gaussian_noise",
    20: "comfort_noise",
    21: "lossy_compression_noisy_images",
    22: "color_quantization_dither",
    23: "chromatic_aberration",
    24: "sparse_sampling_reconstruction",
}


def log(message: str) -> None:
    print(message, flush=True)


def download_file(url: str, destination: Path, retries: int = 3) -> None:
    destination.parent.mkdir(parents=True, exist_ok=True)
    if destination.is_file() and destination.stat().st_size > 0:
        log(f"REUSE {destination.name} ({destination.stat().st_size:,} bytes)")
        return
    temp = destination.with_suffix(destination.suffix + ".partial")
    for attempt in range(1, retries + 1):
        try:
            log(f"DOWNLOAD {url} (attempt {attempt}/{retries})")
            request = urllib.request.Request(
                url,
                headers={"User-Agent": "AntiDupl-Public-Benchmark/1.0"},
            )
            with urllib.request.urlopen(request, timeout=60) as response, temp.open("wb") as out:
                shutil.copyfileobj(response, out, length=1024 * 1024)
            if not temp.is_file() or temp.stat().st_size == 0:
                raise RuntimeError("download produced an empty file")
            temp.replace(destination)
            log(f"DOWNLOADED {destination.name} ({destination.stat().st_size:,} bytes)")
            return
        except Exception as exc:  # noqa: BLE001 - include network and filesystem errors
            temp.unlink(missing_ok=True)
            if attempt == retries:
                raise RuntimeError(f"Failed to download {url}: {exc}") from exc
            time.sleep(min(2 * attempt, 6))


def safe_extract_tar(archive_path: Path, destination: Path) -> int:
    """Extract regular files only; reject links and paths escaping destination."""
    destination.mkdir(parents=True, exist_ok=True)
    root = destination.resolve()
    extracted = 0
    with tarfile.open(archive_path, "r:gz") as archive:
        for member in archive.getmembers():
            name = member.name.replace("\\", "/")
            pure = PurePosixPath(name)
            windows_name = PureWindowsPath(name)
            if (pure.is_absolute() or windows_name.is_absolute() or windows_name.drive or
                    any(part in ("..", "") for part in pure.parts) or "\x00" in name):
                raise RuntimeError(f"Unsafe archive member path: {member.name}")
            if member.isdir():
                (destination / Path(*pure.parts)).mkdir(parents=True, exist_ok=True)
                continue
            if not member.isfile():
                # Symlinks, hardlinks, devices and other special files are not needed.
                continue
            target = (destination / Path(*pure.parts)).resolve()
            if os.path.commonpath((str(root), str(target))) != str(root):
                raise RuntimeError(f"Archive member escapes extraction root: {member.name}")
            target.parent.mkdir(parents=True, exist_ok=True)
            source = archive.extractfile(member)
            if source is None:
                raise RuntimeError(f"Could not read archive member: {member.name}")
            with source, target.open("wb") as out:
                shutil.copyfileobj(source, out, length=1024 * 1024)
            extracted += 1
    return extracted


def iter_images(root: Path) -> Iterable[Path]:
    for path in sorted(root.rglob("*")):
        if path.is_file() and path.suffix.lower() in IMAGE_EXTENSIONS:
            yield path


def write_csv(path: Path, header: list[str], rows: Iterable[dict[str, object]]) -> int:
    path.parent.mkdir(parents=True, exist_ok=True)
    count = 0
    with path.open("w", newline="", encoding="utf-8-sig") as stream:
        writer = csv.DictWriter(stream, fieldnames=header, extrasaction="ignore")
        writer.writeheader()
        for row in rows:
            writer.writerow(row)
            count += 1
    return count


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def prepare_copydays(root: Path, include_jpeg: bool, download: bool) -> int:
    base = root / "Copydays"
    raw = base / "raw"
    archive_dir = base / "archives"
    selected = ["original", "strong"] + (["jpeg"] if include_jpeg else [])

    if download:
        for split in selected:
            url = COPYDAYS_URLS[split]
            archive_path = archive_dir / f"copydays_{split}.tar.gz"
            try:
                download_file(url, archive_path)
            except RuntimeError:
                if split == "jpeg":
                    log("WARNING: the optional official JPEG-attack archive could not be downloaded; continuing with original + strong.")
                    selected.remove("jpeg")
                    break
                raise
            destination = raw / split
            marker = destination / ".antidupl-extracted"
            archive_hash = sha256_file(archive_path)
            marker_text = marker.read_text(encoding="utf-8") if marker.is_file() else ""
            if f"archive_sha256={archive_hash}" not in marker_text:
                if destination.exists():
                    shutil.rmtree(destination)
                count = safe_extract_tar(archive_path, destination)
                marker.write_text(f"files={count}\narchive_sha256={archive_hash}\n", encoding="utf-8")
                log(f"EXTRACTED Copydays {split}: {count} files")
            else:
                log(f"REUSE extracted Copydays {split}: {marker_text.splitlines()[0] if marker_text else 'verified'}")

    for split in selected:
        if not (raw / split).is_dir():
            raise RuntimeError(
                f"Copydays split is missing: {raw / split}. Run with --download-copydays or place the extracted archive there."
            )

    records: list[dict[str, str]] = []
    references: dict[str, list[Path]] = {}
    for split in selected:
        split_root = raw / split
        for path in iter_images(split_root):
            match = COPYDAYS_NAME.match(path.name)
            if not match:
                continue
            stem = match.group(1)
            group_id, query_id = stem[:4], stem[4:]
            is_reference = split == "original" and query_id == "00"
            if is_reference:
                references.setdefault(group_id, []).append(path)
            records.append({
                "image_id": f"{split}_{stem}_{len(records):05d}",
                "relative_path": path.relative_to(base).as_posix(),
                "group_id": group_id,
                "split_type": split,
                "query_id": query_id,
                "is_reference": "1" if is_reference else "0",
            })

    if not records:
        raise RuntimeError("No six-digit Copydays images were found in the extracted archives.")
    bad_refs = {group: paths for group, paths in references.items() if len(paths) != 1}
    if bad_refs:
        sample = "; ".join(f"{group}: {len(paths)}" for group, paths in list(bad_refs.items())[:8])
        raise RuntimeError(f"Copydays has groups without exactly one original reference (examples: {sample}).")
    reference_groups = set(references)
    orphan_variants = [r for r in records if r["is_reference"] != "1" and r["group_id"] not in reference_groups]
    if orphan_variants:
        sample = ", ".join(r["relative_path"] for r in orphan_variants[:8])
        raise RuntimeError(f"Copydays variants have no matching original group (examples: {sample}).")

    image_manifest = base / "images.csv"
    count = write_csv(image_manifest,
        ["image_id", "relative_path", "group_id", "split_type", "query_id", "is_reference"], records)

    group_counts: dict[str, int] = {}
    for row in records:
        group_counts[row["group_id"]] = group_counts.get(row["group_id"], 0) + 1
    expected_positive = sum(n * (n - 1) // 2 for n in group_counts.values())
    manifest = [
        "Dataset: INRIA Copydays",
        "Source: https://lear.inrialpes.fr/~jegou/data.php.html#copydays",
        "Official image copyright: INRIA. Do not redistribute the downloaded image archives.",
        f"Image count: {count}",
        f"Reference groups: {len(reference_groups)}",
        f"Expected same-source positive pairs: {expected_positive}",
        "Pair truth: same four-digit block_id = same source image; distinct block_id = negative.",
        "The four-digit grouping follows the public Copydays dataset loader convention.",
    ]
    (base / "DATASET_INFO.txt").write_text("\n".join(manifest) + "\n", encoding="utf-8")

    checksum_path = base / "SHA256SUMS.txt"
    with checksum_path.open("w", encoding="utf-8", newline="\n") as stream:
        for path in [image_manifest, *[Path(base / r["relative_path"]) for r in records]]:
            stream.write(f"{sha256_file(path)}  {path.relative_to(base).as_posix()}\n")
    log(f"Copydays prepared: {count} images, {len(reference_groups)} groups, {expected_positive} positive pairs.")
    return count


def find_child_directory(root: Path, name: str) -> Path:
    matches = [p for p in root.rglob("*") if p.is_dir() and p.name.lower() == name.lower()]
    if len(matches) == 1:
        return matches[0]
    if len(matches) > 1:
        # Prefer the shallowest path, which is normally the root extracted by 7-Zip.
        matches.sort(key=lambda p: (len(p.parts), str(p).lower()))
        if len(matches) > 1 and len(matches[0].parts) == len(matches[1].parts):
            raise RuntimeError(f"Found multiple {name} directories; pass the exact --tid2013-root.")
        return matches[0]
    raise RuntimeError(f"Could not find {name}/ under {root}")


def read_tid_mos(mos_path: Path) -> dict[str, float]:
    scores: dict[str, float] = {}
    for line_number, raw in enumerate(mos_path.read_text(encoding="utf-8-sig", errors="replace").splitlines(), 1):
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        tokens = re.split(r"[\s,;]+", line)
        name_token = next((t for t in tokens if TID_NAME.match(Path(t).stem)), None)
        if name_token is None:
            continue
        # TID2013 stores each record as: MOS score, image stem.
        # Accept either token order defensively, but never infer a score from the filename.
        score_token = next((t for t in tokens if t != name_token and re.fullmatch(r"[-+]?(?:\d+(?:\.\d*)?|\.\d+)", t)), None)
        if score_token is None:
            continue
        score = float(score_token)
        if not (0.0 <= score <= 9.0):
            raise RuntimeError(f"TID2013 MOS outside the expected 0-9 range at {mos_path}:{line_number}")
        key = Path(name_token).stem.lower()
        if key in scores:
            raise RuntimeError(f"Duplicate MOS record for {key}")
        scores[key] = score
    if len(scores) != 3000:
        raise RuntimeError(f"Expected 3000 named MOS records, found {len(scores)} in {mos_path}")
    return scores


def download_tid2013_archive(root: Path) -> Path:
    archive_path = root / "TID2013" / "archives" / "tid2013.rar"
    download_file(TID2013_URL, archive_path)
    return archive_path


def prepare_tid2013(root: Path, tid_root_arg: Path | None) -> int:
    if tid_root_arg is None:
        source_root = root / "TID2013" / "extracted"
    else:
        source_root = tid_root_arg
    if not source_root.is_dir():
        raise RuntimeError(
            f"TID2013 extracted directory does not exist: {source_root}. Download tid2013.rar and extract it with 7-Zip first."
        )
    references_dir = find_child_directory(source_root, "reference_images")
    distorted_dir = find_child_directory(source_root, "distorted_images")
    mos_candidates = list(source_root.rglob("mos_with_names.txt"))
    if len(mos_candidates) != 1:
        raise RuntimeError("Expected exactly one mos_with_names.txt beneath the TID2013 extraction directory.")
    mos_by_name = read_tid_mos(mos_candidates[0])

    reference_images = {p.name.lower(): p for p in iter_images(references_dir)}
    distorted_images = {p.name.lower(): p for p in iter_images(distorted_dir)}
    if len(reference_images) != 25:
        raise RuntimeError(f"Expected 25 TID2013 reference images, found {len(reference_images)}")
    if len(distorted_images) != 3000:
        raise RuntimeError(f"Expected 3000 TID2013 distorted images, found {len(distorted_images)}")
    if any(Path(name).suffix.lower() != ".bmp" for name in (*reference_images.keys(), *distorted_images.keys())):
        raise RuntimeError("TID2013 source images must use the official BMP format.")

    output_root = root / "TID2013_AntiDupl"
    if output_root.exists():
        shutil.rmtree(output_root)
    output_root.mkdir(parents=True, exist_ok=True)
    manifest_rows: list[dict[str, str]] = []
    mos_rows: list[dict[str, object]] = []

    for filename, path in sorted(reference_images.items()):
        relative = Path("reference_images") / filename
        manifest_rows.append({
            "case_id": f"reference_{Path(filename).stem}",
            "category": "reference_control",
            "filename": relative.as_posix(),
            "format": "bmp",
            "blur_truth": "observe",
            "blockiness_truth": "observe",
            "container_truth": "observe",
            "content_damage_truth": "observe",
            "transformation": "reference",
            "strength": "0",
            "source": "TID2013_reference",
        })

    missing_mos = []
    for filename, path in sorted(distorted_images.items()):
        stem = Path(filename).stem
        match = TID_NAME.match(stem)
        if not match:
            raise RuntimeError(f"Unexpected TID2013 distorted filename: {filename}")
        reference_id = match.group(1).lower()
        distortion_id = int(match.group(2))
        level = int(match.group(3))
        if not 1 <= level <= 5:
            raise RuntimeError(f"TID2013 distortion level must be 1-5: {filename}")
        if f"{reference_id}.bmp" not in reference_images:
            raise RuntimeError(f"TID2013 distorted image has no matching reference: {filename}")
        key = stem.lower()
        if key not in mos_by_name:
            missing_mos.append(key)
            continue
        distortion_name = TID_DISTORTIONS.get(distortion_id, f"distortion_{distortion_id:02d}")
        mos = mos_by_name[key]
        relative = Path("distorted_images") / filename
        manifest_rows.append({
            "case_id": f"tid_{key}",
            "category": distortion_name,
            "filename": relative.as_posix(),
            "format": "bmp",
            # MOS is a subjective quality score, not binary detector ground truth.
            "blur_truth": "observe",
            "blockiness_truth": "observe",
            "container_truth": "observe",
            "content_damage_truth": "observe",
            "transformation": distortion_name,
            "strength": str(level),
            "source": f"TID2013_{reference_id}",
        })
        mos_rows.append({
            "case_id": f"tid_{key}",
            "filename": filename,
            "reference_id": reference_id,
            "distortion_id": distortion_id,
            "distortion_name": distortion_name,
            "strength_level": level,
            "mos": f"{mos:.6f}",
        })
    if missing_mos:
        raise RuntimeError(f"Missing MOS values for {len(missing_mos)} distorted images; examples: {missing_mos[:8]}")
    if len(mos_rows) != 3000:
        raise RuntimeError(f"Expected 3000 joined TID2013 MOS rows; got {len(mos_rows)}")

    # Native measurement harness expects this exact 11-column schema.
    manifest_count = write_csv(output_root / "manifest.csv", [
        "case_id", "category", "filename", "format", "blur_truth", "blockiness_truth",
        "container_truth", "content_damage_truth", "transformation", "strength", "source",
    ], manifest_rows)
    write_csv(output_root / "tid2013_mos.csv", [
        "case_id", "filename", "reference_id", "distortion_id", "distortion_name", "strength_level", "mos",
    ], mos_rows)

    # Copy source images without modifying the originals. Use hardlinks when the
    # source and output are on the same volume, otherwise fall back to copying.
    for original_root, output_subdir, files in (
        (references_dir, output_root / "reference_images", reference_images),
        (distorted_dir, output_root / "distorted_images", distorted_images),
    ):
        output_subdir.mkdir(parents=True, exist_ok=True)
        for filename, source in files.items():
            target = output_subdir / filename
            if target.exists():
                continue
            try:
                os.link(source, target)
            except OSError:
                shutil.copy2(source, target)

    archive_path = root / "TID2013" / "archives" / "tid2013.rar"
    archive_hash_line = f"Downloaded archive SHA-256: {sha256_file(archive_path)}" if archive_path.is_file() else "Downloaded archive SHA-256: not available (user-provided extracted input)."
    info = [
        "Dataset: TID2013 (Tampere Image Database 2013)",
        "Official source: https://www.ponomarenko.info/tid2013.htm",
        "Citation: Ponomarenko et al., Signal Processing: Image Communication 30 (2015), 57-77.",
        archive_hash_line,
        "MOS is a subjective image-quality score (higher is better), not binary blur/blockiness ground truth.",
        "All blur_truth and blockiness_truth entries intentionally remain observe.",
        f"Reference controls: {len(reference_images)}",
        f"Distorted images with MOS: {len(mos_rows)}",
        "Distortion IDs 08 (Gaussian blur), 10-13 (JPEG family), and 15 (local block-wise) are the primary targeted analyses.",
    ]
    (output_root / "DATASET_INFO.txt").write_text("\n".join(info) + "\n", encoding="utf-8")
    checksum_path = output_root / "SHA256SUMS.txt"
    with checksum_path.open("w", encoding="utf-8", newline="\n") as stream:
        for path in (output_root / "manifest.csv", output_root / "tid2013_mos.csv", output_root / "DATASET_INFO.txt"):
            stream.write(f"{sha256_file(path)}  {path.name}\n")
    log(f"TID2013 prepared: {manifest_count} images (25 references + 3,000 distorted), 3,000 MOS rows.")
    return manifest_count


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output-root", type=Path, required=True,
                        help="Working directory for downloaded archives and normalized datasets.")
    parser.add_argument("--download-copydays", action="store_true",
                        help="Download and safely extract Copydays original/strong and optional JPEG archives.")
    parser.add_argument("--include-copydays-jpeg", action="store_true",
                        help="Also try the official 77 MB Scale+JPEG archive (optional if the old mirror is unavailable).")
    parser.add_argument("--download-tid2013", action="store_true",
                        help="Download the official TID2013 RAR archive; extraction is performed separately with 7-Zip.")
    parser.add_argument("--tid2013-root", type=Path,
                        help="Path to an already extracted TID2013 directory. It must contain reference_images, distorted_images and mos_with_names.txt.")
    parser.add_argument("--copydays-only", action="store_true")
    parser.add_argument("--tid2013-only", action="store_true")
    args = parser.parse_args()

    if args.copydays_only and args.tid2013_only:
        parser.error("--copydays-only and --tid2013-only cannot be used together")
    try:
        args.output_root.mkdir(parents=True, exist_ok=True)
        if args.download_tid2013:
            archive = download_tid2013_archive(args.output_root)
            log(f"TID2013 archive ready for extraction: {archive}")
        if not args.tid2013_only and not args.download_tid2013:
            prepare_copydays(args.output_root, args.include_copydays_jpeg, args.download_copydays)
        if not args.copydays_only and not args.download_tid2013:
            prepare_tid2013(args.output_root, args.tid2013_root)
        return 0
    except Exception as exc:  # noqa: BLE001 - CLI reports a concise actionable failure
        print(f"ERROR: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
