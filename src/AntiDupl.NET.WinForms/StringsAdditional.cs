/*
* English defaults for additional algorithm descriptions and the eye-care theme label.
*/
namespace AntiDupl.NET.WinForms
{
    public partial class Strings
    {
        public string ColorModeMenuItem_EyeCareMenuItem_Text;
        public string ImageDiffOpener_NotConfigured;
        public string ImageDiffOpener_ProgramNotFound;
        public string ProgressForm_NothingToApply;
        public string CoreOperationFailed;
        public string CoreError_SortFailed;
        public string CoreError_SetCurrentFailed;
        public string CoreError_SetSelectionFailed;
        public string CoreError_StopFailed;
        public string CoreError_CloseFailed;
        public string CoreError_DefaultOptionsFailed;
        public string HighlightHelp_HighlightDifference;
        public string HighlightHelp_DifferenceThreshold;
        public string HighlightHelp_NotHighlightIfFragments;
        public string HighlightHelp_HighlightAll;
        public string HighlightHelp_MaxFragments;
        public string HighlightHelp_FragmentGrid;
        public string HighlightHelp_NormalizedSize;
        public string HighlightHelp_PenThickness;
    }

    internal static class StringsDefaultEnglishAdditional
    {
        internal static void CopyTo(Strings s)
        {
            s.ColorModeMenuItem_EyeCareMenuItem_Text = "Eye-care (soft green)";
            s.ImageDiffOpener_NotConfigured =
                "No external image difference tool is set. Choose its executable in Options > Image Difftool, then try again.";
            s.HighlightHelp_HighlightDifference =
                "Draws a frame on the preview where the two images differ. When off, nothing is calculated or drawn.";
            s.HighlightHelp_DifferenceThreshold =
                "The images are cut into small blocks and compared block by block. A block whose similarity (%) is below this value counts as different. Higher = more sensitive (99.9 marks almost any tiny change); lower = only clear differences.";
            s.HighlightHelp_NotHighlightIfFragments =
                "When the number of separate difference areas is larger than the limit, nothing is marked: with that many differences the frames only clutter the picture. Turn off to always mark.";
            s.HighlightHelp_HighlightAll =
                "On: every difference area is marked. Off: only the most different areas are marked, as many as set in the next field.";
            s.HighlightHelp_MaxFragments =
                "Only used when \"mark all differences\" is off: how many of the most different areas get a frame.";
            s.HighlightHelp_FragmentGrid =
                "The picture is divided into a grid of this many blocks across (X) and down (Y). More blocks = finer frames but slower; fewer = coarser frames.";
            s.HighlightHelp_NormalizedSize =
                "Both images are first scaled to a square of this size (pixels) before comparing, which also lines up images of different sizes. Larger = more detail, but slower and more memory.";
            s.HighlightHelp_PenThickness =
                "Thickness of the marking frame in pixels. Only affects how it looks, not the comparison.";
            s.CoreOperationFailed =
                "The AntiDupl core operation failed: {0}\n\nCheck that the files exist and are not in use by another program, then try again.";
            s.CoreError_SortFailed =
                "The results could not be sorted.";
            s.CoreError_SetCurrentFailed =
                "The current result could not be changed.";
            s.CoreError_SetSelectionFailed =
                "The selection could not be updated.";
            s.CoreError_StopFailed =
                "The running task could not be stopped.";
            s.CoreError_DefaultOptionsFailed =
                "The default options could not be applied.";
            s.CoreError_CloseFailed =
                "Errors occurred while saving or releasing AntiDupl data.";
            s.ProgressForm_NothingToApply =
                "No selected item could be changed by this action. The files may already have the same name or folder, no longer exist, or be in use by another program.";
            s.ImageDiffOpener_ProgramNotFound =
                "The external image difference tool was not found:\r\n{0}\r\nCheck the path in Options > Image Difftool.";
            s.SearchExecuterForm_ImageDatabaseLoadFailedWarning =
                "The image-analysis cache could not be loaded. This search will continue without the cache and analyse the images again.\r\nCache folder: {0}";
            s.SearchExecuterForm_ImageDatabaseSaveFailedWarning =
                "The image-analysis cache could not be saved. The search results are not affected, but a later search may need to analyse the images again.\r\nCache folder: {0}";
            s.SearchExecuterForm_ImageDatabaseClearFailed =
                "The incomplete image-analysis cache could not be cleared from memory. The search was stopped to avoid using partial cache data.\r\nCache folder: {0}";
            s.SearchExecuterForm_CoreOperationFailed =
                "An AntiDupl core operation failed. See the application log for details.";
            s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_SSIM = "SSIM";
            s.CoreOptionsForm_AlgorithmComparingSquaredSumDescription =
                "Mean square difference (MSD)\r\n" +
                "Calculates the mean squared pixel difference between downscaled grayscale images. It is a fast whole-image screening method. Because it uses grayscale, hue-only or saturation-only changes with similar brightness may be understated.\r\n\r\n" +
                "Illustration example: quickly find alternate JPEG-compressed or resized exports of the same artwork. For small text, watermark, or colour edits, prefer Block SSIM, Local colour, or Hybrid.";
            s.CoreOptionsForm_AlgorithmComparingSSIMDescription =
                "SSIM (Structural Similarity)\r\n" +
                "Compares downscaled grayscale images using luminance, contrast, and structural information derived from their means, variances, and covariance. Shift compensation is supported. Small local edits can be diluted by the whole-image score.\r\n\r\n" +
                "Illustration example: find the same character illustration saved with different compression, mild brightness, or contrast changes. For small watermarks or edited text, use Block SSIM.";
            s.CoreOptionsForm_AlgorithmComparingLocalColorDescription =
                "Local colour difference\r\n" +
                "Compares downscaled colour images in regions using RGB squared differences, then uses the region with the largest difference. It is sensitive to local colour changes but does not support shift compensation.\r\n\r\n" +
                "Illustration example: find images where hair, clothing, eye, or skin colours were recoloured while the overall composition remains similar. Small position shifts can increase the difference.";
            s.CoreOptionsForm_AlgorithmComparingThresholdDescription =
                "Thresholds use different scales for each algorithm and cannot be compared numerically. Higher thresholds generally allow larger differences. Start with the default, then raise it gradually when too few similar images are found, or lower it when unrelated images are included. Defaults: MSD 5/15, SSIM 20/50, Local colour 4/50, Block SSIM 20/50, Hybrid 5/50.";
            s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_BlockSSIM = "Block SSIM";
            s.CoreOptionsForm_AlgorithmComparingLabeledComboBox_Hybrid = "Hybrid (SSIM + local colour)";
            s.CoreOptionsForm_AlgorithmComparingBlockSSIMDescription =
                "Block SSIM (4 × 4 regional structural similarity)\r\n" +
                "Splits the downscaled grayscale image into 16 regions, calculates SSIM for each region, then combines 80% area-weighted mean difference and 20% worst-region difference. This reduces the chance that a small local edit is hidden by the whole-image average. Shift compensation is supported.\r\n\r\n" +
                "Illustration example: locate a small changed caption, signature, logo, or watermark while most of the artwork remains identical.";
            s.CoreOptionsForm_AlgorithmComparingHybridDescription =
                "Hybrid (whole-image SSIM + local RGB colour)\r\n" +
                "Requires both whole-image grayscale SSIM and the local RGB block comparison to pass; the final difference is the larger of the two scores. It checks overall structure and local colour together. Shift compensation is not supported.\r\n\r\n" +
                "Illustration example: screen for recoloured clothing, hair, or overlays while rejecting candidates whose overall structure is too different. It is stricter than using either comparison alone.";
        }
    }
}
