# AntiDupl a_float：準確性與穩定性第二階段修正

基準分支：`a_float`  
基準提交：`7d8bc5e35e51348d37463ba5e34c39f7aba0f73f`  
套件用途：完整覆蓋本輪修改的檔案；不是完整 repository clone。

## 本輪修正

### 1. Alpha 位移取整

舊的基底 `TImageComparer::ShiftedDifference` 使用 `floor(value - 0.5)` 處理負方向位移。當縮圖偏移恰好是整數時，負向偏移會多移一個 Alpha 縮圖像素，進而造成錯誤差異，並可能在重疊區邊界讀取錯誤的 Alpha 像素。

本輪將有號位移轉換集中到 `CandidateScaleShiftToThumbnail`，使用整數運算、四捨五入且正負方向一致。SquaredSum 基底、SSIM 與 BlockSSIM 的位移比較共用此函式。

Alpha 區塊比較另外增加保守條件：若忽略邊框後沒有任何完整的 4x4 區塊可供比較，回報最大差異，不再把「沒有比較資料」誤認為「Alpha 完全相同」。

### 2. 候選分組共用實作與性質測試

`adCandidateBucket.h` 將快取平均索引、SSIM 平均值搜尋半徑、LocalColor 快速格門檻、Hybrid 交集半徑，以及 Alpha 位移縮放集中管理。

正式 `adImageComparer.cpp` 與 `native_candidate_bucket_properties.cpp` 呼叫同一份函式，降低測試公式與正式程式逐漸分岔的風險。性質測試包含：

- 灰階常數圖片的 SSIM 全組合檢查。
- 32、64、128 縮圖邊長的固定與隨機像素組合。
- 多組 SSIM 門檻的必要條件檢查。
- LocalColor 每格門檻與 Hybrid 交集條件。
- 位移、忽略邊框、不支援尺寸與 100% 門檻的完整候選回退。
- 旋轉與鏡像不改變快速平均索引。
- Alpha 縮圖正負位移取整與零來源尺寸保護。

這是候選半徑必要條件的數學／性質測試；不是將 DLL 的完整逐對掃描與快速掃描分別執行後比較兩份結果的端到端測試。後者仍可作為更大規模測試資料集的延伸。

### 3. Alpha 透明度回歸測試

`native_algorithm_accuracy.cpp` 在五種演算法中補入半透明局部區域、全寬 Alpha 漸層、單一 Alpha 階差，以及忽略邊框內 Alpha 改變等案例。另加入負方向位移的透明條紋案例，專門覆蓋原先的負向取整問題。

這些案例會由既有 `A_RuntimeTest.yml` 編譯及執行。

### 4. 大圖片記憶體壓力測試

新增 `native_memory_stress.cpp`，透過實際便攜版 DLL 搜尋兩張 3072×3072 BMP，設定兩個解碼工作執行緒，取樣程序 Private Bytes 峰值，並檢查完整收集及重複配對結果。記憶體成長上限設為 512 MiB；這是 CI 壓力測試門檻，不代表所有機器或所有圖片格式的絕對記憶體保證。

### 5. 快取版本 8 契約檢查

新增 `cache_format_contract.ps1`，檢查版本 8、Alpha 縮圖讀寫順序，以及版本 7 與更舊資料載入時必須將 `filled` 設為 false 並重新解碼。

此項為原始碼契約檢查，並非直接載入真實二進位 v7 快取檔的相容性測試。這項界線會在 CI 輸出中明確標示。

### 6. Runtime Safety 測試清理

`native_runtime_safety.cpp` 在引擎釋放及 DLL 卸載後，以有限次數重試刪除測試資料夾。若重試後仍無法刪除，測試會失敗並列出路徑，不再只輸出非致命 NOTICE。

## 覆蓋方式

將 ZIP 解壓縮到 repository 根目錄，依照 `UPLOAD_MANIFEST.md` 的路徑逐一覆蓋／新增檔案。不要把 ZIP 內的目錄整包改名。

本輪沒有直接修改 GitHub repository。上傳後，`A_CI.yml`、既有 `A_RuntimeTest.yml` 與新增 `A_DeepRegressionTest.yml` 會在 `a_float` 分支執行。

## 本次本機驗證

- `native_candidate_bucket_properties.cpp`：GCC C++17 `-Wall -Wextra -Werror` 編譯及執行通過。
- `A_DeepRegressionTest.yml`：以 YAML parser 載入成功。
- 快取契約檢查的四項 regex 條件：對目前 `a_float` 原始碼均符合。
- Alpha 位移共用函式：正式比對器的三組 x/y 位移呼叫均改用共同 helper。

本機環境不是 Windows/MSVC，故 Windows DLL、WinForms、Alpha 端到端案例及大圖片 Private Bytes 測試仍須以 GitHub Actions 的實際結果為準。這份套件不宣稱這些 Windows 測試已在本機執行。
