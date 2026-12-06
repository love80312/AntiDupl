AntiDupl - 記憶體安全修正（第四批）
基準分支：a_float
基準提交：ffa20fd69cca2f02deb1dbbe3ee120a01c841b25

本 ZIP 包含完整檔案：src/AntiDupl/adPsd.cpp

修正內容：
- PSD v1/v2 都驗證非零尺寸與輸出大小上限；不再只限制 v1，避免 v2 使用超大寬高。
- 驗證色彩模式所需通道數，並限制 RLE offset 項目數。
- PackBits RLE 解碼逐包檢查來源剩餘資料與目的緩衝區剩餘容量；修正重複封包／literal 封包超出 row buffer 的越界寫入風險。
- 壓縮資料與未壓縮資料都要求完整讀取；截斷資料不再被當成成功。
- 修正 1-bit row 的讀取方式，避免像素映射時讀超出 packed row 有效範圍。
- 檢查各區段長度、像素數與偏移表數量後才配置記憶體。
- PSD Stream、TView、TPsd 的錯誤路徑均有資源釋放處理；GlobalLock 以 RAII 管理。

驗證狀態：ZIP 完整性測試通過；尚未在 Windows / Visual Studio 環境編譯，也未以 PSD 測試檔驗證畫面正確性。
