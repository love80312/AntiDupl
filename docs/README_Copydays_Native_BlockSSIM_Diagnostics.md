# AntiDupl Copydays Native BlockSSIM 區塊診斷（第二階段）

## 目的

這是獨立的測試擴充，不修改 AntiDupl 正式比對程式、正式 DLL、五種演算法的門檻、旋轉／鏡射判定或搜尋流程。

第二階段不再用 Pillow 重建圖像分數，而是：

1. 讀取先前成功的 Public Dataset Benchmark #8 報表。
2. 從同一份報表選出原先分析的 119 組配對（36 組 Native BlockSSIM 候選、85 組 Strong–Strong 同來源正例；其中包含原先沒有回傳的漏配）。
3. 以 AntiDupl 正式 `TDataCollector::Fill()` 解碼每張圖片，使用原生 SIMD 灰階轉換、正式縮圖流程，取得 `TPixelData::main` 的 32×32 灰階縮圖。
4. 直接呼叫正式 `adImageComparer.cpp` 中的 `CalculateSsimRegionDifference()` 與 `CalculateBlockSsimDifference()`，輸出每組配對、8 種方向、16 個區塊的 Native 分數。
5. 對 36 組已有 Native 回傳分數的配對，比較診斷程式的八方向最佳分數與原始 Native `reported_difference`，輸出校準誤差。

測試用 C++ 執行檔會把正式 `adImageComparer.cpp` 直接包含在獨立測試 Translation Unit，讓區塊分數呼叫原本的 static Native 函式。測試專案明確編譯其他 45 個 Native 原始檔，但排除 `AntiDupl.cpp`（DLL 匯出入口）及獨立包含的 `adImageComparer.cpp`，避免重複定義。它不會替換或覆蓋正式 `AntiDupl.dll`。

## 執行方式

1. 在 GitHub 切到 `a_float` 分支。
2. 開啟 Actions，選擇 **AntiDupl Copydays Native BlockSSIM Region Diagnostics**。
3. 按 **Run workflow**。
4. 保留預設參數：來源 Run ID `49478848405`，以及對應的 Benchmark #8 Artifact 名稱。

Workflow 會用倉庫固定的 vcpkg baseline 與 MSVC v145 編譯獨立診斷程式。這個新增的 C++ 專案第一次在 GitHub Windows runner 編譯時，仍可能暴露編譯／連結問題；ZIP 交付前已做靜態檢查，但沒有在 Windows/MSVC 環境完成實際編譯。若 Build 步驟失敗，請提供 Actions 網址和失敗 log，不要修改正式 Native 原始檔。

## 輸出 Artifact

Artifact 名稱格式：`AntiDupl-Copydays-Native-BlockSSIM-Diagnostics-<commit SHA>`，保留 7 天，只包含 CSV 與文字報告：

- `copydays_blockssim_native_regions.csv`：每組配對 × 8 個方向；包含 16 個 Native 區塊分數、加權平均、最差區塊、BlockSSIM 聚合值、PixelDifference / CRC 調整後分數，以及是否通過既有掃描門檻 50。
- `copydays_blockssim_native_pair_summary.csv`：最佳／次佳方向、最佳方向是否通過門檻 50、通過方向數、分數差距及與原始 Native 回傳分數的差異。
- `copydays_blockssim_native_image_index.csv`：涉及圖片的路徑、分組、尺寸、格式及對應 Original 參考圖路徑；不含圖像像素。
- `copydays_blockssim_native_validation.csv`：資料數量、Native 校準誤差及區塊聚合公式交叉驗證。
- `README_Native_BlockSSIM_Diagnostics.txt`：此次執行概要。

每組配對預計 8 列，總計 952 列；若來源報表資料量不同，選擇器會停止，不會靜默改用不同資料集。

## 圖片暫存與清除

Copydays Original + Strong 只下載／解壓縮到 GitHub-hosted runner 的 `$RUNNER_TEMP`。原圖、Native 縮圖、暫存使用者資料及舊報表 staging 目錄會在 Artifact 上傳前刪除。Artifact 只上傳 CSV / TXT，不上傳原圖、縮圖、聯絡表或像素陣列。Job 完成後 GitHub-hosted runner VM 會銷毀。

## 解讀限制

- 這份測試量測的是正式 Native 32×32 灰階縮圖上的 4×4 BlockSSIM 分數，不是完整候選搜尋回放。
- 119 組配對已由上一份 Native Benchmark / 標籤清單選定；診斷不重新判斷候選桶、門檻通過與否，也不會產生新的正式搜尋結果。
- 每列的 16 區塊分數與聚合值呼叫正式 Native 函式；`PixelDifference` 及 `TImageComparer_BlockSSIM::IsDuplPair` 也由正式 Native comparer 執行。每個方向會在既有掃描門檻 50 下輸出是否通過。門檻判定使用 CRC 加成前的 `pixel_difference`；`final_difference` 則包含 CRC 加成，對應結果報表。
- 這是根因分類關鍵：若 Strong–Strong 漏配有任一方向通過 Native `IsDuplPair` 門檻 50，卻未出現在原始 Native 搜尋報表，應再追候選搜尋／比較流程；若八個方向都未通過，代表正式 BlockSSIM 分數本身超過門檻，不能歸咎於候選搜尋桶。
- 輸出仍需以 36 組已知 Native 分數做校準，確認方向集合與分數一致。
- 原始結果的方向代碼可能因配對路徑排序而呈現反向旋轉；比較校準時以八個方向中的最小分數做方向無關比較。要判讀實際旋轉方向，還需同時參考影像 A/B 順序與分數差距。
- 不應只憑這份診斷更改正式演算法、門檻、區塊權重或方向判定。若校準不通過，先查明縮圖／方向／alpha／CRC 路徑差異。


## 編譯修正紀錄（Fix 1）

第一次 GitHub Actions 執行已在隔離 Native 診斷程式的 MSVC 編譯階段抓到兩個編譯錯誤：

1. `TImageData::path` 是 `TPath`，不是 `std::basic_string`；載入檔案時應使用 `image->path.Original().c_str()`。
2. `std::array<std::pair<...>, 2>` 的初始化大括號層級錯誤；改用兩個 `std::make_pair(...)` 明確初始化。

這兩項修正只涉及測試診斷程式，不改動正式 `src/` 或 BlockSSIM 計算邏輯。修正後仍須由 Windows/MSVC Actions 完成實際建置驗證。
