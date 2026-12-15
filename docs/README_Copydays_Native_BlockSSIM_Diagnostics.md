# AntiDupl Copydays Native BlockSSIM 區塊診斷（完整正例版）

## 目的與安全範圍

這是獨立的測試擴充，不修改 AntiDupl 正式比對程式、正式 DLL、五種演算法的門檻、旋轉／鏡射判定或搜尋流程。這一版補齊前次 119 組診斷缺少的 Original–Strong 正例，目的是讓 Native 計分結果可以直接區分「分數門檻未通過」與「搜尋時沒有回傳」。

**本版預期選取 327 組配對：**

| 配對類別 | 數量 | 納入方式 |
|---|---:|---|
| Original–Strong 同來源正例 | 229 | 每張 Strong 與其唯一 Original 參考圖配對 |
| Strong–Strong 同來源正例 | 85 | 同一來源群組內所有 Strong 兩兩配對 |
| Native 掃描回傳的不同來源負例 | 13 | 沿用 Benchmark #8 已回傳的所有負例候選 |
| **合計** | **327** | 314 組完整正例 + 13 組 Native 負例候選 |

其中 13 組負例包含 12 組低於原 maximum-F1 操作點的 false positives，以及 1 組仍低於掃描上限 50、但高於 maximum-F1 門檻的候選。這 13 組不是完整負例母體，因此不能拿來計算完整 specificity 或宣稱整體誤判率。

## Native 計算方式

1. 讀取先前成功的 Public Dataset Benchmark #8 報表，沿用已驗證的 386 張 Copydays Original + Strong 清單。
2. 選出全部 314 組同來源正例，以及原 Native BlockSSIM 門檻 50 掃描回傳的 13 組不同來源負例。
3. 以 AntiDupl 正式 `TDataCollector::Fill()` 解碼 386 張圖片，使用正式 SIMD 灰階轉換與縮圖流程，取得 `TPixelData::main` 的 32×32 灰階縮圖。
4. 直接呼叫正式 `adImageComparer.cpp` 的 `CalculateSsimRegionDifference()` 與 `CalculateBlockSsimDifference()`，對每組配對計算 8 種方向 × 16 個區塊。
5. 每個方向另外呼叫正式 `TImageComparer_BlockSSIM::IsDuplPair()`，記錄既有掃描門檻 50 的實際通過狀態。
6. 對 36 組原 Native 回傳候選，將診斷最佳方向的 Native 分數與原始 `reported_difference` 逐組校準。

預期產出：327 組配對、2,616 個方向列、41,856 個區塊分數。Native 執行檔會檢查這些基準數量；若來源報表或資料集不符合基準，會直接失敗，不會靜默產生不完整報告。

測試用 C++ 執行檔將正式 `adImageComparer.cpp` 直接包含在獨立測試 Translation Unit，讓分數呼叫原本的 static Native 函式。測試專案排除獨立包含的 `adImageComparer.cpp`，避免重複定義；它不會替換或覆蓋正式 `AntiDupl.dll`。

## 自動執行

此 Workflow 已設定 `push` 自動觸發，只監看 `a_float` 分支及相關檔案：

- `.github/workflows/A_CopydaysNativeBlockSSIMDiagnostics.yml`
- `tests/public_benchmark/native_diagnostics/**`
- `tests/public_benchmark/select_copydays_native_diagnostic_pairs.py`
- `tests/public_benchmark/prepare_public_benchmarks.py`
- `src/AntiDupl/**`
- `src/Prop.props`、`src/vcpkg.json`

上傳本套件後，相關檔案的 push 會自動啟動測試，不必再進 Actions 手動點選。自動執行沿用 Public Dataset Benchmark #8：Run ID `49478848405`，Artifact `AntiDupl-Public-Dataset-Benchmark-0db9d834e3a662c617b1cead3edce1236ca398be`，不重跑五種演算法公開資料集基準。

`workflow_dispatch` 手動觸發仍保留作為備用，只有要改用其他 Benchmark Artifact 時才需要使用。

## Artifact 報告

Artifact 名稱格式：`AntiDupl-Copydays-Native-BlockSSIM-Diagnostics-<commit SHA>`，保留 7 天，只包含 CSV 與文字報告：

- `copydays_blockssim_native_regions.csv`：每組配對 × 8 方向；含 16 個 Native 區塊分數、加權平均、最差區塊、BlockSSIM 聚合值、PixelDifference／CRC 調整後分數與門檻 50 通過狀態。
- `copydays_blockssim_native_pair_summary.csv`：每組最佳／次佳方向、最佳方向是否通過門檻、通過方向數、差距及 Native 校準誤差。
- `copydays_blockssim_native_image_index.csv`：386 張圖片的相對路徑、分組、尺寸、格式及 Original 參考路徑；不含任何像素資料。
- `copydays_blockssim_native_validation.csv`：Original–Strong、Strong–Strong、所有正例、Native 負例候選與 maximum-F1 誤配的 pass/fail 計數，以及 36 組 Native 分數校準結果。
- `README_Native_BlockSSIM_Diagnostics.txt`：本次資料量、方向數及區塊數摘要。

GitHub Actions 執行頁也會顯示主要摘要，不需要先下載 Artifact 才能知道 229 組 Original–Strong 有幾組通過門檻 50。

## 暫存圖片與隱私

Copydays Original + Strong 僅下載／解壓縮到 GitHub-hosted runner 的 `$RUNNER_TEMP`。原圖、Native 縮圖、暫存使用者資料、來源報表 staging 與配對清單會在 Artifact 上傳前刪除。Artifact 只上傳 CSV／TXT，不上傳原圖、縮圖、聯絡表或像素陣列。Job 完成後 GitHub-hosted runner VM 會銷毀。

## 解讀方式與限制

- `Original–Strong` 與 `Strong–Strong` 的 ground-truth 正例是按資料集 group ID 建立，不是以圖像語意相似度人工標記。
- 若未出現在原始掃描結果的正例，在完整 Native `IsDuplPair()` 診斷中有任一方向通過 50，便要追查搜尋／比較流程（例如實際搜尋路徑、圖片索引或候選提交流程），不能只歸咎於 SSIM 分數。
- 若八個方向都未通過 50，表示這組正例在現行 Native BlockSSIM 分數上未通過既有門檻。這仍不代表應立即降低門檻；必須同時評估負例通過量及誤判風險。
- 13 組不同來源負例只取自原本 Native 掃描回傳候選，並非全量負例。它們適合用來檢查已知誤配的區塊形態，不足以估計完整誤判率或重新校準門檻。
- 每列 16 個區塊分數與聚合值呼叫正式 Native 函式；`PixelDifference` 及 `TImageComparer_BlockSSIM::IsDuplPair` 也由正式 Native comparer 執行。
- 36 組已有 Native 回傳分數的配對用於校準。Native transform 可能因結果路徑排序而反轉 90／270 度方向，校準採八方向最小分數的方向無關比較。
- 不應只憑這份 Copydays 診斷更改正式演算法、門檻、區塊權重或方向判定。若校準不通過，先查明縮圖、方向、alpha、CRC 或 Native API 路徑差異。

## 前次結果與本次擴充

前次 119 組版本已證明 36 組原 Native 候選的分數與正式 Native 完全一致，但只診斷了 85 組 Strong–Strong 正例，漏掉 229 組 Original–Strong 中未被原 Native 搜尋回傳的配對。本版將這 229 組全部加入，因此可以直接統計 314 組完整同來源正例在八種方向下的 Native threshold-50 通過數。

**本版仍只擴充診斷，不修改正式演算法或門檻。**
