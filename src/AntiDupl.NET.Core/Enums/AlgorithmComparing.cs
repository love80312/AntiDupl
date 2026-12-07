namespace AntiDupl.NET.Core.Enums
{
    /// <summary>
    /// Specifies the algorithm comparing values used by the native API.
    /// </summary>
    public enum AlgorithmComparing : int
    {
        /// <summary>
        /// Specifies the squared sum value.
        /// </summary>
        SquaredSum = 0,
        /// <summary>
        /// Specifies the ssim value.
        /// </summary>
        SSIM = 1,
        /// <summary>
        /// Specifies the dinov2 value.
        /// </summary>
        Dinov2 = 2,
        /// <summary>The worst 4 × 4 block of 64 × 64 colour thumbnails (core: AD_COMPARING_LOCAL_COLOR).</summary>
        LocalColor = 3,
        /// <summary>SSIM calculated independently over a 4 × 4 grid.</summary>
        BlockSSIM = 4,
        /// <summary>Requires both whole-image SSIM and local RGB block comparison to pass.</summary>
        Hybrid = 5,
    };
}