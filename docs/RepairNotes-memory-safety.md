# AntiDupl `a_float` 記憶體安全修正紀錄（Batch 1–6 整併）

目標分支：`a_float`  
歷史批次基準提交：`ffa20fd69cca2f02deb1dbbe3ee120a01c841b25`（Batch 1–4）  
Batch 5–6：原批次紀錄未提供獨立基準提交 SHA。

本文件整併原本 `README-batch1.txt` 至 `README-batch6.txt` 的修正摘要、相容性影響及當時驗證狀態。這是歷史修正紀錄的集中整理，並非本次重新逐檔審查所有原始碼，也不代表所有圖片格式及所有記憶體風險都已完全排除。

## Batch 1：AVIF、HEIF 與 WinForms Bitmap

### `src/AntiDupl/adAvif.cpp`

- `GlobalLock` 失敗時立即返回；成功鎖定的資源在各錯誤路徑都會透過 RAII 釋放。
- Decoder 與 AVIF RGB pixel buffer 改用自動資源管理。
- 解碼前檢查寬、高、每像素 4 bytes 及總輸出大小，避免乘法溢位及不受控的大型輸出配置。
- 檢查輸出指標、stride 與 `TView` 配置結果。

### `src/AntiDupl/adHeif.cpp`

- `GlobalLock`、libheif 初始化、context、image handle、decoded image 與 decode options 改用 RAII 管理。
- 初始化或解碼失敗時統一釋放已取得的資源。
- 檢查解碼尺寸、stride、總輸出大小及資料指標。
- 每張 HEIF 圖片的 libheif 內部解碼執行緒限制為 1，降低與外層收集執行緒疊加後的過度併發。
- 修正含 Alpha 圖片以 RGB24 視圖接收 RGBA plane 的格式不一致問題。

### `src/AntiDupl.NET.WinForms/BitmapWorker.cs`

- 檢查 Bitmap 尺寸及配置大小，縮圖配置上限為 256 MiB。
- 移除配置失敗後強制執行 `GC.Collect` 再重試的做法。
- `LockBits`／`UnlockBits` 改為例外安全流程；失敗時 Dispose Bitmap。

**原批次驗證狀態：**已檢查修改檔案的結構與資源釋放路徑；當時尚未在 Windows／Visual Studio 環境編譯，也未進行實際圖片解碼測試。

## Batch 2：JPEG XL、WebP 與 TurboJPEG

### `src/AntiDupl/adJxl.cpp`

- 成功取得的 HGLOBAL 鎖定均由 RAII 釋放，涵蓋錯誤返回路徑。
- 檢查 runner／decoder 建立結果、輸入狀態及輸出緩衝區。
- 解碼前檢查寬、高及 RGBA 輸出大小，避免 `x * y * 4` 溢位。
- vector 配置失敗時安全返回，並檢查 `TView`／`TJxl` 配置結果。
- 每張 JPEG XL 影像的內部 worker 上限設為 2，降低巢狀超額併發。

### `src/AntiDupl/adWebp.cpp`

- 檢查 `GlobalLock` 失敗及空資料；所有成功鎖定的路徑都會釋放。
- 檢查 WebP 寬、高、每像素 4 bytes、輸出 stride 與容量。
- 檢查 `TView`／`TWebp` 配置結果及解碼結果。

### `src/AntiDupl/adTurboJpeg.cpp`

- TurboJPEG handle 初始化失敗時安全返回，析構時只釋放有效 handle。
- 檢查輸入大小、寬、高、輸出容量及 stride，避免尺寸轉換與乘法溢位。
- HGLOBAL 鎖定改為 RAII，錯誤返回及例外路徑都會釋放。
- 檢查 `TView`／`TTurboJpeg` 配置結果。

**原批次驗證狀態：**原 ZIP 完整性測試通過；當時尚未在 Windows／Visual Studio 環境編譯，也未進行實際圖片解碼測試。

## Batch 3：JPEG 2000／OpenJPEG

### `src/AntiDupl/adOpenJpeg.cpp`

- `GlobalLock` 失敗時立即返回；成功鎖定的資源由 RAII 管理。
- OpenJPEG codec、stream 與 image 使用 RAII，避免中途錯誤留下原生資源。
- Blob Read 依剩餘長度計算，避免 `pos + size` 溢位。
- Blob Skip 正確處理正、負位移及 `OPJ_OFF_T` 最小值；Seek 拒絕負位置並允許 EOF。
- 先讀取及檢查影像標頭尺寸，再呼叫 `opj_decode`，避免未檢查尺寸便進入大型解碼配置。
- 檢查 component 數量、資料指標、精度、取樣比例及緩衝區大小，再執行像素交錯／YUV 轉換。
- 檢查 `TView` 配置結果與 stride。

**原批次驗證狀態：**原 ZIP 完整性測試通過；當時尚未在 Windows／Visual Studio 環境編譯，也未進行實際 JPEG 2000 解碼測試。

## Batch 4：PSD 解碼與 PackBits RLE

### `src/AntiDupl/adPsd.cpp`

- PSD v1／v2 都驗證非零尺寸及輸出大小上限，避免只限制 v1 而讓 v2 接受過大的寬、高。
- 驗證色彩模式所需通道數，並限制 RLE offset 項目數。
- PackBits RLE 解碼逐包檢查來源剩餘資料及目的緩衝區剩餘容量，避免重複封包或 literal 封包寫出 row buffer。
- 壓縮與未壓縮資料都要求完整讀取；截斷資料不得視為成功。
- 修正 1-bit row 讀取方式，避免像素映射時讀取超出 packed row 有效範圍。
- 檢查各區段長度、像素數及偏移表數量後才配置記憶體。
- PSD Stream、`TView`、`TPsd` 錯誤路徑均有資源釋放處理；`GlobalLock` 以 RAII 管理。

**原批次驗證狀態：**原 ZIP 完整性測試通過；當時尚未在 Windows／Visual Studio 環境編譯，也未使用 PSD 測試檔確認畫面正確性。

## Batch 5：序列化檔案串流

### `src/AntiDupl/adFileStream.cpp`

- 序列化字串在 resize 前限制為 16 MiB，並拒絕無效長度及 `size_t` 乘法溢位。
- 64-bit 序列化長度在轉換為 `size_t` 前先驗證。
- `ReadFile`／`WriteFile` 使用有界 DWORD 分段處理，避免將 `size_t` 直接截斷成 DWORD。
- 偵測零進度及短讀／短寫。
- 建構子發生例外時關閉並使檔案 handle 失效，避免資源遺留。

**原批次驗證狀態：**當時未在 Windows 編譯或執行測試。原紀錄要求替換時保留既有原始碼編碼；不需要額外加入 BOM。

## Batch 6：圖片資訊資料庫

### `src/AntiDupl/adImageInfoStorage.cpp`

- 在 vector reserve／配置前，將 image-info 資料庫記錄數限制為 1,000,000。
- reserve 或建立記錄時發生配置失敗，轉入既有的 invalid-file-format 錯誤處理路徑。
- 新增記錄時先以暫時的唯一所有權管理物件，再放入擁有清單與 lookup vector，避免部分插入失敗後洩漏。
- lookup vector 插入失敗時，回滾已完成的擁有清單插入。

**相容性影響：**超過 1,000,000 筆 image-info 記錄的舊資料庫會被拒絕。原批次沒有可供驗證的既有使用者資料庫，因此這個上限的相容性影響仍應視實際資料確認。

**原批次驗證狀態：**當時未在 Windows 編譯或執行測試。

## 與目前 GitHub Actions 測試流程的關係

目前 `a_float` 的 `.github/workflows/A_RuntimeTest.yml` 是整合後的原生回歸測試流程，包含演算法準確性、Runtime Safety、候選桶性質、大圖片記憶體壓力及快取格式原始碼契約檢查。這些測試不等同於上述六批解碼器逐格式測試：目前流程沒有因此自動完成 AVIF、HEIF、JXL、WebP、TurboJPEG、JPEG 2000、PSD 等格式的完整測試檔解碼驗證，也不等同於解碼器 fuzzing。

因此，這份紀錄應視為已記錄的防護修改與歷史驗證狀態，不應被解讀為「所有格式、所有輸入及所有硬體環境均已證明安全」。後續若要提高信心，仍需加入各格式的有效檔、截斷檔、畸形尺寸／資料長度及 Alpha 樣本，並在 Windows/MSVC 環境執行實際解碼回歸測試。

## 原始文件整併對照

以下六份歷史文件的內容已整併於本文件，完成套用後可刪除原檔：

- `docs/README-batch1.txt`
- `docs/README-batch2.txt`
- `docs/README-batch3.txt`
- `docs/README-batch4.txt`
- `docs/README-batch5.txt`
- `docs/README-batch6.txt`
