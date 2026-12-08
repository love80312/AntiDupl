# AntiDupl `a_float` 修正說明

基準分支：`a_float`  
基準提交：`6ed02056afaaee17300585489a55d4d481ce06aa`

本文件記錄候選分組、Alpha 比對、快取格式、記憶體預留及後續介面一致性修正。覆蓋 ZIP 的目錄結構應對應儲存庫根目錄；上傳時請依原始路徑覆蓋。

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

- 最大來源解碼資料：256 MiB。
- 最大 Gray8 全尺寸緩衝：64 MiB。
- 解碼器／中間處理額外空間：64 MiB。

未知尺寸預留合計 384 MiB。已知尺寸仍使用像素數估算並受相同上限約束；原有影像尺寸、像素數與來源 stride 限制保留。

### 5. 原生演算法回歸測試

`tests/native_algorithm_accuracy.cpp` 的 PNG 測試資料改為 RGBA，RGB-only 測試仍以 Alpha=255 產生；新增五種演算法的 Alpha-only 測試，確保 RGB 相同但局部 Alpha 不同時不會被判定為重複。

### 6. 主工具列演算法同步

主設定視窗已支援五種演算法，但舊版主工具列只列出 SquaredSum、SSIM、LocalColor。修正後主工具列選項與設定視窗共用相同的五種演算法清單，並使用對應的本地化名稱。切換語言時重新建立清單，且依演算法列舉值還原選取項，避免 BlockSSIM／Hybrid 顯示空白或選項索引錯位。

### 7. 狀態列文字適應

舊狀態列將 Total、Current、Selected 三欄固定為視窗寬度的三分之一，長翻譯文字或較大的數量可能被截斷。修正後使用內容自動尺寸、ToolStrip overflow 與完整文字 ToolTip；不再對三欄強制套用固定等分寬度。

### 8. 測試資料清理與 UI 版面契約

- 演算法測試的暫存資料會在測試 EXE 完全退出後由 workflow 重試清理，避免 DLL／engine 仍在程序內存活時立即刪除造成 Windows 檔案存取提示。
- 新增 `tests/ui_layout_contract.ps1`，檢查五種工具列演算法、本地化字串、設定說明換行、頁籤捲動、狀態列自動尺寸／overflow、長路徑水平捲軸及快捷鍵／欄位選擇捲動契約。
- 此 UI 測試是原始碼結構契約檢查，不宣稱取代 Windows 真實 DPI／解析度下的互動式畫面驗證。

## 本次覆蓋／新增檔案

| 儲存庫路徑 | 處理方式 | 用途 |
|---|---|---|
| `src/AntiDupl.NET.WinForms/GUIControl/MainToolStrip.cs` | 覆蓋 | 工具列列出五種實作演算法及本地化顯示 |
| `src/AntiDupl.NET.WinForms/GUIControl/MainStatusStrip.cs` | 覆蓋 | 狀態文字自動尺寸、ToolTip、overflow |
| `tests/ui_layout_contract.ps1` | 新增 | WinForms 版面原始碼契約檢查 |
| `.github/workflows/A_RuntimeTest.yml` | 覆蓋 | 執行 UI 契約測試，測試 EXE 退出後清理演算法 fixture |
| `README.md` | 覆蓋 | 更新測試流程與 UI 驗證範圍 |
| `docs/RepairNotes-a_float-DeepRegression.md` | 覆蓋 | 更新六類整合測試項目與限制 |
| `docs/RepairNotes-a_float.md` | 覆蓋 | 記錄本次介面一致性及測試修正 |

## 整合式 GitHub Actions 測試流程

`a_float` 使用單一 `.github/workflows/A_RuntimeTest.yml` 執行下列六類測試：

| 測試項目 | 測試檔案 | 主要檢查範圍 |
|---|---|---|
| Algorithm Accuracy | `tests/native_algorithm_accuracy.cpp` | 五種演算法、Alpha 回歸、完整檔名篩選及 Refresh 後結果重建 |
| Runtime Safety | `tests/native_runtime_safety.cpp` | 搜尋取消、完整搜尋、無效圖片處理、Private Bytes 與資源清理 |
| Candidate Bucket Properties | `tests/native_candidate_bucket_properties.cpp` | SSIM／LocalColor／Hybrid 候選必要條件、完整掃描回退及 Alpha 位移縮放性質 |
| Large-image Memory Stress | `tests/native_memory_stress.cpp` | 兩張 3072×3072 BMP 的實際 DLL 搜尋、配對結果及 512 MiB Private Bytes 成長門檻 |
| Cache Format Contract | `tests/cache_format_contract.ps1` | 快取版本 8、Alpha 讀寫順序及 v7 以前資料重新解碼的原始碼契約 |
| WinForms UI Layout Contracts | `tests/ui_layout_contract.ps1` | 演算法選單完整性、狀態列文字寬度、路徑與選項頁籤捲動契約 |

測試 Artifact 統一上傳為 `AntiDupl-Native-Regression-Logs`，保留 14 天。workflow 會等待 `A_CI.yml` 中相同 commit SHA 的建置成功，下載 WinForms Portable Artifact 一次，並使用其中同一份 `AntiDupl.dll` 執行原生測試。

### 測試範圍界線

- Candidate Bucket Properties 是候選必要條件的數學／性質測試，不是完整逐對掃描與快速候選掃描的端到端結果差分測試。
- 固定生成圖片不能取代大量真實圖片資料集的誤判率／漏判率評估。
- Large-image Memory Stress 使用兩張 BMP，不代表所有格式解碼器的記憶體上限。
- Cache Format Contract 是原始碼文字契約檢查，不是實際載入二進位舊版快取檔的遷移測試。
- UI Layout Contracts 是 UI 原始碼結構檢查，不是不同 Windows DPI／解析度的實際截圖驗證。

詳細測試案例與每項限制見 `docs/RepairNotes-a_float-DeepRegression.md`。

## 驗證狀態

本次覆蓋檔案需以 `a_float` 分支 GitHub Actions 的實際執行結果確認 Windows 建置、C++ 回歸、PowerShell 契約檢查。靜態檢查或本文件中的測試設計描述，不應當作已通過某次 Action 的證明。
