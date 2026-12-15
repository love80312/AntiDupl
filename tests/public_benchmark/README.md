# AntiDupl 公開資料集準確率測試

這是一組**選擇性、手動執行**的外部基準測試工具。它不會改動 AntiDupl 的正式 Native C++ 演算法、正式比對門檻或品質門檻；也不會把公開資料集圖片打包進 GitHub 專案或 Actions 產物。

## 使用的公開資料集

### INRIA Copydays（圖片複製／近似圖片搜尋）

官方資料頁：<https://lear.inrialpes.fr/~jegou/data.php.html#copydays>

- Original：原始圖片。
- Strong：強烈變化圖片。
- Scale + JPEG：官方另提供縮放及 JPEG 品質階梯資料（可選；舊下載鏡像可能無法連線）。
- 不下載 2 GB 的 Cropped 資料，除非後續另行擴充。

資料集使用四位數 block ID 將原圖與副本分組。相同 group ID 的兩張圖片列為正配對，不同 group ID 列為負配對。程式會檢查每組只有一張原始圖，而且每張變化圖都有對應原圖。

`native_copydays_benchmark.cpp` 透過正式 `AntiDupl.dll` 執行五種演算法。舊有輸出保留原本的正式測試門檻：

- `copydays_summary.csv`：各演算法依原有門檻篩選後的 TP、FP、TN、FN、Precision、Recall、Specificity、F1；另附本次較寬掃描門檻與掃描回傳配對數。`searched_images`／`compared_images` 是較寬掃描的搜尋統計，不是舊門檻單獨執行的比較次數。
- `copydays_predicted_pairs.csv`：原有門檻下的命中配對，以及未找出的正例配對；包含來源 group、TP／FP／FN 分類、差異分數及旋轉結果（漏判沒有差異分數）。

各演算法的原有門檻為 SquaredSum=1、SSIM=1、LocalColor=4、BlockSSIM=1、Hybrid=4。這是目前版本的基準觀察值，不是重新校準後的最佳門檻。

### Copydays 診斷式門檻掃描

每種演算法只執行一次較寬門檻的 Native 搜尋，將搜尋結果中的候選配對分數輸出，再由 Python 分析器離線計算 Precision–Recall 曲線與操作點。這樣不需為每一個門檻重複掃描圖片。

| 演算法 | 原有測試門檻 | 診斷掃描上限 |
|---|---:|---:|
| SquaredSum | 1 | 15 |
| SSIM | 1 | 50 |
| LocalColor | 4 | 50 |
| BlockSSIM | 1 | 50 |
| Hybrid | 4 | 50 |

SquaredSum 的掃描上限固定為 15，因為目前選項匯入邏輯會將大於 15 的 SquaredSum 門檻重設為 5；不能用更大的數值假裝完成高門檻掃描。其他四種演算法的比對門檻上限為 50。

新增報表：

- `copydays_threshold_candidate_pairs.csv`：Native 寬門檻掃描收集到的候選配對原始分數。
- `copydays_threshold_sweep.csv`：每個實際分數事件及原有門檻的 TP、FP、TN、FN、Precision、Recall、Specificity、F1。
- `copydays_threshold_pair_scores.csv`：整理後的配對分數，包含 Original／Strong 配對類型。
- `copydays_threshold_operating_points.csv`：原有門檻、最大 F1，以及不同 Precision／Specificity 約束下的最高 Recall 操作點。
- `copydays_threshold_split_breakdown.csv`：選定操作點依 Original–Original、Original–Strong、Strong–Strong 等配對類型拆分的結果。
- `copydays_threshold_unmatched_positives.csv`：掃描上限下仍未回傳的正配對。
- `copydays_threshold_scan_info.csv`：各演算法掃描上限、候選數、正配對回傳數及結果上限檢查。
- `copydays_threshold_analysis.txt`：操作點摘要與解讀限制。

掃描結果上限為 100,000 筆；若達到上限，Native 測試會直接失敗，不會輸出看似完整的 Recall。候選分數欄位使用 API 回傳的 difference；AntiDupl 在配對通過門檻後，可能額外加上 0.000001 的 CRC32 差異註記。分析器會扣除該值作為門檻軸的近似校正；由於 API 沒有提供每筆配對是否加上 CRC 註記的旗標，無法完全還原未註記的原始值，因此報表是診斷用估計值，而不是改動正式計算的分數。舊門檻摘要也用 0.000001 容忍值從寬掃描結果重建；只有落在門檻上下 0.000001 範圍內的極少數邊界配對可能有差異，未另外執行第二次基準搜尋。

**重要限制：**沒有出現在最大掃描結果中的正配對，可能超過掃描門檻，也可能在候選搜尋階段就未被回傳。報表會把它列為 `not_returned_at_scan_max`，不能據此斷言正式演算法永遠無法辨識。這次結果只用於檢視門檻與搜尋行為，不會自動調整正式預設值；新門檻仍須人工抽查配對，並使用獨立資料集驗證。

### TID2013（模糊、壓縮、局部區塊失真）

官方資料頁：<https://www.ponomarenko.info/tid2013.htm>

- 25 張參考圖及 3,000 張失真圖。
- 每種失真五個強度等級。
- MOS 是人工主觀品質分數，分數越高代表人眼評定品質越好。
- 主要觀察 Gaussian blur（08）、JPEG（10）、JPEG2000（11–13）及 local block-wise distortion（15）。

這些 MOS **不是** AntiDupl 模糊或區塊效應偵測器的二元真值。因此所有 `blur_truth` 與 `blockiness_truth` 都保留 `observe`，不會拿 MOS 人為轉成 positive／negative。工具會把 Native 測量 CSV 與 MOS 合併，計算各失真類別的 Spearman 等級相關（SROCC），當作指標研究報告，不作為 CI 通過門檻，也不直接修改正式 threshold。

## 目錄與產物

資料集和解壓檔只放在 Actions runner 暫存目錄：

```text
PublicBenchmarkData/
  Copydays/
    raw/...
    images.csv
    SHA256SUMS.txt
  TID2013_AntiDupl/
    reference_images/...
    distorted_images/...
    manifest.csv
    tid2013_mos.csv
```

Actions 只上傳 CSV 報告、資料集 manifest、SHA-256 清單及文字說明，不上傳原始圖片或完整資料集壓縮檔。TID2013 的 SHA-256 清單涵蓋正規化後的 manifest、MOS 對照表與資料集說明；RAR 解壓時另由 7-Zip 檢查封存檔內容。

## 執行方式

1. 先在本機解壓 ZIP，確認包含既有目錄結構後，再把內容覆蓋到 `a_float` 分支並上傳。
2. 等待該 commit 的 `AntiDupl WinForms Build` 成功。
3. 在 GitHub Actions 手動執行 **AntiDupl Public Dataset Benchmark**；工作流程會先執行不下載資料集的離線 smoke tests。
4. `benchmark_set` 選 `copydays` 可先執行 Copydays 門檻掃描；選 `all` 則同時執行 Copydays + TID2013。
5. 完成後下載 `AntiDupl-Public-Dataset-Benchmark` artifact，查看 CSV 報告及 `copydays_threshold_analysis.txt`。

TID2013 官方 RAR 約 0.9 GB，解壓後約 1.7 GB；選 `all` 會增加下載時間及 runner 工作量。Copydays JPEG 攻擊包是可選項，若舊官方鏡像無法下載，工具會記錄警告並以 Original + Strong 繼續，報告會由 manifest 清楚反映實際納入的資料。

## 本測試的範圍與限制

- Copydays 的配對評估只涵蓋官方資料集所定義的複製關係；它不等於所有真實世界圖片種類，也不測試不同原圖但語意相似的推薦品質。
- Copydays 不含大規模獨立 Flickr distractor 集合，因此這裡的 pairwise 指標不能直接與論文中的 mAP 數字比較。
- TID2013 的失真檔名格式為 `iXX_YY_Z.bmp`（強度 Z=1–5；解析器也容許補零形式），`mos_with_names.txt` 每筆資料以 MOS 分數及檔名對應。準備程式會驗證 25 張參考圖、3,000 張失真圖及 3,000 筆 MOS。
- TID2013 MOS 是主觀品質評分；SROCC 只能顯示 AntiDupl 連續分數與人眼品質排序的關聯，不能證明某個閾值能正確辨識模糊或區塊效應。
- Copydays 門檻掃描是配對層級的診斷，不足以單獨證明新門檻對其他圖片類型、旋轉、模糊、區塊效應、瑕疵或不同圖檔格式都更準確。
- 在確認資料完整性、搜尋結果數未被上限截斷及人工抽查錯誤配對之前，不應據此更改正式演算法或門檻。

## 引用與權利

Copydays：H. Jegou, M. Douze, C. Schmid, “Hamming Embedding and Weak Geometry Consistency for Large Scale Image Search,” ECCV 2008。INRIA 保留資料集中影像的著作權。

TID2013：N. Ponomarenko et al., “Image database TID2013: Peculiarities, results and perspectives,” Signal Processing: Image Communication 30 (2015), 57–77。

請在研究或公開報告中引用原始論文並遵守各資料集原始頁面所載條款。此 ZIP 不包含第三方圖片。
