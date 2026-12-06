/*
* English defaults for additional algorithm descriptions.
*/
namespace AntiDupl.NET.WinForms
{
    internal static class StringsDefaultEnglishAdditional
    {
        internal static void CopyTo(Strings s)
        {
            s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_SSIM = "SSIM";
            s.CoreOptionsForm_AlgorithmComparingSquaredSumDescription =
                "Mean square difference (MSD)\r\n" +
                "Calculates the mean squared pixel difference between downscaled grayscale images. Depending on the number of images and the selected threshold, the program chooses a fast 0D, 1D, or 3D candidate-grouping method. Suitable for general-purpose, fast similar-image searches.";
            s.CoreOptionsForm_AlgorithmComparingSSIMDescription =
                "SSIM (Structural Similarity)\r\n" +
                "Compares downscaled grayscale images using luminance, contrast, and structural information derived from their means, variances, and covariance. Suitable when overall visual structure matters.";
            s.CoreOptionsForm_AlgorithmComparingLocalColorDescription =
                "Local colour difference\r\n" +
                "Compares downscaled colour images in regions using RGB squared differences, then uses the region with the largest difference. Detects local colour changes but does not support shift compensation.";
            s.CoreOptionsForm_AlgorithmComparingThresholdDescription =
                "Threshold values use different scales for different algorithms. When you change the algorithm, its threshold range and default value are updated.";
        }
    }
}
