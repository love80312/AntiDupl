# AntiDupl Image-Quality and Matching Regression Plan

**Baseline:** `a_float` commit `bd3405f2aa8f3817d67535986ddf4ad7be27d41d`.

This plan separates deterministic correctness tests from exploratory measurements. It is intended to grow the test suite without changing the production similarity thresholds or the Native C++ comparison algorithm as a side effect.

## 1. Existing coverage to preserve

The current rotation dataset already exercises exact 90/180/270-degree rotations, arbitrary-angle observations, horizontal/vertical/both-axis mirrors, EXIF orientation metadata, crop/padding and resize variants, brightness/contrast/saturation changes, codec changes, blur and real-image controls. The native rotation tests validate expected quarter-turn direction and guard against several non-rotation false positives.

The current image-quality dataset already includes Gaussian, horizontal/vertical motion, defocus, resize and local blur; JPEG/WebP compression ladders; 8x8 and 16x16 boundary stimuli; one-axis and natural-grid/pixel-art/text negative controls; content edits; valid/corrupt PNG/JPEG/WebP containers; and real-image-derived samples. Keep these datasets and their manifests rather than replacing them with a new, smaller benchmark.

## 2. Added deterministic fixtures in this change

`augment_extended_quality_cases.py` appends 17 deterministic cases to the generated dataset:

- Two diagonal motion-blur directions (45 and 135 degrees).
- Four 8-pixel dual-axis block-boundary cases with shifted x/y phase. These remain `observe` until the production and experimental score distributions are reviewed.
- Two one-axis phase-shifted boundary controls. These are negative controls for a detector that requires both axes.
- Two separate mosaic strengths (8-pixel and 24-pixel cells).
- One deterministic border-mean patch-fill case representing a simple repair/inpainting-style content edit.
- PNG bytes under a `.jpg` extension, JPEG bytes under a `.png` extension, and WebP bytes under a `.png` extension. The manifest format records the actual stream format, not the suffix.
- One progressive JPEG.
- One PNG with non-zero stored RGB in a fully transparent patch and one partial-alpha gradient PNG.

Every fixture receives a unique manifest ID and path. The generator is idempotent, checks the required case IDs, verifies that each manifest file exists, checks the PNG/JPEG/WebP stream signatures for extension-mismatch samples, and rebuilds SHA-256 entries for every manifest image, `source_reference.png`, and `manifest.csv`.

`content_damage_truth` is a dataset annotation, not a prediction. AntiDupl does not currently expose a content-damage classifier; these cases must not be reported as content-damage detector accuracy.

## 3. Kornia reference metrics (optional, offline)

`kornia_reference_metrics.py` produces a separate CSV with PSNR, mean SSIM, Sobel edge magnitude and Laplacian response. It runs on CPU, limits the longer image side to 256 pixels by default, skips geometry-mismatched cases instead of silently stretching them, and records alpha cases as skipped by the RGB-only reference metric.

Install `requirements-kornia.txt` only when this independent report is requested. The current Kornia 0.9.2 package metadata supports Python 3.11-3.13 and requires PyTorch 2.5.1 or newer; this optional tool is therefore not a verified fit for the user's Python 3.14 setup. Use a separate supported Python 3.13 environment only when needed. PyTorch/Kornia are deliberately **not** installed by the standard workflow and are not AntiDupl runtime dependencies. Kornia metrics are comparative diagnostics, not substitutes for AntiDupl's own blur/blockiness metrics, perceptual matching algorithms, or human-reviewed labels. They must not be used alone to set production thresholds.

References:

- https://kornia.readthedocs.io/en/latest/metrics.html
- https://kornia.readthedocs.io/en/latest/filters.edge_detection.html

## 4. Required regression rules

1. Keep exact geometric transforms separate from lossy/content edits. A quarter-turn test must have an exact expected angle; lossy, brightness, blur, crop, and content-edit combinations must be separate rows or explicitly marked exploratory.
2. Keep positive, negative, and `observe` labels distinct. `observe` cases are measured and reported but excluded from pass/fail confusion-matrix requirements until reviewed against real images.
3. Do not promote JPEG/WebP quality values alone to blockiness positives. Compression quality is a stimulus, not proof that visible block boundaries exist.
4. Keep natural grids, pixel art, text, low-contrast images, depth-of-field blur, one-axis boundaries and different-page/similar-layout images as false-positive controls.
5. Test all supported input formats by actual file signature as well as extension. Valid labelled containers must decode; intentionally malformed containers must be rejected by the format-specific validator.
6. Keep the production thresholds unchanged until a reviewed dataset shows stable precision/recall across more than one source image and across PNG/JPEG/WebP.
7. A detector change requires before/after measurement reports, reviewed positive/negative examples, and explicit regression comparison. A better average score is not sufficient if it increases false positives on natural grids, text, pixel art or different-page controls.
8. Preserve CPU and memory limits. Kornia/PyTorch measurements remain optional and downsampled; they must not increase the normal WinForms package or default CI dependency footprint.

## 5. What the existing native measurements tell us

The Actions #22 native report (the original 115-case dataset, before these 17 additions) shows why the new cases must remain diagnostic until reviewed:

- The existing horizontal/vertical motion-blur positives measured roughly 0.23-0.45, while the current blur threshold is 4.0. Gaussian blur at radius 3 measured about 4.73-4.77 and crossed that threshold. Several real-image local-blur positions measured 0.0, while the center and selected middle/right positions were above 4. This indicates that blur response depends strongly on the blur kernel, image texture and location; a single synthetic blur score must not define universal accuracy.
- The synthetic and real strong 8-pixel boundary positives measured about 0.67-1.04, far below the current blockiness threshold of 10.0. In contrast, the negative pixel-art control measured 100.0. Very low-quality JPEG cases measured above 10, while equally low nominal WebP quality did not show the same score range. This is a strong reason to preserve pixel-art/grid negatives and keep phase-shifted boundary fixtures as `observe`, rather than lowering the production threshold from one synthetic family.

These readings are measurements, not human-approved labels or proof of a detector defect. They identify the next calibration priorities: more than one source image, several blur orientations and locations, real codec output in each format, block-grid phase shifts, and hard negative texture controls. Any future threshold change must compare the complete per-case reports before and after the change.

## 6. Next high-value tests (not implemented in this patch)

### A. UI state persistence and DPI runtime checks

Add an automated or repeatable WinForms STA test harness, followed by manual real-monitor verification at 100%, 125%, 150% and 200% DPI. Exercise a full close/relaunch cycle for:

- Main-window normal bounds, including close after a search has completed and close while maximized/minimized.
- Options dialog size and scroll position where applicable.
- The completed-search result window: resize it manually, close the application, relaunch, and verify the saved normal bounds are restored rather than the post-search default bounds.
- Result column auto-fit baseline, manual widening, and persisted widths after restart; verify the auto-fit preference and every manual width independently.
- Search/operation progress dialog layout with no path, a short path, a very long path, and paths on different drives; confirm the path row stays single-line/ellipsis and the dialog has no unused oversized area.
- Search-progress dialog bottom controls and visible path row after DPI changes.

Source-contract tests alone do not prove real WinForms layout or saved-state behaviour.

### B. Rotation attribution and ordering invariance

For each exact transform, run the same pair with filenames that sort in both orders. Verify the reported angle is tied to the correct source image, not just to the pair's canonical path order, and the UI identifies which member is rotated. Include portrait/landscape, the user's book-page/author-information layout with asymmetric detail near the lower-right, near-symmetric images, and different-page negatives. A “direction uncertain” result must remain distinct from a confident but wrong angle.

### C. Similarity-algorithm accuracy matrix

Keep independent, reviewed positive/negative pair sets for SquaredSum, SSIM, LocalColor, BlockSSIM and Hybrid. Cover exact copies, rotation, mirror, crop, resize, brightness, compression, mosaic, repair/inpainting and local edits. Do not assume every algorithm should accept every transformation: expected results must be specified per algorithm and option set.

### D. Transparency and decoded-pixel integrity

When the transparent-pixel handling or alpha-scan path is next changed, add a Native regression that inspects decoded pixel bytes rather than only the metric canvas. Use the two alpha fixtures added here to check RGB values stored under alpha=0, partially transparent values, alpha-plane preservation, and the intended comparison/compositing semantics. Verify the optimized alpha scan produces exactly the same comparison result as the unoptimized reference path. Test both PNG and any supported alpha-capable WebP cases. Do not assume that `loadMetrics` alone proves hidden-RGB preservation.

### E. Decoder/resource stress

In a later, separately reviewed phase, add repeated mixed-format decode cycles, large PNG/JPEG/WebP boundaries around the configured dimension/pixel caps, cancellation during long scans, and concurrent file access. Record peak memory, handle/GDI object counts and cleanup. Do not fold this into a UI-only change or relax existing resource limits.

### F. Low-end CPU and memory budget

Measure full dataset scan time, per-image metric time, peak working set and repeated-run stability on the actual low-end CPU target as well as the Windows CI runner. Keep the nine-tile spatial diagnostic path separate from the production detector unless its additional CPU cost is justified. CI timing on a hosted runner is useful for detecting large regressions, but it must not be treated as a performance guarantee for the target PC; avoid fragile absolute-time gates.

### G. Difference-region display

Retain the current four-connected/diagonal-continuity tests and add real screenshots for dense mosaics, thin connected paths, disconnected corner contacts, holes, and irregular outlines at 100% and 150% DPI. Confirm that merged outlines do not hide actual differing pixels.

## 7. Scope of this change

This change updates only test infrastructure and diagnostic data generation: the UI source-contract regex handling, the image-quality dataset workflow, deterministic fixture generation, and optional Kornia reference tooling/documentation. It does not change Native C++ algorithms, production thresholds, image decoding, similarity decisions, or WinForms runtime behaviour.
