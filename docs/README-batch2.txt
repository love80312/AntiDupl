AntiDupl - 記憶體安全修正（第二批）
基準分支：a_float
基準提交：ffa20fd69cca2f02deb1dbbe3ee120a01c841b25

本 ZIP 包含 3 個可直接覆蓋的完整檔案：

1. src/AntiDupl/adJxl.cpp
   - 所有成功取得的 HGLOBAL 鎖定均由 RAII 釋放，包含所有錯誤返回路徑。
   - 檢查 runner / decoder 建立結果、輸入狀態與輸出緩衝區。
   - 解碼前檢查寬高與 RGBA 輸出大小，避免 x*y*4 溢位。
   - vector 配置失敗時安全返回；TView / TJxl 配置結果均檢查。
   - JPEG XL 每張影像的內部 worker 上限為 2，降低外層多執行緒下的巢狀超額併發。

2. src/AntiDupl/adWebp.cpp
   - GlobalLock 失敗與空資料檢查，所有路徑一致 GlobalUnlock。
   - 檢查 WebP 寬高、4 bytes/pixel、輸出 stride 與容量。
   - 檢查 TView / TWebp 配置結果及解碼結果。

3. src/AntiDupl/adTurboJpeg.cpp
   - TurboJPEG handle 初始化失敗時安全返回，析構時僅釋放有效 handle。
   - 檢查輸入大小、寬高、輸出容量及 stride，避免尺寸轉換與乘法溢位。
   - HGLOBAL 鎖定改為 RAII，例外／錯誤返回時皆能釋放。
   - 檢查 TView / TTurboJpeg 配置結果。

驗證狀態：ZIP 完整性測試通過；尚未在 Windows / Visual Studio 環境編譯，也未進行實際圖片解碼測試。

本批不包含 JPEG 2000、DDS、PSD/TGA、檔案整體載入上限、資料庫載入上限、縮圖快取所有權等其他待修項目。
