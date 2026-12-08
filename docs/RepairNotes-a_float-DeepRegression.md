# AntiDupl `a_float`：整合式原生回歸測試紀錄

目標分支：`a_float`  
本文件對應工作流程：`.github/workflows/A_RuntimeTest.yml`  
測試平台：GitHub Actions `windows-2025`  
測試入口：`A_CI.yml` 建置的同一提交 WinForms Portable Artifact

本文件記錄目前採用的單一原生回歸測試流程。候選桶、記憶體壓力與快取格式檢查已整合進 `A_RuntimeTest.yml`，不再需要獨立的 `A_DeepRegressionTest.yml`。本文件只描述測試流程與測試界線；不修改任何 workflow。

## 1. 單一 Workflow 的執行方式

`A_RuntimeTest.yml` 支援：

- 推送至 `a_float` 分支時自動執行。
- `workflow_dispatch` 手動觸發。

流程在單一 `native-tests` job 中完成，避免分開 workflow 重複等待及下載同一份建置產物：

1. Checkout 本次被測試的精確 commit SHA。
2. 透過 GitHub Actions API 等待 `A_CI.yml` 中 `head_sha` 相同的 WinForms 建置完成；若該次建置失敗，不開始原生 DLL 測試。
3. 依 `src/version.txt` 組成 Artifact 名稱，下載該次 WinForms Portable Artifact 一次，供所有原生測試共用。
4. 確認便攜版資料夾同時包含 `AntiDupl.dll`、`AntiDupl.NET.WinForms.exe`，並確認 `data/resources` 存在。
5. 使用 Visual Studio x64 MSVC 工具鏈編譯原生測試程式。
6. 逐項執行測試並產生分開的 log。
7. 即使其中一項測試失敗，其他符合執行條件的測試仍會繼續；最後統一上傳已產生的 log。

原生 C++ 測試使用 C++17、`/EHsc`、`/O2`、`/W4`、`/WX` 編譯。使用 DLL 的測試會載入同一次 WinForms Portable Artifact 內的 `AntiDupl.dll`，不會另行編譯另一份 DLL 作為被測對象。

## 2. 五類測試項目

### 2.1 Native Algorithm Accuracy

來源：`tests/native_algorithm_accuracy.cpp`

透過實際 `AntiDupl.dll` 執行程式產生的 BMP／PNG 測試圖片，涵蓋：

- `SquaredSum`、`SSIM`、`LocalColor`、`BlockSSIM` 與 `Hybrid` 五種內建演算法。
- RGB 相同但 Alpha 不同的測試情境，以及局部透明區域、Alpha 漸層、單一 Alpha 階差等回歸案例。
- 完整檔名篩選條件。
- `Refresh results` 後重新套用檔名條件，並檢查群組及圖片資訊是否重建正確。

這是由固定測試圖組成的演算法功能回歸，不取代大量真實圖片資料集的 precision／recall、誤判率及漏判率評估。

### 2.2 Native Runtime Safety

來源：`tests/native_runtime_safety.cpp`

透過實際 DLL 及測試圖片檢查：

- 搜尋期間取消操作；測試會檢查取消狀態與收集進度，而不是只確認 API 有返回。
- 有效圖片的完整搜尋、收集及配對結果。
- 無效／損壞 BMP 的處理及 defect 統計。
- 多輪 engine 生命週期中的 Private Bytes 變化。
- Engine 與 DLL 關閉後清除測試資料夾；清除失敗會讓測試失敗，而不是只留下非致命提示。

這些案例主要覆蓋搜尋取消、完成、無效圖片及資源生命週期，不是長時間 soak test，也不是所有格式的錯誤輸入測試。

### 2.3 Candidate Bucket Properties

來源：`tests/native_candidate_bucket_properties.cpp`

此測試直接呼叫候選桶共用 helper，檢查候選搜尋的必要條件與回退行為，包括：

- 灰階常數圖片及隨機圖片組合的 SSIM 平均值搜尋半徑界限。
- 多組 SSIM 門檻，以及 32、64、128 等縮圖尺寸案例。
- LocalColor 每格快速門檻的必要條件。
- Hybrid 交集搜尋界限。
- 忽略邊框、位移補償、不支援縮圖尺寸及 100% 門檻等不適用條件下，應回退完整掃描。
- 旋轉與鏡像前後快速平均索引的一致性。
- Alpha 縮圖位移縮放的正負方向取整與零來源尺寸保護。

**重要界線：**這是候選桶半徑的數學／性質測試，不是把正式 DLL 的完整逐對掃描與快速候選掃描各執行一次，再對兩份完整結果集合逐項比對的端到端差分測試。因此不能只依此測試宣稱所有資料集的比對結果已獲得完整等價證明。

### 2.4 Large-image Memory Stress

來源：`tests/native_memory_stress.cpp`

- 產生兩張 3072 × 3072 BMP 測試圖片，交由便攜版 DLL 實際搜尋。
- 使用兩個收集執行緒及一個比較執行緒設定，確認兩張圖片均完成收集，且產生預期的一組重複配對。
- 取樣程序 Private Bytes，檢查搜尋期間相對基準值的成長是否超過 512 MiB。
- 測試結束後釋放 engine／DLL，並清除測試資料。

512 MiB 是這項 CI 壓力測試的成長門檻，不是所有電腦、圖片格式、解析度、解碼器或同時搜尋數量下的絕對記憶體保證。測試使用 BMP，不等同於 AVIF、HEIF、JXL、PSD 等解碼器壓力測試。

### 2.5 Cache Format Contract

來源：`tests/cache_format_contract.ps1`

這項 PowerShell 測試檢查原始碼契約：

- 快取 `FILE_VERSION` 維持為 8。
- 版本 8 讀取時會載入 Alpha thumbnail。
- 版本 7 及更舊資料會將影像資料標示為未完成，要求重新解碼。
- 新快取資料依序寫入 color thumbnail 與 Alpha thumbnail。

**重要界線：**這是原始碼文字契約檢查，不是直接載入真實二進位 v7 快取檔的相容性測試，也不能代替實際快取檔案的 round-trip 測試。

## 3. Log 與 Artifact

每項測試使用獨立 log，包含：

- `algorithm-accuracy.log`
- `runtime-safety.log`
- `candidate-bucket-properties.log`
- `large-image-memory.log`
- `cache-format-contract.log`

Workflow 以 `if: always()` 上傳已產生的 log，Artifact 名稱為：

`AntiDupl-Native-Regression-Logs`

保留期限為 14 天。若建置 Artifact 或 MSVC 前置條件未就緒，依賴這些條件的原生測試不會執行；快取原始碼契約檢查則有自己的執行條件。

## 4. 與建置流程的分工

- `A_CI.yml`：建置原生 `AntiDupl.vcxproj`、發佈 WinForms 專案，並封裝及上傳 WinForms Portable Artifact。
- `A_RuntimeTest.yml`：等待相同 commit 的建置成功，下載該 Artifact 一次，執行上述五類測試並上傳測試 log。

目前原生回歸測試集中在單一 `A_RuntimeTest.yml`。本流程不建置 WPF、Deep 或 ONNX 專案，也不代表這些專案已通過 CI 編譯。

## 5. 測試範圍與未涵蓋事項

目前測試提高了演算法 Alpha 回歸、候選桶必要條件、搜尋生命週期、大型 BMP 記憶體壓力及快取格式契約的可檢查性，但仍有明確界線：

- Candidate Bucket Properties 不是完整逐對掃描與快速掃描的端到端結果差分測試。
- Cache Format Contract 不是二進位舊版快取檔的實際遷移測試。
- Large-image Memory Stress 使用兩張 BMP，不代表所有格式解碼器的記憶體上限已驗證。
- 固定生成圖片無法代表所有真實圖片內容及格式組合。
- 這不是 fuzzing、長時間 soak test 或硬體耐久測試。

後續如需進一步提高比對準確性與穩定性，應優先增加可重現的成對圖片測試、真實格式測試檔、舊版二進位快取 fixture，以及完整掃描與快速掃描的差分測試；新增測試時仍應保持正式比對器與測試 helper 共用必要條件的設計，避免測試公式與正式程式分岔。
