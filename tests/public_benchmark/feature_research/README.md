# Copydays Feature Research（隔離實驗）

此工具只用於比較研究，不呼叫或修改 AntiDupl 正式演算法。它以同一份 INRIA Copydays Original + Strong manifest，評估全部 386 張圖的 74,305 組無序配對（314 正例、73,991 負例），每組特徵均比較八種旋轉／翻轉方向。

## 比較方法

| 方法 | 定義 |
|---|---|
| DHash64 | 64-bit difference hash，Hamming distance |
| PHash64 | 64-bit DCT perceptual hash，Hamming distance |
| PDQ256 | Meta PDQ 256-bit hash，採 `pdqhash.compute_dihedral` 官方相容 API；另列固定起始門檻 31 bits |
| PDQ256_Quality50 | PDQ 距離；quality ≤49 的圖像配對直接排除；另列 31-bit 固定起始門檻 |
| Gray32_MAE | 32×32 灰階像素平均絕對差 |
| Gray_MultiScale_32_64_128 | 固定權重 0.4×32×32 MAE + 0.4×64×64 MAE + 0.2×128×128 的 16×16 低頻 DCT 特徵差（除以 0.5） |
| GradientMagnitude32_MAE | 32×32 Sobel 梯度幅值平均絕對差 |
| HOG_8x8x8 | 8×8 空間格、每格 8 個 0–180° 無向梯度方向分箱，格內直方圖 L1 正規化 |
| GrayEdge_Hybrid_70_30 | 固定權重 0.7×多解析度灰階 + 0.3×梯度幅值差 |

所有分數皆為「越低越相似」。DHash／pHash 的 Hamming distance 除以 64，PDQ distance 除以 256，範圍均為 0～1；像素與梯度特徵為正規化平均距離，混合特徵沿用固定權重。方法權重在測試前固定，不會從 Copydays 全體正例／負例反向調整。

## 評估方式

1. `copydays_feature_research_pair_scores.csv` 輸出每一組配對的所有方法分數、各方法最佳方向、次佳與最佳方向的分數差（方向歧異度），及 PDQ 最低品質分數。方向分數差較小表示方向不明確，不代表機率。
2. `copydays_feature_research_operating_points.csv` 提供全 74,305 組配對的最大 F1、Precision 99%／99.9%、Specificity 99.9%／99.99% 及零 FP 操作點。這是**全資料集 oracle 門檻**，只能描述排序能力，不代表泛化效果。`average_precision` 是這 74,305 組配對的 pair-ranking AP，不是論文檢索任務中的 mAP，不能與 SSCD 論文 Copydays mAP 直接比較。
3. `copydays_feature_research_group_cv.csv` 同時輸出兩種 5-fold 群組留出結果：
   - `full_oof_group_holdout`：全部 74,305 組配對各驗證一次。每組配對分配至其中一端來源群組所屬的留出折；該折訓練資料會排除所有涉及留出折來源群組的配對。配對另一端群組可以在其他配對中出現在訓練資料，但同一組配對不會同時進入訓練與測試。這個模式保留完整正負樣本比例，作為主要泛化參考。
   - `strict_both_groups_held_out`：只有配對雙方來源群組都在同一留出折時才納入測試。它可觀察更嚴格的雙端未見群組情況，但負配對數量與正負比例不同，Precision 不可直接與全資料集比較。
   每折都只用未觸及該折來源群組的配對校準 F1 門檻。
4. `copydays_feature_research_comparison.csv` 同時列出 Native AntiDupl BlockSSIM 的官方 benchmark 操作點，以及獨立特徵方法結果。`copydays_feature_research_validation.csv` 則記錄資料完整性、方向測試數、執行時間及相依版本。兩者是不同實作，務必同時參照資料與方法說明。

## 外部方法與相依套件

PDQ 使用 Meta PDQ 的 Python binding `pdqhash==0.2.10`，透過 `compute_dihedral(..., resample=True)` 取得八種變換；沒有自行重寫 PDQ，也不將此研究相依套件加入正式程式。Meta 建議起始 Hamming distance ≤31、品質分數 ≤49 的 hash 排除，因此研究同時列出固定 31-bit 操作點，Quality50 方法則排除 q≤49 的配對。Meta 也提醒 PDQ 八方向 hash 不保證完全旋轉不變，DCT 格點對齊可能帶來少量 bit 差異。

其餘依賴只有固定版 Pillow 與 NumPy。這些套件僅由研究 workflow 安裝，不會加入 `src/vcpkg.json`、正式 WinForms 執行檔或正式 DLL。

## 限制

- DHash／pHash／灰階／梯度／HOG 是本研究腳本的參考實作，不是 AntiDupl Native 生產程式碼。
- 灰階縮放固定使用 Pillow LANCZOS，與 AntiDupl 自己的 SIMD 解碼／縮放流程不保證逐像素一致。
- PDQ 輸出會受圖像解碼與縮放實作影響；此處使用 Pillow RGB decode，並讓 `pdqhash` 的 `resample=True` 處理 512px 預縮放。
- Copydays 是公開近似影像基準，不能代表所有真實圖片、損壞圖片、透明度、所有旋轉角度或局部修補情境。
- 任何單一操作點的 Recall 提升都必須同時檢查 FP、Precision、分組 CV 與旋轉方向穩定性；本報告不會自動修改正式演算法或預設門檻。
- 本研究不包含 SSCD 深度模型或 SIFT/ORB 局部匹配；它們需要不同的模型／相依套件及硬體評估，留待第二階段。
- 灰階特徵採固定正方形縮放，與目前 AntiDupl Native 收集器將灰階圖縮放至正方形的輪廓一致；但 Pillow LANCZOS 與 Native SIMD／AreaResize 的像素取樣不同，因此這些特徵分數不能視為 Native BlockSSIM 分數的重現。

## 執行

GitHub Actions workflow：`AntiDupl Copydays Feature Research`。上傳這組新增檔案到 `a_float` 後，push 事件會自動啟動；workflow 會等待同一 SHA 的 WinForms build 成功，使用該 SHA 的 DLL 重跑 Native BlockSSIM，並在同一批 Copydays 檔案上計算研究特徵。報表 Artifact 不包含第三方原始圖片。
