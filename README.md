# AntiDupl.NET — a_float 低資源分支

本分支以 `a_float` 為開發基礎，保留原有 WinForms 使用介面與滑鼠懸浮放大預覽，優先改善低階 CPU 電腦的操作體驗。這次更新不更換圖片比對核心，也不加入需要額外硬體或模型套件的演算法。

## 本分支功能與操作

### 圖片比對不要求同名

AntiDupl 依圖片內容比對，不要求兩張圖片的檔名相同。例如 `001.jpg` 與 `copy_02.png` 即使名稱、格式不同，只要內容符合目前的比對條件，仍可成為相似圖片結果。

下列選項是比對範圍限制，不是檔名限制：

- `Compare inside one folder`：控制是否允許同一資料夾內的圖片互相比對。
- `Compare inside one search path`：控制是否允許同一個搜尋路徑內的圖片互相比對。

`Filename filter` 是額外的排除條件，不會把比對限制成同名檔案。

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

### 內建差異標記

在 `Options > Highlight` 設定內建差異標記。啟用後，AntiDupl 會將圖片分割成區塊，並在差異區域繪製標記框。可以調整差異門檻、區塊數量與標記筆畫粗細。

完全相同的圖片不需要再進行區塊差異計算，因此本分支在識別為相同圖片時會略過這段額外工作。這只影響預覽區的差異標記，不會改變搜尋結果或圖片比較門檻。

### 外部圖片差異工具

AntiDupl 可將目前結果中的兩張圖片交給外部差異檢視程式。外部程式需另外安裝，AntiDupl 不會內建或下載該程式。

在 `Options > Image Diff` 設定：

1. `Executable Path`：外部比較程式的 EXE 完整路徑。
2. `Executable Arguments`：傳給外部程式的命令列參數。
3. 第一張圖片使用 `%1`，第二張圖片使用 `%2`。

一般雙檔案比較程式可先嘗試以下參數：

```text
"%1" "%2"
```

回到圖片配對結果後，使用預覽區工具列的外部差異工具按鈕即可開啟。第二組工具路徑與參數可以另外設定；未設定第二組路徑時，第二個按鈕不會顯示。

### 滑鼠懸浮放大預覽

本分支保留 `a_float` 的懸浮放大預覽。在 `Options > Image Preview` 可設定：

- 啟用或停用懸浮放大。
- 放大倍率。
- 放大視窗寬度與高度。
- 滑鼠停留多久後顯示。

將滑鼠移到預覽圖片上並停留，即可在游標附近查看放大區域。放大預覽只在滑鼠位於圖片上時工作；游標移開後會隱藏。顯示期間會限制更新頻率，避免每個滑鼠事件都重繪視窗。

### 選項視窗自動適應

Options 視窗會依目前語言、字型與控制項內容計算所需空間。核取方塊、搜尋圖檔類型、下拉選單與按鈕會盡量顯示完整文字，不必先手動拖曳視窗才能辨認功能。

視窗尺寸仍受 Windows 工作區限制；當螢幕可用高度或寬度不足時，分頁內容會保留捲動能力，不會強制把視窗放到螢幕之外。

## 低階 CPU 使用建議

本分支維持三種既有比對演算法：

- `Mean square difference`：預設快速比對方式。
- `SSIM`：結構相似度比較，通常比預設方式需要更多運算。
- `Local colour difference`：以局部色彩差異比較圖片版本。

本分支不加入 Butteraugli、ONNX、深度學習模型或 GPU 依賴。這些並非懸浮預覽或介面自動排版所需功能，避免為了新增演算法而增加 i3-4130 純 CPU 電腦的額外運算負擔。

對 i3-4130 這類 2 核心／4 執行緒 CPU：

- 可先保留預設 `Compare thread count = auto`，讓程式依系統設定分配執行緒。
- 若大量搜尋時希望保留一些 CPU 資源給桌面與其他程式，可在 `Options > Advanced` 將 `Compare thread count` 設為 `2`，再依實際搜尋速度與操作流暢度調整。
- 懸浮放大預覽只在使用者將滑鼠停留於圖片上時才更新；不使用時可在 `Image Preview` 關閉。
- 介面尺寸計算只在 Options 視窗開啟時執行，不會在背景持續消耗 CPU。

實際速度仍取決於圖片數量、解析度、格式解碼速度、搜尋磁碟與比對門檻。這些設定是低階 CPU 的起始建議，不代表固定的效能保證。

## Building AntiDupl.NET

1. Download Visual Studio 2022, for example the Community Edition:

   https://visualstudio.microsoft.com/vs/community/

2. In the Visual Studio Installer select the following workloads:
   - .NET Desktop development
   - Desktop development with C++

   The project currently uses the Visual Studio C++ toolset configured by the solution.

3. Download [vcpkg](https://github.com/Microsoft/vcpkg), for example by using git:

   ```cmd
   git clone https://github.com/Microsoft/vcpkg.git
   cd vcpkg
   .\bootstrap-vcpkg.bat
   .\vcpkg integrate install
   ```

4. Open the solution:

   ```text
   src\AntiDupl.sln
   ```

5. Build AntiDupl.NET in Visual Studio. Dependencies are restored and built through the project's vcpkg configuration.

## Command line tool AntiDuplX

There is a separate command line tool [AntiDuplX](https://github.com/ermig1979/AntiDuplX) to search for similar and damaged images. It uses a related image-comparison approach and works on Linux and Windows.

---

## Upstream project description

AntiDupl.NET helps users find duplicate and similar images, as well as images with certain defects. It examines file contents rather than relying only on file names, and supports common image formats such as JPEG, GIF, TIFF, BMP, PNG, EMF, WMF, WEBP, EXIF, ICON, JP2, PSD, DDS, HEIF, TGA, AVIF and JXL.

[AntiDupl.NET upstream project](https://ermig1979.github.io/AntiDupl) is free and open-source software.
