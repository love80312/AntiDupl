# AntiDupl Copydays BlockSSIM 區塊診斷擴充

## 目的

這是**新增的測試工作流程**，不修改正式比對程式、不改變門檻、不改旋轉／鏡射判定，也不取代既有 `A_PublicDatasetBenchmark.yml`。

它使用先前成功完成的 Native Copydays Benchmark 報表，集中分析：

- BlockSSIM 在掃描門檻 50 已回傳的所有配對。
- BlockSSIM `maximum_f1` operating point 的誤配。
- 所有 85 組 Strong–Strong 同源正例（包含原先沒有回傳的 83 組）。

每組配對會計算 8 種方向、每種方向的 16 個區塊分數、加權平均、最差區塊及 4×4 BlockSSIM 聚合分數。

## 重要的精度界線

這份診斷以 Pillow 重建 AntiDupl 的 256×256 灰階縮圖、連續三次 2×2 縮小到 32×32，以及 4×4 BlockSSIM 區塊公式。Pillow 的灰階轉換和重採樣不保證與 AntiDupl Native SIMD 管線逐像素完全一致。

因此報表會把診斷聚合分數與既有 Native 已回傳配對的分數對照，輸出 `copydays_blockssim_validation.csv`。若校準差異偏大，區塊分布只供定位線索，不可用來修改正式演算法或門檻。未回傳的配對沒有 Native 原始分數，不能把這份重建分數當成 Native 已驗證數值。

## 上傳檔案

將 ZIP 內的檔案依照原目錄放入 `a_float`：

- `.github/workflows/A_CopydaysBlockSSIMDiagnostics.yml`
- `tests/public_benchmark/analyze_copydays_blockssim_regions.py`
- `tests/public_benchmark/materialize_copydays_diagnostic_images.py`

這些都是新增檔案，不覆蓋現有程式。

## 執行

1. 在 GitHub 切到 `a_float` 分支。
2. 開啟 Actions，選擇 **AntiDupl Copydays BlockSSIM Region Diagnostics**。
3. 按 Run workflow。
4. 預設 `source_run_id=49478848405`，會讀取 2026-12-15 已完成的 Public Dataset Benchmark #8。
5. 預設 Artifact 名稱對應該次 Benchmark 的成功產物。

預設來源 Artifact ID 為 `16850990283`，預定於 2026-12-29 UTC 到期。若重新執行新的 Native Public Dataset Benchmark，請把 `source_run_id` 和 `source_artifact_name` 改成新 run 的值。

## 圖片暫存與刪除

工作流程會在 GitHub-hosted runner 的 `$RUNNER_TEMP` 下載及解壓縮 Copydays Original + Strong。完成計分後，會在上傳診斷 Artifact **之前**刪除整個暫存資料夾（包括下載的壓縮檔與解壓縮圖片），並檢查目錄確實不存在。

Artifact 只包含 CSV 與文字報告，不包含任何 Copydays 原圖、縮圖、聯絡表或圖片預覽。GitHub-hosted runner 的 VM 會在 Job 完成後自動銷毀。

## 輸出檔案

- `copydays_blockssim_regions.csv`：每一組配對 × 8 種方向；每列含 16 個區塊分數。
- `copydays_blockssim_pair_summary.csv`：每組配對最佳方向、次佳方向、分數差距、Native 參考分數及 Original 參考圖路徑。
- `copydays_blockssim_image_index.csv`：涉及圖片的相對路徑、分組、Original 參考圖路徑及關聯 Pair ID。
- `copydays_blockssim_validation.csv`：與現有 Native 回傳分數的校準誤差摘要。
- `README_診斷報告.txt`：本次資料量及重要精度警告。

## 本機檢視實際圖片

從官方 Copydays 頁面自行下載並解壓縮 Original + Strong 後，把診斷 Artifact 和資料集放在本機。執行：

```powershell
python -m pip install pillow
python tests\public_benchmark\materialize_copydays_diagnostic_images.py `
  --dataset-root "D:\Copydays\Copydays" `
  --image-index "D:\Reports\copydays_blockssim_image_index.csv" `
  --pair-summary "D:\Reports\copydays_blockssim_pair_summary.csv" `
  --output-dir "D:\Reports\Copydays_BlockSSIM_Images"
```

輸出資料夾會包含去重後的圖片副本、每張圖的 Original 參考圖，以及 `local_pair_review.csv`。腳本只處理你本機下載的圖片，不會把圖片上傳回 GitHub。

## 安全與權限

新工作流程僅要求 `contents: read` 和 `actions: read`。不建立分支、不 commit、不修改設定、不觸發其他 Workflow。這份 ZIP 不包含 Copydays 圖片。
