AntiDupl 圖片旋轉與方向判定測試資料集
====================================

母圖：do_test(1).webp
母圖尺寸：1024 x 1536（RGB，直式 2:3）
資料夾數：8 組
影像檔數：58（包含各組重複放置的基準圖）

自動化測試方式
--------------
本資料集已整合至 tests/native_rotation_dataset.cpp，並由 .github/workflows/A_RuntimeTest.yml 呼叫。
測試程式會讀取 manifest.csv，逐筆將該組 00_reference.png 與變化圖複製到獨立的兩個資料夾，再以 AntiDupl 原生 DLL 執行 BlockSSIM 比對。每次只放入一組兩張圖，避免同源變體互相比對，造成測試結果無法對應 manifest 的預期值。

測試分成硬性判定與觀察記錄：
1. 02_exact_quarter_turns：90、180、270 度無插值旋轉，必須成功配對且方向 enum 必須正確。
2. 06_rotation_plus_other_changes：90、180、270 度的混合變化案例亦列為硬性方向測試；JPEG 壓縮、亮度、縮放等同時存在，可檢查方向判定是否受干擾。
3. 01_same_orientation_no_rotation、05_crop_scale_padding、07_exif_orientation_metadata、08_content_change_controls：若達到比對門檻並形成配對，不得被標示成 90、180、270 度旋轉或鏡像方向。
4. 07_exif_orientation_metadata：四張 JPEG 的像素資料均未旋轉，只變更 EXIF Orientation 標籤。AntiDupl 目前 JPEG 解碼路徑讀取部分 EXIF 文字資訊，但沒有依 Orientation 標籤旋轉像素，因此四張的預期像素方向均為 0 度。這裡測的是「不應把 metadata 誤認為像素旋轉」，不是測試相片檢視器的 EXIF 顯示行為。
5. 04_mirror_controls：水平／垂直鏡像應使用鏡像 enum 或回報方向不確定，不得誤標為純旋轉。雙軸鏡像在像素結果上等同 180 度旋轉，依 enum 定義解讀。
6. 03_arbitrary_angle_rotations，以及 06 組的 5 度案例：AntiDupl 的 adTransformType 僅提供 0／90／180／270 度與鏡像方向 enum，沒有任意角度數值。這些案例只記錄觀察結果，不將近似方向硬性當成精確角度測試。

格式設定
--------
測試時會啟用 JPEG、PNG 與 WEBP。WEBP 必須開啟，否則 01_same_orientation_no_rotation 中的 WebP 變體不會被掃描。adSearchOptions.EXIF 是獨立影像檔案類型，不是 JPEG 的 EXIF Orientation 開關；JPEG metadata 案例仍由 JPEG 格式支援，因此測試不會為此開啟 EXIF 檔案類型。

人工檢查順序
------------
若要在 GUI 手動複核，依序只選取一組資料夾進行搜尋：
1. 01_same_orientation_no_rotation：先確認正常方向不會被錯報旋轉。
2. 02_exact_quarter_turns：確認精確旋轉角度與方向。
3. 07_exif_orientation_metadata：確認 metadata 不會造成錯誤的像素旋轉判定。
4. 04_mirror_controls：分辨鏡像與純旋轉。
5. 03_arbitrary_angle_rotations、05_crop_scale_padding、06_rotation_plus_other_changes：觀察演算法在插值、尺寸及畫質變化下的行為。
6. 08_content_change_controls：確認局部內容替換不會只因大致輪廓相似而被描述成旋轉副本。

角度定義
--------
manifest.csv 的預期角度以順時針為正方向：90 = 順時針 90 度；180 = 旋轉 180 度；270 = 順時針 270 度（等同逆時針 90 度）。這個角度用於說明實際像素變換；鏡像列的預期角度留白。任意角度列記錄實際施加的角度，但不要求 AntiDupl 以離散 enum 精確回報該數值。

檔案
----
- manifest.csv：每張測試圖的變化方式、比較基準、像素預期角度與尺寸。
- SHA256SUMS.txt：58 張圖片及五個資料集支援檔案的 SHA-256 校驗值。
- preview_contact_sheet.jpg：測試圖片總覽。
- source_original.webp：原始上傳母圖。
- source_original.png：母圖的無損 PNG 版本。
