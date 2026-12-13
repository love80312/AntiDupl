AntiDupl 圖片品質測試資料集
============================

資料集版本：1
母圖來源：generated_synthetic_fallback
母圖尺寸：768 x 1152
圖片案例：55 筆

用途
----
- blur_truth：已知模糊變換標籤；positive/negative 用於觀察，不代表已校準的 AntiDupl 結果。
- blockiness_truth：已知區塊壓力案例標籤；positive/negative 用於觀察，不代表已校準的 AntiDupl 結果。
- container_truth：格式完整性正例/負例；valid/invalid 可用於自動化硬性檢查。
- content_damage_truth：人工植入的內容異常，僅供探索。目前不代表程式必須辨識。
- observe：該案例不作為目前偵測器的硬性正負例，應保留數值供校準。

注意
----
本資料集包含程式合成圖與變換案例，不可單獨視為真實世界準確率證明。
自然格線、像素畫、文字與低對比度案例是重要負例。部分模糊、16x16 邊界、不同壓縮品質等案例先標記 observe，避免未經校準就把預期結果硬寫成測試失敗。

重建
----
python tests/image_quality_dataset/generate_image_quality_dataset.py --clean

如果專案內存在 AntiDupl_Rotation_Test_Dataset/real_image_fixtures 的兩張既有真實圖片，會額外以 observe 標籤納入，不猜測其品質真值。

SHA256SUMS.txt 校驗所有 fixtures 圖片、source_reference.png 及 manifest.csv。
