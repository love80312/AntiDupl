# AntiDupl `a_float`：整合式回歸測試紀錄

目標分支：`a_float`  
對應工作流程：`.github/workflows/A_RuntimeTest.yml`  
測試平台：GitHub Actions `windows-2025`  
被測建置：`A_CI.yml` 建置的同一提交 WinForms Portable Artifact

本文件記錄單一整合式回歸測試流程。候選桶、記憶體壓力、快取格式及 WinForms UI 版面契約檢查都集中在 `A_RuntimeTest.yml`，不再使用獨立的 `A_DeepRegressionTest.yml`。此 workflow 不編譯舊版／替代介面，也不會改動正式演算法門檻。

## 1. 單一 Workflow 執行流程

`A_RuntimeTest.yml` 支援推送至 `a_float` 自動執行及 `workflow_dispatch` 手動觸發。所有步驟都在單一 `native-tests` job 執行：

1. Checkout 本次被測試的精確 commit SHA。
2. 透過 GitHub Actions API 等待 `A_CI.yml` 中相同 `head_sha` 的 WinForms 建置成功；若建置失敗，不執行原生 DLL 測試。
3. 依 `src/version.txt` 組成 Artifact 名稱，下載同一次 WinForms Portable Artifact 一次。
4. 確認便攜版資料夾包含 `AntiDupl.dll`、`AntiDupl.NET.WinForms.exe` 與 `data/resources`。
5. 識別 x64 MSVC，編譯並執行原生測試程式。
6. 執行快取格式與 WinForms UI 版面契約 PowerShell 測試。
7. 將各項 log 統一上傳為 `AntiDupl-Native-Regression-Logs`，保留 14 天。

依賴 Portable Artifact 與 MSVC 的測試會在前置條件成功後執行。快取格式及 UI 版面契約檢查各自有執行條件，因此即使前面原生測試失敗，仍能盡量留下其他檢查結果。

## 2. 六類測試項目

### 2.1 Native Algorithm Accuracy

來源：`tests/native_algorithm_accuracy.cpp`

透過實際 `AntiDupl.dll` 執行程式產生的 BMP／PNG 測試圖片，涵蓋：

- `SquaredSum`、`SSIM`、`LocalColor`、`BlockSSIM` 與 `Hybrid` 五種內建演算法。
- RGB 相同但 Alpha 不同的情境，以及局部透明區域、Alpha 漸層、單一 Alpha 階差等回歸案例。
- 完整檔名篩選條件。
- `Refresh results` 後重新套用檔名條件，並檢查群組及圖片資訊是否正確重建。

**範圍界線：**這是固定生成圖片的演算法功能回歸，不取代大量真實圖片資料集的 Precision、Recall、誤判率與漏判率評估。尤其尚未以真實圖庫比較完整逐對掃描與快速候選桶的端到端結果差異。

測試程式會在 DLL／engine 存活期間嘗試清理暫存資料；若 Windows 尚有影像或快取 handle，workflow 會在測試 EXE 完全退出後再重試清理。最終清理失敗會使該步驟失敗，不會當作通過。

### 2.2 Native Runtime Safety

來源：`tests/native_runtime_safety.cpp`

透過實際 DLL 及測試圖片檢查：

- 搜尋期間取消操作，並檢查取消狀態與收集進度。
- 有效圖片的完整搜尋、收集及配對結果。
- 無效／損壞 BMP 的處理及 defect 統計。
- 多輪 engine 生命週期中的 Private Bytes 變化。
- Engine 與 DLL 關閉後清除測試資料夾；清理失敗會讓測試失敗。

這些案例主要覆蓋搜尋取消、完成、無效圖片及資源生命週期，不是長時間 soak test，也不是所有格式的錯誤輸入測試。

### 2.3 Candidate Bucket Properties

來源：`tests/native_candidate_bucket_properties.cpp`

直接呼叫候選桶共用 helper，檢查候選搜尋必要條件與回退行為，包括：

- 灰階常數圖片及隨機圖片組合的 SSIM 平均值搜尋半徑界限。
- 多組 SSIM 門檻與不同縮圖尺寸。
- LocalColor 每格快速門檻的必要條件。
- Hybrid 交集搜尋界限。
- 忽略邊框、位移補償、不支援縮圖尺寸及 100% 門檻等不適用條件下，退回完整掃描。
- 旋轉／鏡像前後快速平均索引一致性。
- Alpha 縮圖位移縮放的正負方向取整與零來源尺寸保護。

**範圍界線：**這是候選桶半徑的數學／性質測試，不是把正式 DLL 的完整逐對掃描與快速候選掃描分別執行，再對兩份完整結果集合逐項比對的端到端差分測試。因此不能據此宣稱所有真實資料集都已獲得完整等價證明。

### 2.4 Large-image Memory Stress

來源：`tests/native_memory_stress.cpp`

- 產生兩張 3072 × 3072 BMP，交由便攜版 DLL 實際搜尋。
- 確認兩張圖片均完成收集，且產生預期的重複配對。
- 取樣程序 Private Bytes，檢查搜尋期間相對基準值的成長是否超過 512 MiB。
- 測試結束後釋放 engine／DLL，並清除測試資料。

512 MiB 是這項 CI 壓力測試的成長門檻，不是所有電腦、圖片格式、解析度、解碼器或同時搜尋數量下的絕對記憶體保證。測試使用 BMP，不等同 AVIF、HEIF、JXL、PSD 等解碼器壓力測試。

### 2.5 Cache Format Contract

來源：`tests/cache_format_contract.ps1`

檢查原始碼契約：

- 快取 `FILE_VERSION` 維持為 8。
- 版本 8 讀取時載入 Alpha thumbnail。
- 版本 7 及更舊資料要求重新解碼。
- 新快取資料依序寫入 color thumbnail 與 Alpha thumbnail。

**範圍界線：**這是原始碼契約檢查，不是直接載入真實二進位 v7 快取檔的相容性測試，也不能代替實際快取檔 round-trip 測試。

### 2.6 WinForms UI Layout Contracts

來源：`tests/ui_layout_contract.ps1`

此測試不啟動 WinForms 視窗，而是檢查 UI 原始碼中的必要版面契約，防止已發現的結構性問題回歸：

- 主工具列必須列出 `SquaredSum`、`SSIM`、`LocalColor`、`BlockSSIM`、`Hybrid` 五種已實作演算法，並為 Block SSIM／Hybrid 使用本地化字串。
- 設定視窗的演算法說明必須依頁籤可用寬度換行，選項內容維持可捲動。
- 狀態列不可再把三個標籤固定成視窗寬度的三分之一；標籤採內容自動尺寸，並保留 ToolTip 與 overflow 存取方式。
- 路徑清單必須提供水平捲軸，路徑視窗依按鈕文字及路徑調整寬度。
- 快捷鍵與欄位選擇視窗須保留垂直捲動能力。

**範圍界線：**這是 source-layout contract test，不會建立真實螢幕截圖，也不會直接驗證 Windows 100%、125%、150%、200% DPI 下所有文字的實際像素邊界。最終視覺確認仍需在 Windows 實際啟動，並使用不同解析度／DPI 檢查。

## 3. Log 與 Artifact

Workflow 產生以下 log：

- `algorithm-accuracy.log`
- `runtime-safety.log`
- `candidate-bucket-properties.log`
- `large-image-memory.log`
- `cache-format-contract.log`
- `ui-layout-contract.log`

上傳 Artifact：`AntiDupl-Native-Regression-Logs`，保留 14 天。若建置 Artifact 或 MSVC 前置條件未就緒，依賴它們的原生測試不會執行；快取與 UI 版面契約檢查有獨立執行條件。

## 4. 與建置流程分工

- `A_CI.yml`：建置原生 `AntiDupl.vcxproj`、發佈 WinForms 專案，並封裝及上傳 WinForms Portable Artifact。
- `A_RuntimeTest.yml`：等待相同 commit 的建置成功、下載 Artifact 一次，執行原生回歸與 UI 版面契約檢查，最後上傳 log。

本流程不建置 WPF、Deep 或 ONNX 專案，也不代表這些專案已通過 CI 編譯。

## 5. 測試範圍與未涵蓋事項

目前測試提高了演算法 Alpha 回歸、候選桶必要條件、搜尋生命週期、大型 BMP 記憶體壓力、快取格式契約及 UI 原始碼版面契約的可檢查性，但仍有明確界線：

- Candidate Bucket Properties 不是完整逐對掃描與快速掃描的端到端結果差分測試。
- 固定生成圖片不能代表所有真實圖片內容及格式組合。
- Cache Format Contract 不是二進位舊版快取檔的實際遷移測試。
- Large-image Memory Stress 使用 BMP，不代表所有格式解碼器的記憶體上限已驗證。
- UI Layout Contracts 不等於在真實 Windows DPI／解析度上完成視覺截圖驗證。
- 目前流程不是 fuzzing、長時間 soak test 或硬體耐久測試。

後續若要再提高準確性與穩定性，應優先增加可重現的真實圖片配對資料集、完整掃描與快速掃描的結果差分測試、舊版二進位快取 fixture，以及多 DPI 的互動式 UI 截圖驗證。新增測試仍應保持正式比對器與測試 helper 共用必要條件，避免測試公式與正式程式分岔。
