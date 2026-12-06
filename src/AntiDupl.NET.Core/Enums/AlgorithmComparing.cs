
﻿namespace AntiDupl.NET.Core.Enums
{
    /// <summary>
    /// Identifies the image comparison algorithm used by the native core.
    /// </summary>
    public enum AlgorithmComparing : int
    {
        /// <summary>Compares image data using the sum of squared differences.</summary>
        SquaredSum = 0,
        /// <summary>Compares image similarity using the Structural Similarity Index (SSIM).</summary>
        SSIM = 1,
        /// <summary>Compares image representations using the DINOv2 model.</summary>
        Dinov2 = 2,
        /// <summary>The worst 4 × 4 block of 64 × 64 colour thumbnails (core: AD_COMPARING_LOCAL_COLOR).</summary>
        LocalColor = 3,
    };
}
