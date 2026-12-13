# AntiDupl Image Quality Dataset Generator

`generate_image_quality_dataset.py` deterministically creates the fixture tree used by the native image-quality measurement test.

## Input image

The generator prefers these existing project inputs, in order:

1. `AntiDupl_Rotation_Test_Dataset/source_original.png`
2. `AntiDupl_Rotation_Test_Dataset/source_original.webp`
3. `AntiDupl_Rotation_Test_Dataset/legacy_sources/do_test.png`

When none is available, it creates a deterministic synthetic reference. This keeps CI self-contained and makes the generator reusable outside the repository.

The generator also includes the repository's two existing `real_image_fixtures` (PNG/JPEG) as `observe`-only natural-image controls when those files are present. Their scores are reported but they are not assigned guessed blur/blockiness truth labels.

## Generate

From the repository root:

```powershell
python -m pip install -r tests/image_quality_dataset/requirements.txt
python tests/image_quality_dataset/generate_image_quality_dataset.py --clean
```

Output is written to `AntiDupl_Image_Quality_Test_Dataset/`.

## Coverage

- Blur: Gaussian, directional motion, approximate defocus, and local blur.
- Blockiness: JPEG quality ladder, lossy/lossless WebP, controlled 8x8/16x16 boundary stimuli, one-axis controls, and natural-grid/pixel-art/text negatives.
- Container integrity: valid and intentionally malformed JPEG, PNG and WebP files.
- Content damage: synthetic dead-pixel clusters, stripes, missing patches, mosaic patches and repeated tiles. These remain exploratory and are not yet a hard accuracy gate.

`manifest.csv` records the applied transformation and the expected semantic label. `observe` means the case is retained for measurement but must not yet be treated as a calibrated true/false requirement. `SHA256SUMS.txt` covers each fixture, the source reference image, and the manifest.

The native test uses `adLoadBitmapLetterboxMetricsW`, which calls the production `ComputeBlockiness` and `TBlurringDetector` paths on the native decoded raster. It records scores against the existing thresholds (blockiness 10, blur 4), reports confusion matrices, and validates container fixtures through the same header-only validators used by the collector.

The first dataset run is intentionally observational for blur/blockiness: the synthetic labels and thresholds need to be reviewed against real-world fixtures before turning them into CI pass/fail thresholds. Container-format fixtures are hard-checked.
