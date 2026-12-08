# AntiDupl `a_float` 修正說明

基準分支：`a_float`  
基準提交：`6ed02056afaaee17300585489a55d4d481ce06aa`

本次 ZIP 內含可直接覆蓋的完整原始碼檔案，目錄結構對應儲存庫根目錄。請勿只複製程式碼片段；將 ZIP 解壓後依相同路徑覆蓋，再提交至 `a_float`。

## 修正內容

### 1. SSIM、LocalColor、Hybrid 候選分組

原本 SSIM、LocalColor、Hybrid 都把所有圖片放在單一候選集合。現在依 4×4 灰階快速縮圖的平均值分組，搜尋時只掃描可通過必要條件的相鄰桶。

- **SSIM**：由 SSIM luminance term 推導平均亮度差上限。當忽略邊框、縮圖尺寸整除條件或位移補償使必要條件不成立時，自動退回完整候選集合。
- **LocalColor**：沿用演算法原有的 4×4 灰階快速門檻作為必要條件，並以該門檻建立安全候選桶。
- **Hybrid**：同時遵守 SSIM 平均亮度界限與既有快速灰階格門檻；條件不適用時退回完整候選集合。
- 沒有設定任意候選數量上限，也沒有使用近似最近鄰搜尋；符合原演算法門檻的配對不應因候選截斷而消失。
- **BlockSSIM** 保留完整候選掃描。其分數允許局部區域與其他區域有較大差異，目前不使用缺乏足夠收斂性的全圖平均亮度索引，以免犧牲局部變化辨識能力。

### 2. Alpha 通道納入比較

- 增加 64×64 Alpha 縮圖，從 BGRA／RGBA 解碼資料直接做面積平均；無 Alpha 的格式統一視為全不透明。
- 將 Alpha 局部區塊 RMS 差異加入共用差異函式，套用至 SquaredSum、SSIM、LocalColor、BlockSSIM、Hybrid。
- 旋轉、鏡像及位移補償會同步處理 Alpha 縮圖。
- Alpha 差異不再只影響像素雜湊，而是實際進入差異分數。

### 3. 快取資料庫版本

快取格式由 7 升至 8，新增 Alpha 縮圖資料。舊版本記錄不包含 Alpha，因此載入後會標記為未完成，必須重新解碼才可用於比對；避免把舊快取的未知 Alpha 當成全不透明。

### 4. 解碼記憶體預留

未知尺寸圖片的預留值不再固定為 544 MiB，而是依既有接受上限組成：

- 最大來源解碼資料：256 MiB
- 最大 Gray8 全尺寸緩衝：64 MiB
- 解碼器／中間處理額外空間：64 MiB

未知尺寸預留合計 384 MiB。已知尺寸仍使用像素數估算並受相同上限約束；原有影像尺寸、像素數與來源 stride 限制保留。

### 5. 回歸測試

`tests/native_algorithm_accuracy.cpp` 的 PNG 測試資料改為 RGBA，RGB-only 測試仍以 Alpha=255 產生；新增五種演算法的 Alpha-only 測試，確保 RGB 相同但局部 Alpha 不同時不會被判定為重複。

目前這項測試仍由 `A_RuntimeTest.yml` 編譯並執行，並已與 Runtime Safety、候選桶性質、大圖片記憶體壓力及快取格式契約檢查整合在同一條 workflow。詳細測試流程見下節及 `docs/RepairNotes-a_float-DeepRegression.md`。

## 本次完整替換檔案

| 儲存庫路徑 | 用途 |
|---|---|
| `src/AntiDupl/adConfig.h` | Alpha 資料大小常數、快取版本 8 |
| `src/AntiDupl/adPixelData.h` | Alpha 縮圖資料成員 |
| `src/AntiDupl/adPixelData.cpp` | Alpha 配置、複製、旋轉及鏡像 |
| `src/AntiDupl/adDataCollector.cpp` | Alpha 擷取、候選分組必要條件、記憶體預留 |
| `src/AntiDupl/adImageData.cpp` | ImageData 複製 Alpha 與填充狀態 |
| `src/AntiDupl/adFileStream.cpp` | Alpha 快取讀寫與舊版本重新解碼 |
| `src/AntiDupl/adImageComparer.h` | 比對器候選桶與 Alpha 差異介面 |
| `src/AntiDupl/adImageComparer.cpp` | 五種演算法共用 Alpha 差異及候選分組 |
| `tests/native_algorithm_accuracy.cpp` | RGBA 與 Alpha-only 回歸測試 |

## 整合式 GitHub Actions 測試流程

目前 `a_float` 使用單一 `.github/workflows/A_RuntimeTest.yml` 執行原生回歸測試，不再把深度回歸項目拆到另一個 workflow。流程在 `windows-2025` 上執行，推送至 `a_float` 時自動觸發，也支援 `workflow_dispatch`。

1. Checkout 本次被測試的精確 commit。
2. 等待 `A_CI.yml` 中相同 commit SHA 的 WinForms 建置成功。
3. 下載該次 WinForms Portable Artifact 一次，確認其中的 `AntiDupl.dll`、WinForms 執行檔及資源目錄。
4. 識別 x64 MSVC，編譯並執行四個原生 C++ 測試程式。
5. 執行快取格式 PowerShell 原始碼契約檢查。
6. 將各項測試 log 統一上傳。

| 測試項目 | 測試檔案 | 主要檢查範圍 |
|---|---|---|
| Algorithm Accuracy | `tests/native_algorithm_accuracy.cpp` | 五種演算法、Alpha 回歸、完整檔名篩選及 Refresh 後結果重建 |
| Runtime Safety | `tests/native_runtime_safety.cpp` | 搜尋取消、完整搜尋、無效圖片處理、Private Bytes 與資源清理 |
| Candidate Bucket Properties | `tests/native_candidate_bucket_properties.cpp` | SSIM／LocalColor／Hybrid 候選必要條件、完整掃描回退及 Alpha 位移縮放性質 |
| Large-image Memory Stress | `tests/native_memory_stress.cpp` | 兩張 3072×3072 BMP 的實際 DLL 搜尋、配對結果及 512 MiB Private Bytes 成長門檻 |
| Cache Format Contract | `tests/cache_format_contract.ps1` | 快取版本 8、Alpha 讀寫順序及 v7 以前資料重新解碼的原始碼契約 |

測試 log 分開產生，再上傳為 `AntiDupl-Native-Regression-Logs` Artifact，保留 14 天。原生測試程式以 C++17、`/W4`、`/WX` 等設定編譯；使用 DLL 的測試共用該次 WinForms Portable Artifact 中的 `AntiDupl.dll`。

### 測試範圍界線

- Candidate Bucket Properties 是候選半徑必要條件的數學／性質測試，不是完整掃描與快速掃描的端到端結果差分測試。
- Large-image Memory Stress 以兩張 BMP 測試圖片及 512 MiB Private Bytes 成長門檻執行；這不是所有格式、所有機器或所有圖片數量下的絕對記憶體保證。
- Cache Format Contract 是原始碼文字契約檢查，不是實際載入二進位 v7 快取檔的相容性測試。
- 固定產生的測試圖片不能取代大量真實圖片資料集的誤判率／漏判率評估，也不是 fuzzing 或長時間 soak test。

詳細測試案例、每項測試的限制及建置流程分工，請參考 `docs/RepairNotes-a_float-DeepRegression.md`。

## 驗證狀態

原始修正階段已完成檔案結構、括號配對、關鍵函式與快取讀寫路徑的靜態檢查。當時的工作環境沒有 Windows MSVC 建置環境，因此未宣稱已在該環境完成 Windows 編譯或原生測試執行。實際 Windows 編譯與測試結果應以 `a_float` 分支 GitHub Actions 對應 commit 的執行記錄為準；本文件不把測試設計描述等同於某次 Action 已通過。
