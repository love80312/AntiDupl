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

現有 Action `A_RuntimeTest.yml` 會編譯並執行此測試檔，無須新增另一條 workflow。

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

## 驗證狀態

已完成檔案結構、括號配對、關鍵函式與快取讀寫路徑的靜態檢查。這個工作環境沒有 Windows MSVC 建置環境，因此尚未宣稱已完成 Windows 編譯或原生測試執行。覆蓋上傳後，請執行 `A_CI.yml` 與 `A_RuntimeTest.yml`，以該分支實際建置結果作最後確認。
