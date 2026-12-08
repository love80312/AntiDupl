# AntiDupl.NET 2.5.0 — a_float 低資源分支

本分支以 `a_float` 為開發基礎，保留 WinForms 操作介面與滑鼠懸浮放大預覽，優先考量低階 CPU 電腦的操作體驗。**2.5.0** 新增 Block SSIM 與 SSIM + Local Color Hybrid 兩種 CPU 圖片比對演算法，並保留原有三種演算法。

## 2.5.0 版本更新

- 新增 **Block SSIM**：將縮小後的灰階圖片分成 4 × 4 區域，各區域獨立計算 SSIM，以 80% 面積加權平均差異與 20% 最大區域差異組合結果；支援位移補償。
- 新增 **Hybrid（SSIM + Local Color）**：整張灰階 SSIM 與局部 RGB 色彩區塊比較必須同時通過，最終差異採兩者較大值；不支援位移補償。
- 保留原有 `SquaredSum`、`SSIM`、`LocalColor` 計算方式與既有預設值。
- 主工具列與設定視窗同步提供五種已實作演算法，切換語言時重建本地化名稱並依演算法列舉值還原選取項。
- 狀態列改用內容自動尺寸及 overflow，避免固定三等分寬度造成長文字／大數字截斷。
- 保留 `Dinov2 = 2` 的列舉編號，不佔用既有值；此項不是本次新增的原生演算法選項。
- 版本號統一更新為 `2.5.0`，包含 `src/version.txt`、WinForms 與 Core 專案版本及網站版本 XML。

## 圖片比對功能

### 不要求圖片檔名相同

AntiDupl 依圖片內容比對，不要求兩張圖片的檔名相同。例如 `001.jpg` 與 `copy_02.png` 即使名稱、格式不同，只要符合目前的比對條件，仍可成為相似圖片結果。

`Compare inside one folder` 與 `Compare inside one search path` 控制圖片的比對範圍，不是檔名限制。`Filename filter` 則是額外的檔名排除條件。

### 僅比對完整檔名相同的圖片

在 `Options > Compare` 啟用 `僅比對完整檔名相同的圖片（包含副檔名）` 後，只有完整檔名及副檔名相同的圖片才會進行相似度比對。比對時忽略資料夾路徑，且不區分英文字母大小寫。

| 圖片 A | 圖片 B | 是否比對 |
|---|---|---|
| `001.jpg` | `001.jpg` | 是 |
| `001.JPG` | `001.jpg` | 是 |
| `001.jpg` | `001.png` | 否 |
| `001.jpg` | `002.jpg` | 否 |
| `A\001.jpg` | `B\001.jpg` | 是 |
| `A\001.jpg` | `B\002.jpg` | 否 |

此條件預設關閉，不影響舊有搜尋方式，並會套用於所有內建圖片比對演算法及位移補償流程。執行 `Refresh results` 時也會重新檢查此條件，不符合條件的舊配對結果會被移除。

### 搜尋檔案類型

在 `Options > Search` 勾選要搜尋的圖檔類型。支援類型依本分支所包含的解碼器而定，包含 BMP、GIF、JPEG、PNG、TIFF、EMF、WMF、EXIF、ICON、JP2、PSD、DDS、TGA、WEBP、HEIF、AVIF 與 JXL。

### 檔名排除規則

`IgnorePaths` 設定區的 `FilenameFilter` 使用正規表示式（regular expression），比對檔名本身，包含副檔名；不是完整資料夾路徑，也不是一般萬用字元語法。

例如：

```regex
^Thumb_.*\.jpg$
```

會排除檔名以 `Thumb_` 開頭、以 `.jpg` 結尾的檔案。空白規則代表不排除任何檔名；格式錯誤的規則依既有行為視為未啟用過濾。此規則套用於初次搜尋與 `Refresh results`。

### 內建差異標記

在 `Options > Highlight` 設定差異標記。啟用後，AntiDupl 會將圖片分割成網格區塊，並將相鄰的差異區塊合併成差異區域，再繪製標記框。可調整差異門檻、X／Y 軸區塊數量、差異區域數量上限與標記框線粗細。相關數量上限以合併後的差異區域計算，不是原始網格區塊數量。完全相同的圖片會略過額外的區塊差異計算；此功能只影響預覽區標記，不會改變搜尋結果或圖片比較門檻。

### Alpha 與透明像素

對解碼器提供 Alpha 通道的圖片，圖片透明度差異也會納入比對。完全透明像素中不可見的 RGB 顏色不會額外造成差異；透明圖片產生色彩縮圖時，會先以白色背景合成，避免透明區域底下的隱藏顏色干擾比對。

### 外部圖片差異工具

AntiDupl 可將目前結果中的兩張圖片交給外部差異檢視程式。外部程式需另外安裝，AntiDupl 不會內建或下載該程式。在 `Options > Image Diff` 設定 `Executable Path` 與 `Executable Arguments`，第一張圖片使用 `%1`，第二張圖片使用 `%2`。一般雙檔案比較程式可先嘗試：

```text
"%1" "%2"
```

### 滑鼠懸浮放大預覽

本分支保留 `a_float` 的懸浮放大預覽。在 `Options > Image Preview` 可設定啟用狀態、放大倍率、放大視窗寬高及滑鼠停留延遲。游標停留在預覽圖片上時，會在游標附近顯示放大區域；游標移開後隱藏，並限制顯示期間的更新頻率。

### 介面字型與視窗文字自動適應

本分支調整 WinForms 介面的預設字型尺寸，並改善部分視窗在固定像素配置下造成的文字裁切問題。啟動畫面、關於視窗、路徑設定、快捷鍵設定、選項控制項及搜尋進度資訊會依文字高度、字型與螢幕工作區配置。狀態列不再固定將三個資訊標籤分成等寬欄位，而是依內容自動尺寸；空間不足時可透過 ToolStrip overflow 與 ToolTip 存取完整資訊。

實際顯示仍會受到 Windows DPI 縮放、系統字型、語言字串長度及螢幕工作區影響。`tests/ui_layout_contract.ps1` 會檢查重要的版面結構契約，但不會啟動 GUI 產生截圖，也不取代不同 DPI／解析度下的實際畫面驗證。

## 圖片比對演算法

所有內建演算法都使用搜尋流程已建立的縮小圖片資料，不會為每一種演算法重新解碼原始圖片。不同演算法的差異計算方式與門檻尺度不同；即使百分比相同，也不代表實際容許的圖片變化相同。

| 演算法 | 計算方式 | 位移補償 | 預設門檻 | 最大門檻 |
|---|---|---:|---:|---:|
| `SquaredSum` | 縮小灰階影像的平均平方差；依圖片數量與門檻選用 0D、1D 或 3D 候選分組 | 支援 | 5% | 15% |
| `SSIM` | 整張縮小灰階影像的平均值、變異數及共變異數，計算整體結構相似度 | 支援 | 20% | 50% |
| `LocalColor` | 64 × 64 縮小彩色影像分成 16 × 16 個區塊（每塊 4 × 4 像素），計算 RGB 差異並採最差區塊 | 不支援 | 4% | 50% |
| `Block SSIM` | 灰階影像分成 4 × 4 區域獨立計算 SSIM；最終差異為 80% 面積加權平均 + 20% 最差區域 | 支援 | 20% | 50% |
| `Hybrid` | 必須同時通過整張灰階 SSIM 與局部 RGB 區塊比較；最終差異取兩者較大值 | 不支援 | 5% | 50% |

### SquaredSum（平方差）

以縮小後的灰階影像計算像素平方差，評估兩張圖片的整體像素差異。系統會先使用快速資料篩選候選圖片，再依搜尋圖片數量及門檻自動選用 0D、1D 或 3D 候選分組。適合一般用途及重視搜尋速度的情境。

### SSIM（整體結構相似度）

以縮小後的灰階影像計算整體平均值、變異數與共變異數，再估算結構相似度。此實作以整張縮小影像的統計資料計算 SSIM，並非逐區塊滑動視窗的局部 SSIM。

### LocalColor（局部色彩差異）

以 64 × 64 縮小彩色影像計算局部 RGB 平方差。彩色縮圖分成 16 × 16 個區塊，每個區塊包含 4 × 4 像素，並以差異最大的區塊作為比較指標。此方式能檢查亮度相近但色彩不同的區域，以及集中在小區域的色彩變化；不支援位移補償。

### Block SSIM（區塊結構相似度）

將縮小後的灰階影像分成 4 × 4 共 16 個區域，各區域分別計算 SSIM 差異，再依各區域面積計算加權平均。最終分數使用 **80% 面積加權平均差異 + 20% 最大區域差異**，讓局部結構變化不容易被整張影像的平均結果掩蓋。此演算法沿用灰階影像位移搜尋，支援位移補償。

### Hybrid（SSIM + Local Color）

此混合演算法要求兩項條件都通過：整張縮小灰階影像的 SSIM，以及既有 64 × 64 彩色縮圖的局部 RGB 區塊比較。最終差異採兩個分數中較大的值，因此整體結構差異或局部色彩差異任一超過門檻，都不會判定為符合。因 RGB 縮圖以原圖座標對齊，灰階位移補償不能安全套用於這項組合，所以 Hybrid 不支援位移補償。

### 門檻與比較注意事項

- `SquaredSum` 最大門檻為 15%；其他四種內建演算法最大門檻為 50%。
- 切換演算法時，介面會切換對應的預設門檻與可選範圍。
- 不同演算法使用不同的差異尺度，不建議直接以相同百分比比較寬鬆程度。
- `Dinov2 = 2` 是 .NET 端保留的既有編號，不是本次新增的原生演算法選項；不要將 Block SSIM 或 Hybrid 填入此編號。

## 低階 CPU 使用建議

本分支不加入 GPU、ONNX 或深度學習模型依賴。新增的 Block SSIM 與 Hybrid 都以既有縮小圖片資料計算，不增加原始圖片解碼流程，也不建立每張圖片長期保留的大型額外緩衝區；但兩者仍會比單一整體統計計算執行更多比較工作。

對 i3-4130 這類 2 核心／4 執行緒 CPU，可先使用預設 `Compare thread count = auto`。若大量搜尋時希望保留部分 CPU 資源給桌面與其他程式，可將 `Compare thread count` 設為 `2`，再依實際搜尋速度調整。可先以 SquaredSum 或 SSIM 建立速度基準，再比較 Block SSIM 與 Hybrid 的篩選效果及所需時間。懸浮放大預覽不使用時可在 `Image Preview` 關閉。

實際速度取決於圖片數量、解析度、格式解碼、磁碟速度、門檻與執行緒設定；以上是低階 CPU 的起始建議，不代表固定效能保證。

## 版本資訊

- 應用程式版本：`2.5.0`
- 組件版本：`2.5.0.0`
- 版本來源：`src/version.txt`
- Native `AD_VERSION` 與 .NET Core `External.Version` 會在建置時由 `src/version.txt` 自動產生；不要手動修改產生檔。
- `docs/version.xml` 使用既有 `<Version><major/><minor/><release/></Version>` 格式，供網站版本資訊使用。

## 建置 AntiDupl.NET

### Visual Studio

1. 安裝 Visual Studio，並選擇 `.NET desktop development` 與 `Desktop development with C++` 工作負載。
2. 依專案的 vcpkg 設定還原所需原生相依套件。
3. 開啟 `src\AntiDupl.sln`，或依本分支 Actions 工作流程建置 WinForms 目標。

### GitHub Actions（a_float 分支）

本分支的 `.github/workflows/A_CI.yml` 使用手動觸發及 `a_float` 分支推送觸發，只建置 WinForms 介面所需專案：

1. 建置原生圖片比對核心 `AntiDupl.vcxproj`。
2. 發佈 `AntiDupl.NET.WinForms.csproj`。
3. 執行 `cmd/MakePublish.cmd` 封裝 WinForms。
4. 將便攜版封裝上傳為 GitHub Actions Artifact，名稱為 `AntiDupl.NET-{版本號}-WinForms-Portable`。

WPF、Deep 與 ONNX 原始碼仍保留在儲存庫中，但 `a_float` 的新版建置及測試流程不會編譯或測試這些專案。vcpkg 二進位快取透過 GitHub Actions Cache 保存於 `.vcpkg-cache`；首次執行或快取失效時，仍可能需要完整編譯相依套件。

`.github/workflows/A_RuntimeTest.yml` 是整合後的單一回歸測試 workflow。它會在 `a_float` 分支推送後執行，也支援手動觸發；先等待 `A_CI.yml` 中相同 commit SHA 的 WinForms 建置成功，再下載同一份 WinForms Portable Artifact 一次，確認其中的 `AntiDupl.dll`、WinForms 執行檔及資源目錄，並使用 x64 MSVC 執行四項原生測試與兩項 PowerShell 契約檢查：

- **Algorithm Accuracy**：以程式產生的 BMP／PNG 測試圖片，檢查 SquaredSum、SSIM、LocalColor、Block SSIM、Hybrid、Alpha 回歸、完整檔名篩選及 Refresh 後結果重建。此測試不取代大量真實圖片集的誤判率與漏判率評估。
- **Runtime Safety**：檢查搜尋取消、完整搜尋、無效圖片處理、Private Bytes 變化及 engine／DLL 關閉後的測試資料清理。
- **Candidate Bucket Properties**：檢查 SSIM、LocalColor、Hybrid 候選桶必要條件、條件不適用時的完整掃描回退，以及旋轉／鏡像索引不變性與 Alpha 位移縮放。這是數學／性質測試，不是完整掃描與快速掃描的端到端結果差分測試。
- **Large-image Memory Stress**：以實際 DLL 搜尋兩張 3072×3072 BMP，確認收集及配對結果，並檢查 Private Bytes 成長不超過 512 MiB。這是 CI 測試門檻，不是所有圖片格式與硬體環境的絕對記憶體保證。
- **Cache Format Contract**：檢查快取版本 9、Alpha 縮圖讀寫順序，以及 v8 以前快取必須重新解碼的原始碼契約；不是二進位舊版快取檔的實際遷移測試。
- **WinForms UI Layout Contracts**：檢查主工具列五種演算法選項、設定頁籤說明換行、狀態列自動尺寸／overflow、長路徑水平捲軸與其他視窗捲動契約。這是原始碼版面契約檢查，不等於多 DPI／解析度的實際畫面截圖驗證。

六項測試結果分別產生 log，並統一上傳為 `AntiDupl-Native-Regression-Logs` Artifact，保留 14 天。此流程只使用 WinForms 建置產物與 Native DLL，不會建置 WPF、Deep 或 ONNX。完整測試內容及限制見 `docs/RepairNotes-a_float-DeepRegression.md`。

## 相關專案

[AntiDupl.NET 上游專案](https://github.com/ermig1979/AntiDupl) 是免費開源圖片相似度及瑕疵搜尋工具。另有獨立命令列工具 [AntiDuplX](https://github.com/ermig1979/AntiDuplX)，使用相關圖片比對技術。
