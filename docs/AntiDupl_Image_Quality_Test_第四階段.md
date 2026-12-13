# AntiDupl 圖片品質測試與候選偵測：第四階段

## 本階段定位

本階段是**原生解析度實驗量測**，不是把新判定規則直接投入一般圖片搜尋。第三階段資料集的結果顯示，現行模糊偵測對非中央局部模糊的召回率不足；現行 8×8 區塊效應分數也無法穩定辨識人工植入的邊界控制，且像素畫會造成誤判。這些問題不適合只靠降低門檻處理。

本階段新增兩組候選量測，並由 GitHub Actions 直接呼叫原生 DLL，在原始解析度圖片上取得結果：

1. **3×3 空間模糊候選分數**：把原圖分成九個不重疊區域，沿用既有多尺度二階導數直方圖計算每區模糊半徑，再以最高區域與區域中位數的差距判斷是否存在局部集中訊號。
2. **4／8／16 像素相鄰相位區塊分數**：對水平、垂直邊緣能量分別量測不同週期的相鄰相位峰值，最後仍取兩個方向較低的分數。此分數僅用於分布觀察，不設正式警示門檻。

診斷匯出使用與正式收集器相同的灰階轉換與透明像素白底合成處理，避免把全透明像素底下未顯示的 RGB 值錯當成邊緣或紋理。

## 正式搜尋流程保護範圍

本階段**沒有**變更以下項目：

- `TDataCollector::FillPixelData` 的正式品質量測呼叫路徑。
- 正式模糊門檻 4、區塊效應門檻 10。
- 現行全圖加中央區域模糊分數的正式結果。
- 現行 8×8 區塊效應分數與水平／垂直取低值規則。
- 重複圖片相似度、旋轉／鏡像判斷、候選分組及差異區域演算法。
- 正式搜尋既有的 JPEG／PNG／WebP 容器驗證規則、解碼記憶體額度算法、解碼併行限制及快取版本；本次只讓診斷 API 共用既有預留器，不調整正式搜尋政策。

`DetectSpatialCandidate` 與 `ComputeAdjacentPhaseBlockinessScore` 不應出現在一般搜尋資料收集器的呼叫路徑。第四階段新增的 `adLoadImageQualityDiagnosticsW` 是供測試程式動態呼叫的診斷匯出，不會由 WinForms 一般搜尋流程呼叫。

本次安全修正讓診斷匯出在呼叫 `TImage::Load(fileName, ...)` 前，先取得正式收集器共用的 `ReserveDecodeBytes` 全域預留額度。因為這個 API 在解碼前沒有 `TImageData` 尺寸資訊，會沿用 `EstimateDecodeBytes(NULL)` 的保守未知尺寸額度（384 MiB）；額度由 RAII guard 持有至解碼、灰階轉換及診斷量測結束，所有正常返回路徑都會釋放。原本解碼後的 32768 邊長、64 MP 及 256 MiB source stride 上限仍保留。

這項修正使診斷解碼不再繞過正式搜尋的全域解碼工作集預留計數器，但它不是解碼器格式標頭的預解析器：尺寸上限仍是在解碼後確認，因此不能宣稱能在所有解碼器內部配置發生前拒絕每一種惡意尺寸標頭。它的作用是讓診斷呼叫納入既有的併行工作集預算，並保留解碼後的尺寸檢查。

## 候選計算方式與限制

### 空間模糊

- 最低輸入尺寸為 192×192，避免每個區域太小而缺少有效多尺度資訊。
- 將影像等分為 3×3 區域；每個區域仍使用既有 `DetectSingle` 直方圖、動態範圍檢查及半徑估計。
- CSV 同時保留九區最高分數、九區中位數，以及候選分數。最高區域分數必須同時高於中位數至少 1.0，並且大於中位數的 1.5 倍，才回傳局部模糊候選分數；否則候選分數回傳 0。
- 即使未達候選條件，最高區域分數與中位數仍會保留在 CSV，供分析究竟是局部差異太小，或各區域都同樣模糊。
- 此設計刻意尋找與周遭區域明顯不同的局部模糊，不取代正式全圖模糊分數。若整張圖均勻模糊，應由原本全圖偵測器處理。
- 私有 `DetectSingle` 是現有正式 lambda 計算內容的獨立副本，供空間區域掃描共用；正式 `Detect()` 本體與 lambda 保持第三階段原樣。未來若修改模糊直方圖公式，必須同步檢查這兩處，避免正式與實驗分數分歧。
- 九次區域量測是序列執行，會增加區域初始化／直方圖建立成本；`elapsed_ms` 包含 DLL 讀檔、解碼、灰階轉換及兩種候選計算，並非單獨的模糊計算時間。

### 相鄰相位區塊分數

- 分別計算 4、8、16 像素週期的相位能量。
- 將相鄰相位能量合併，取最高相鄰對與相位對中位數的相對差距。
- CSV 分別輸出水平邊界（`GetAbsDyRowSums`）與垂直邊界（`GetAbsDxColSums`）分數，並另列兩方向取低值，便於比較既有正式規則。
- 像素畫、文字、網格、建築窗格等自然內容也可能具有週期邊緣，因此本分數只輸出原始分數，不以任意門檻宣告正負。

## Actions 產物

`AntiDupl-Image-Quality-Measurement-Results` 會同時包含：

- `image-quality-measurements.csv`：正式搜尋目前使用的模糊／區塊分數與既有門檻預測，作為基準。
- `experimental-image-quality-diagnostics.csv`：空間模糊候選及九區最高／中位數分數、4／8／16 相鄰相位的水平／垂直分數、兩方向取低值，以及每張圖片的總診斷耗時。
- 對應兩份 CSV 的原生執行 log。

診斷 CSV 只處理 manifest 中 `container_truth=valid` 的圖片。損壞容器仍由既有測試處理，不會交給影像品質分數比較。

## 判讀方式

### 空間模糊候選

- 依 `case_id` 將此 CSV 與 `image-quality-measurements.csv` 合併，先比較原本 `blur_score` 與 `spatial_blur_candidate_score`，再用 `spatial_blur_strongest_tile_score` 和 `spatial_blur_median_tile_score` 了解未觸發候選條件的原因；特別檢查 16 張非中央局部模糊正例是否有更多被候選分數抓到。
- 同時查看 `negative_depth_of_field`、`negative_low_contrast` 及原有格線、像素畫、文字負例，不能只看召回率。
- 新候選雖以 4.0 作為暫時對照欄位的顯示值，但這不是已校準的正式門檻；需同時檢查原始分數與誤判案例。

### 相鄰相位區塊分數

- 分組查看 `blockiness_truth=positive`、`negative` 及 `observe` 的 4／8／16 分數分布。
- 同時看各方向原始分數與 `phase*_conservative_min_score`，尤其查看水平／垂直單方向人工控制有沒有被另一方向的低值壓掉。
- 尤其檢查 `negative_pixel_art`、`negative_grid_8px`、`negative_text_page`，防止新週期訊號只是放大規則圖案。
- 目前不把分數轉成正式預測，不調整 threshold 10，也不改變現行正式區塊效應演算法。

### 整體效能

- `elapsed_ms` 是整段診斷工作時間，應按格式、尺寸及來源檢查中位數與高分位數，不能把 Actions 雲端 CPU 的時間直接當成 i3-4130 的實機效能。

## 尚未完成

- 本階段不提供正式內容瑕疵分類器；壞點群、條紋、缺失區域、馬賽克及重複區塊仍只有資料集標籤。
- 尚未在使用者 i3-4130 實機測量新增診斷的 CPU 成本。
- 在新資料的正負例分布與自然影像負例充分驗證前，不將候選分數併入正式缺陷判定。

## 覆蓋檔案

ZIP 以專案根目錄為基準，保留原始相對路徑：

- `src/AntiDupl/adBlurringDetector.cpp`（完整替換；診斷 API 解碼前先預留共用額度）
- `src/AntiDupl/adDataCollector.cpp`（完整替換；提供正式解碼預留器的診斷介面）
- `src/AntiDupl/adDataCollector.h`（完整替換；宣告診斷預留／釋放介面）
- `src/AntiDupl/adBlurringDetector.h`（完整替換）
- `src/AntiDupl/adBlockinessMetrics.h`（完整替換）
- `.github/workflows/A_ImageQualityTest.yml`（完整替換；新增來源契約測試步驟）
- `tests/image_quality_diagnostics_memory_contract.ps1`（新增；驗證解碼前預留順序與 RAII 釋放）
- `tests/image_quality_dataset_contract.ps1`（完整替換）
- `tests/native_image_quality_diagnostics.cpp`（新增）
- `docs/AntiDupl_Image_Quality_Test_第四階段.md`（新增）

本次修正沒有變更正式模糊／區塊效應分數、門檻、圖片相似度或旋轉判斷。此工作環境未執行 Windows/MSVC 編譯、原生 DLL 執行或 GitHub Actions；覆蓋後需由 `a_float` Actions 驗證編譯、來源契約及現有原生迴歸。完成前不宣稱編譯或 Actions 已通過。
