AntiDupl - 記憶體安全修正（第三批）
基準分支：a_float
基準提交：ffa20fd69cca2f02deb1dbbe3ee120a01c841b25

本 ZIP 包含完整檔案：src/AntiDupl/adOpenJpeg.cpp

修正內容：
- HGLOBAL GlobalLock 失敗時立即返回；所有返回路徑自動 GlobalUnlock。
- OpenJPEG codec、stream、image 使用 RAII 管理，避免中途錯誤留下原生資源。
- Blob Read 使用剩餘長度計算，避免 pos + size 溢位。
- Blob Skip 正確處理正／負位移與 OPJ_OFF_T 最小值；Seek 拒絕負位置並允許 EOF。
- 先讀取並檢查影像標頭尺寸，再呼叫 opj_decode，避免超大影像先進入解碼配置。
- 檢查 component 數量、資料指標、精度、取樣比例及緩衝區大小後才進行像素交錯／YUV 轉換。
- 檢查 TView 配置結果與 stride。

驗證狀態：ZIP 完整性測試通過；尚未在 Windows / Visual Studio 環境編譯，也未進行實際 JPEG 2000 解碼測試。
