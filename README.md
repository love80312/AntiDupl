# AntiDupl.NET — a_float 低資源分支

本分支以 `a_float` 為開發基礎，保留原有 WinForms 使用介面與滑鼠懸浮放大預覽，優先改善低階 CPU 電腦的操作體驗。

本分支保留原有圖片比對核心與演算法，並增加可選擇的完整檔名比對條件、演算法說明及建置流程優化。不加入需要額外硬體或模型套件的演算法。

## 本分支功能與操作

### 圖片比對不要求同名

AntiDupl 依圖片內容比對，不要求兩張圖片的檔名相同。例如 `001.jpg` 與 `copy_02.png` 即使名稱、格式不同，只要內容符合目前的比對條件，仍可成為相似圖片結果。

下列選項是比對範圍限制，不是檔名限制：

- `Compare inside one folder`：控制是否允許同一資料夾內的圖片互相比對。
- `Compare inside one search path`：控制是否允許同一個搜尋路徑內的圖片互相比對。

`Filename filter` 是額外的排除條件，不會把比對限制成同名檔案。

### 僅比對完整檔名相同的圖片

在 `Options > Compare` 中，可以啟用：

`僅比對完整檔名相同的圖片（包含副檔名）`

啟用後，只有完整檔名及副檔名相同的圖片才會進行相似度比對。

比對時會忽略資料夾路徑，檔名不區分英文字母大小寫。

例如：

| 圖片 A | 圖片 B | 是否比對 |
|---|---|---|
| `001.jpg` | `001.jpg` | 是 |
| `001.JPG` | `001.jpg` | 是 |
| `001.jpg` | `001.png` | 否 |
| `001.jpg` | `002.jpg` | 否 |
| `A\001.jpg` | `B\001.jpg` | 是 |
| `A\001.jpg` | `B\002.jpg` | 否 |

不同資料夾只要完整檔名相同，仍然可以互相比對。

這項設定與 `Filename filter` 不同：它是配對條件，不是排除條件。設定預設為關閉，因此不影響舊有的圖片比對方式。舊版 `AntiDupl.ini` 缺少此設定時，也會自動使用關閉狀態。

此條件會套用於所有內建圖片比對演算法，包括平方差、SSIM 及 Local Color，也會套用於啟用位移補償時的比對流程。

`Refresh results` 重新整理結果時，也會重新檢查完整檔名條件；不符合條件的舊配對結果會被移除。

### 搜尋檔案類型

在 `Options > Search` 中勾選要搜尋的圖檔類型。支援類型依本分支所包含的解碼器而定，包含 BMP、GIF、JPEG、PNG、TIFF、EMF、WMF、EXIF、ICON、JP2、PSD、DDS、TGA、WEBP、HEIF、AVIF 與 JXL。

搜尋類型區域會依核取方塊文字自動調整欄寬與區域大小。若目前螢幕工作區不足以容納完整內容，才會使用捲動區域。

### 檔名排除規則

`IgnorePaths` 設定區的 `FilenameFilter` 使用正規表示式（regular expression），比對的是檔名本身，包含副檔名；不是完整資料夾路徑，也不是一般萬用字元語法。

例如：

```regex
^Thumb_.*\.jpg$
```

會排除檔名以 `Thumb_` 開頭、以 `.jpg` 結尾的檔案。請注意正規表示式的大小寫與跳脫規則。空白規則代表不排除任何檔名；格式錯誤的規則會依既有行為視為未啟用過濾。

此規則同時套用於初次搜尋與 `Refresh results`。重新整理時，若相似圖片配對的其中一張圖片符合排除規則，該筆配對結果也會被移除，避免被排除的圖片再次出現在結果中。

### **內建差異標記**

在 `Options > Highlight` 設定內建差異標記。啟用後，AntiDupl 會將圖片分割成區塊，並在差異區域繪製標記框。可以調整差異門檻、區塊數量與標記筆畫粗細。

完全相同的圖片不需要再進行區塊差異計算，因此本分支在識別為相同圖片時會略過這段額外工作。這只影響預覽區的差異標記，不會改變搜尋結果或圖片比較門檻。

### **外部圖片差異工具**

AntiDupl 可將目前結果中的兩張圖片交給外部差異檢視程式。外部程式需另外安裝，AntiDupl 不會內建或下載該程式。

在 `Options > Image Diff` 設定：

1. `Executable Path`：外部比較程式的 EXE 完整路徑。
2. `Executable Arguments`：傳給外部程式的命令列參數。
3. 第一張圖片使用 `%1`，第二張圖片使用 `%2`。

一般雙檔案比較程式可先嘗試以下參數：

```
"%1" "%2"
```

回到圖片配對結果後，使用預覽區工具列的外部差異工具按鈕即可開啟。第二組工具路徑與參數可以另外設定；未設定第二組路徑時，第二個按鈕不會顯示。

### **滑鼠懸浮放大預覽**

本分支保留 `a_float` 的懸浮放大預覽。在 `Options > Image Preview` 可設定：

- 啟用或停用懸浮放大。
- 放大倍率。
- 放大視窗寬度與高度。
- 滑鼠停留多久後顯示。

將滑鼠移到預覽圖片上並停留，即可在游標附近查看放大區域。放大預覽只在滑鼠位於圖片上時工作；游標移開後會隱藏。顯示期間會限制更新頻率，避免每個滑鼠事件都重繪視窗。

### **介面字型與視窗文字自動適應**

本分支調整 WinForms 介面的預設字型尺寸，並改善部分視窗依固定像素配置造成的文字裁切問題。版面配置會優先依控制項文字、字型高度及內容需求計算尺寸，而不是只依賴固定列高或固定按鈕寬度。

調整範圍包括：

- **啟動畫面與關於視窗**：資訊列依內容調整高度，重新計算文字區域，降低字型放大或 DPI 縮放時文字被上下裁切的情況。
- **路徑設定視窗**：底部按鈕列及路徑操作按鈕依文字需求配置空間，避免「確定」、「取消」等按鈕標籤被按鈕邊界截斷。
- **快捷鍵設定視窗**：說明文字與列高依內容調整；內容超出可用視窗空間時，使用捲動區域查看。
- **選項與輸入控制項**：下拉選單、文字輸入欄位及相關標籤考慮目前字型高度，避免控制項高度不足。
- **搜尋進度資訊**：進度列依字型及數值欄位需求配置高度；過長的檔案路徑以省略方式顯示，並可透過提示文字查看完整路徑。
- **視窗尺寸限制**：視窗會考慮目前螢幕工作區，避免為了完整顯示內容而超出可用螢幕範圍。

上述調整是版面配置與顯示方式的改善，不會變更圖片比對結果或原有搜尋演算法。實際顯示仍會受到 Windows DPI 縮放、系統字型、語言字串長度及螢幕工作區影響；若發現特定環境仍有裁切，應以該環境的實際視窗結果進一步調整。

## **圖片比對演算法**

本分支保留三種內建比對演算法。三種演算法都會使用縮小後的圖片資料進行比較，但計算方式及適用情況不同。

### **Mean square difference（平方差）**

以縮小後的灰階影像計算像素平方差，評估兩張圖片的整體像素差異。

此演算法會先使用快速資料篩選候選圖片，再進行主要灰階資料的平方差計算。候選分組方式會依搜尋圖片數量及差異門檻，自動選用 0D、1D 或 3D 分組。

特點：

- 適合一般相似圖片搜尋。
- 有快速候選篩選流程。
- 可搭配旋轉、鏡像及位移補償選項。
- 差異門檻範圍最高為 15%。

### **SSIM（結構相似度）**

以縮小後的灰階影像計算整體平均值、變異數與共變異數，再估算結構相似度。

此實作以整張縮小影像的統計資料計算 SSIM，不是逐區塊滑動視窗的局部 SSIM。最後會將 SSIM 轉換為差異百分比，供目前的門檻設定使用。

特點：

- 以影像統計資料評估結構相似程度。
- 可搭配位移補償。
- 差異門檻範圍最高為 50%。

### **Local Color（局部色彩差異）**

以縮小後的彩色影像分區塊計算 RGB 平方差，並以差異最大的區塊作為判斷依據。

此方式不只檢查灰階整體差異，也會檢查不同區域的色彩變化。若局部區塊差異超過限制，即不視為符合條件。

特點：

- 能檢查圖片局部色彩差異。
- 使用區塊 RGB 資料計算差異。
- 不支援位移補償。
- 差異門檻範圍最高為 50%。

### **門檻注意事項**

不同演算法的差異計算方式不同，因此相同百分比不代表相同的實際容許差異。

切換演算法時，程式會載入該演算法的門檻範圍及預設門檻。調整門檻時應以實際圖片結果為準，不建議直接將不同演算法的門檻數值視為等價。

## **低階 CPU 使用建議**

本分支維持三種既有比對演算法，不加入 Butteraugli、ONNX、深度學習模型或 GPU 依賴。避免為了新增演算法而增加純 CPU 電腦的額外運算負擔。

對 i3-4130 這類 2 核心／4 執行緒 CPU：

- 可先保留預設 `Compare thread count = auto`，讓程式依系統設定分配執行緒。
- 若大量搜尋時希望保留一些 CPU 資源給桌面與其他程式，可在 `Options > Advanced` 將 `Compare thread count` 設為 `2`，再依實際搜尋速度與操作流暢度調整。
- 懸浮放大預覽只在使用者將滑鼠停留於圖片上時才更新；不使用時可在 `Image Preview` 關閉。
- 介面尺寸計算只在 Options 視窗開啟時執行，不會在背景持續消耗 CPU。
- 啟用完整檔名比對可以減少不符合檔名條件的候選配對，但實際節省幅度會依圖片數量與檔名分布而有所不同。

實際速度仍取決於圖片數量、解析度、格式解碼速度、搜尋磁碟與比對門檻。這些設定是低階 CPU 的起始建議，不代表固定的效能保證。

## **Building AntiDupl.NET**

### **Visual Studio**

1. 安裝 Visual Studio 2022，例如 Community Edition：

   [https://visualstudio.microsoft.com/vs/community/](https://visualstudio.microsoft.com/vs/community/?utm_source=chatgpt.com)
2. 在 Visual Studio Installer 選擇以下工作負載：
   - .NET Desktop development
   - Desktop development with C++

   專案使用方案中設定的 Visual Studio C++ 工具組。
3. 下載 [vcpkg](https://github.com/Microsoft/vcpkg?utm_source=chatgpt.com)，例如使用 git：
   ```
   git clone https://github.com/Microsoft/vcpkg.git
   cd vcpkg
   .\bootstrap-vcpkg.bat
   .\vcpkg integrate install
   ```
4. 開啟方案：
   ```
   src\AntiDupl.sln
   ```
5. 使用 Visual Studio 建置所需專案。相依套件會透過專案的 vcpkg 設定還原及建置。

### **GitHub Actions（a_float 分支）**

本分支的 `.github/workflows/A_CI.yml` 使用手動觸發及 `a_float` 分支推送觸發。

此工作流程只建置 WinForms 介面所需專案，不會建置整個 `AntiDupl.sln`：

1. 建置原生圖片比對核心 `AntiDupl.vcxproj`。
2. 發佈 `AntiDupl.NET.WinForms.csproj`。
3. 執行 `cmd/MakePublish.cmd` 封裝 WinForms。
4. 將 `SingleFilePortable` ZIP 上傳為 GitHub Actions Artifact。

WPF 原始碼仍保留在儲存庫中，但此工作流程不會建置或封裝 WPF。

vcpkg 二進位快取使用 GitHub Actions Cache 保存於 `.vcpkg-cache`，並透過 vcpkg 的 `files` binary caching provider 讀寫。快取命中時，可重用相同相依套件的建置成果，減少重複編譯時間。

第一次執行或快取尚未建立時，仍可能需要完整編譯相依套件；快取效果會受到 vcpkg 套件、triplet 與建置環境變更影響。

成功執行後，可在該次 Actions 執行頁面的 Artifacts 下載：

```
AntiDupl.NET-版本號-WinForms-SingleFilePortable
```

## **Command line tool AntiDuplX**

There is a separate command line tool [AntiDuplX](https://github.com/ermig1979/AntiDuplX?utm_source=chatgpt.com) to search for similar and damaged images. It uses a related image-comparison approach and works on Linux and Windows.

## **Upstream project description**

AntiDupl.NET helps users find duplicate and similar images, as well as images with certain defects. It examines file contents rather than relying only on file names, and supports common image formats such as JPEG, GIF, TIFF, BMP, PNG, EMF, WMF, WEBP, EXIF, ICON, JP2, PSD, DDS, HEIF, TGA, AVIF and JXL.

[AntiDupl.NET upstream project](https://ermig1979.github.io/AntiDupl?utm_source=chatgpt.com) is free and open-source software.
