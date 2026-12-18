# AntiDupl 專案結構與模組責任

基準版本：`a_float` / `7d965fa6fc4b718bd0ce9cf499ad3c55afa8acab`

本次採取「先明確分層、暫不搬移既有原始檔」的整理方式。專案同時包含原生 C++ 核心、.NET Core 互通層、WinForms UI、建置流程及影像品質資料集；直接搬動既有檔案會牽涉 Visual Studio 專案項目、CMake、資源路徑、Workflow 與腳本，因此不以大量移動檔案作為整理手段。

## 根目錄

| 路徑 | 責任 | 整理原則 |
|---|---|---|
| `.github/` | GitHub Actions、CI 工作流程及自動化設定 | Workflow 保持集中；不與正式程式碼混放 |
| `src/` | 正式產品原始碼 | 依既有專案邊界維持原位，不跨 C++ / .NET / UI 混放 |
| `cmd/` | 命令列或輔助工具 | 與 GUI 主程式分開 |
| `data/` | 程式使用的資料與資源 | 不放測試輸出或使用者暫存資料 |
| `docs/` | 設計、維護、操作與研究文件 | 新增架構文件集中在 `docs/architecture/` |
| `AntiDupl_Image_Quality_Test_Dataset/` | 影像品質測試資料集 | 保持獨立，不併入正式資源 |
| `AntiDupl_Rotation_Test_Dataset/` | 旋轉與方向測試資料集 | 保持獨立，不併入正式資源 |

## `src/` 的主要邊界

| 專案／目錄 | 責任 | 不應承擔的工作 |
|---|---|---|
| `src/AntiDupl/` | 原生 C++ 核心：搜尋、解碼、品質指標、相似度比較、結果、群組、提示、檔案操作 | 不處理 WinForms 控制項或 UI 呈現 |
| `src/AntiDupl.NET.Core/` | .NET 包裝、資料模型、原生 DLL 互通、選項與結果轉換 | 不複製原生演算法的第二份實作，除非該功能明確由 .NET 端負責 |
| `src/AntiDupl.NET.WinForms/` | WinForms 主視窗、結果呈現、操作、設定與資源 | 不把核心判斷規則藏在控制項事件處理程式內 |

## 結果與建議動作的責任邊界

1. `adImageComparer.*` 負責判斷圖片配對是否符合選定的相似度演算法與門檻。
2. `adResultStorage.*` 建立及保存結果；不應重新實作圖片相似度計算。
3. `adImageGroup.*` 維護結果群組、群組大小及提示更新時機。
4. `adHintSetter.*` 根據已產生的結果與檔案資訊，決定提示動作；不應改寫比對分數或變換方向。
5. `adUndoRedoEngine.*` 執行刪除、重新命名、搬移及 Undo／Redo；不應在這一層重新判斷圖片品質。
6. `AntiDupl.NET.Core/CoreResult.cs` 將原生結果轉成 .NET 資料模型。
7. `AntiDupl.NET.WinForms/ResultRowSetter.cs` 與 `GUIControl/ResultsPreviewDuplPair.cs` 只負責提示呈現及使用者操作入口。

## 本次整理採取的範圍

- 移除提示策略的程序級靜態儲存方式，改由每次提示更新操作建立區域策略物件。
- 修正群組更新時 `erase()` 後仍由 `for` 迴圈遞增迭代器，可能跳過下一個群組的問題。
- 不搬動既有專案資料夾或源檔路徑，避免破壞 `.sln`、`.vcxproj`、CMake、資源與 Actions 的路徑關係。
- `test` / `tests` 目錄不屬於本次修改與交付範圍。
