AntiDupl - 記憶體安全修正（第一批）
基準分支：a_float
基準提交：ffa20fd69cca2f02deb1dbbe3ee120a01c841b25

本 ZIP 包含可直接覆蓋的完整檔案，目錄結構對應 repository：

1. src/AntiDupl/adAvif.cpp
   - GlobalLock 失敗時立即返回，並以 RAII 確保各錯誤路徑都會 GlobalUnlock。
   - decoder 與 AVIF RGB pixel buffer 改用自動資源釋放。
   - 解碼前檢查寬高、4 bytes/pixel 與總輸出大小，避免乘法溢位及超大輸出配置。
   - 檢查輸出指標、stride 與 TView 配置結果。

2. src/AntiDupl/adHeif.cpp
   - GlobalLock、libheif 初始化、context、image handle、decoded image、decode options 改用 RAII。
   - 初始化與解碼失敗均走一致的資源釋放路徑。
   - 檢查解碼尺寸、stride、總輸出大小及資料指標。
   - 每張 HEIF 圖片的 libheif 內部解碼執行緒限制為 1，避免與外層收集執行緒巢狀超額併發。
   - 修正含 Alpha 圖片原本以 RGB24 視圖接收 RGBA plane 的格式不一致問題。

3. src/AntiDupl.NET.WinForms/BitmapWorker.cs
   - 檢查 Bitmap 尺寸及配置大小，限制縮圖配置上限為 256 MiB。
   - 移除配置失敗後強制 GC.Collect 再試一次的做法。
   - LockBits / UnlockBits 改為例外安全流程；失敗時 Dispose Bitmap。

驗證狀態：已檢查修改檔案的結構與資源釋放路徑；尚未在 Windows / Visual Studio 環境編譯，也未進行實際圖片解碼測試。

注意：這是第一批修正，不代表已完成整個專案的所有記憶體與硬體風險項目。後續仍需處理 DDS、PSD/TGA、JPEG 2000、JXL、WebP、TurboJPEG、整體檔案載入上限、資料庫載入上限、縮圖快取所有權與上限等項目。
