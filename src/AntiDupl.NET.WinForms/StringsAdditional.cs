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
            s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_BlockSSIM = "區塊 SSIM（Block SSIM）";
            s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_Hybrid = "混合 SSIM + 局部色彩（Hybrid）";
            s.CoreOptionsForm_AlgorithmComparingBlockSSIMDescription =
                "區塊 SSIM（4 × 4 區域結構相似度）\r\n" +
                "將縮小後的灰階影像分成 16 個區域，分別計算 SSIM，再以 80% 面積加權平均差異及 20% 最大區域差異組合分數。可降低局部結構差異被整張圖片平均值掩蓋的情況。支援位移補償。\r\n\r\n" +
                "Block SSIM calculates structural similarity independently for sixteen regions and combines the area-weighted mean (80%) with the worst region (20%). Shift compensation is supported.";
            s.CoreOptionsForm_AlgorithmComparingHybridDescription =
                "混合 SSIM + 局部色彩\r\n" +
                "必須同時通過整張灰階 SSIM 與既有局部 RGB 區塊色彩比較；最終差異採兩者較大值。可同時檢查整體結構與局部色彩變化。不支援位移補償。\r\n\r\n" +
                "Hybrid comparison requires both whole-image SSIM and local RGB block comparison to pass. Its difference is the larger score; shift compensation is not supported.";
        }
    }
}
