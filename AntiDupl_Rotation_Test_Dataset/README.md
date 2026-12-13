AntiDupl 圖片旋轉與方向判定測試資料集
====================================

母圖：do_test(1).webp
母圖尺寸：1024 x 1536（RGB，直式 2:3）
資料集：8 組、58 筆 manifest 記錄（8 張基準圖及 50 張變化圖）
額外真實圖片：2 張，供原生旋轉方向與不同頁面負例測試使用

資料夾
------
- 01_same_orientation_no_rotation：方向不變控制組，含 WebP、JPEG、縮放、色彩、模糊、銳化及雜訊。
- 02_exact_quarter_turns：無插值 90／180／270 度旋轉。
- 03_arbitrary_angle_rotations：1／3／5／10／15／30／45 度順、逆時針旋轉，作為診斷觀察。
- 04_mirror_controls：水平、垂直及雙軸鏡像控制組。
- 05_crop_scale_padding：裁切、縮放及留白控制組。
- 06_rotation_plus_other_changes：旋轉與 JPEG 壓縮、亮度、縮放或模糊的組合。
- 07_exif_orientation_metadata：像素未旋轉、只修改 EXIF Orientation 的 JPEG 控制組。
- 08_content_change_controls：局部內容替換控制組。
- real_image_fixtures：兩張真實圖片，供 tests/native_transform_orientation.cpp 使用。
- legacy_sources/do_test.png：舊測試母圖留存，不參與目前自動化測試。

自動化測試
----------
1. tests/rotation_dataset_contract.ps1 讀取 manifest.csv，檢查 8 組、58 筆記錄、50 張變化圖、四張 EXIF-only 圖片與 WebP 覆蓋。
2. tests/native_rotation_dataset.cpp 逐筆將每組基準圖與變化圖放入獨立的兩圖資料夾，再以正式 AntiDupl.dll 執行 BlockSSIM 比對，避免同源變體彼此配對而污染預期結果。
3. tests/native_transform_orientation.cpp 使用 real_image_fixtures 內兩張圖片，各自產生無損 0／90／180／270 度副本，測試真實圖片的方向辨識；同時保留兩張不同作者資訊頁面的誤配負例。
4. 測試產物放在 Runner 暫存目錄，不會修改資料集原圖。

硬性判定與觀察
--------------
- 02_exact_quarter_turns：三個精確旋轉角度必須成功配對，且方向 enum 必須正確。
- 06_rotation_plus_other_changes：90／180／270 度混合變化案例亦為硬性方向測試。
- 01_same_orientation_no_rotation、05_crop_scale_padding、07_exif_orientation_metadata、08_content_change_controls：若形成配對，不得被誤標為 90／180／270 度純旋轉或鏡像。
- 07_exif_orientation_metadata：像素資料均未旋轉，只修改 EXIF 標籤。AntiDupl 目前 JPEG 解碼路徑保留原始像素方向，因此預期像素旋轉角度均為 0 度；此組不是測試相片檢視器的 EXIF 顯示行為。
- 04_mirror_controls：水平／垂直鏡像應回報鏡像 enum 或方向不確定，不得誤標成純旋轉。雙軸鏡像在像素結果上等同 180 度旋轉。
- 03_arbitrary_angle_rotations 與 06 組的 5 度案例只記錄觀察結果。adTransformType 只有 0／90／180／270 度與鏡像 enum，沒有任意角度數值，不應把估算方向當成精確角度硬性門檻。
- 兩張 real_image_fixtures：每張均測試 0／90／180／270 度，且交換檔案排序，確認方向結果不依賴路徑排序。
- 不同作者資訊頁面負例：以 BlockSSIM、threshold 20 比對，必須維持不配對。

角度定義
--------
manifest.csv 的預期角度以順時針為正方向：90 = 順時針 90 度；180 = 旋轉 180 度；270 = 順時針 270 度（等同逆時針 90 度）。鏡像列的預期角度留白。任意角度列記錄實際施加角度，但不要求 AntiDupl 以離散 enum 精確回報。

SHA-256 校驗範圍
----------------
SHA256SUMS.txt 僅校驗會影響自動化測試結果的輸入：
- 58 張 manifest 測試圖片（包含各組 00_reference.png）。
- 2 張 real_image_fixtures 真實圖片。
- 1 份 manifest.csv。

共 61 筆。README.md、preview_contact_sheet.jpg、source_original.png、source_original.webp、legacy_sources/do_test.png 與 SHA256SUMS.txt 本身不校驗。這些檔案不直接參與目前的自動化測試，修改說明或預覽不應造成 CI 失敗。

manifest.csv 的 SHA-256 以保留 UTF-8 BOM、統一 LF 換行的內容計算。PowerShell 校驗程式也會在計算前將 CRLF 正規化成 LF，避免 Windows checkout 的換行轉換造成誤報；.gitattributes 同時要求 Git 以 LF 還原該 CSV。

檔案
----
- manifest.csv：每張資料集圖片的變化方式、基準、預期角度與尺寸。
- SHA256SUMS.txt：61 筆自動化測試輸入校驗值。
- preview_contact_sheet.jpg：人工檢視用總覽，不參與校驗。
- source_original.png／source_original.webp：母圖來源留存，不參與校驗。
