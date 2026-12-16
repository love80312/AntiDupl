# AntiDupl 精準度證據分析工具

基準版本：`f575dda9deedcb0e6ad5d9ffc8785cd3148437f7`  
適用分支：`a_float`

## 目的

這個工具把既有 Regression 與公開資料集研究產物整理成固定格式的指標報告，避免每次人工讀取多份 CSV，也避免以同一份小型資料集自動挑選正式門檻。

工具只分析既有報告，不會修改 AntiDupl 的正式演算法、門檻、快取、圖片解碼或 WinForms 介面。

## 輸入

### 圖片品質 Regression

必填：

- `image-quality-measurements.csv`

選填：

- `experimental-image-quality-diagnostics.csv`

這兩份檔案來自 `AntiDupl-Image-Quality-Measurement-Results` Actions artifact。

### Copydays 公開研究

選填：

- `copydays_summary.csv`
- `copydays_threshold_operating_points.csv`
- `copydays_feature_research_group_cv.csv`

這些檔案來自公開資料集研究 artifact。工具會把 Native 基準、同資料集 threshold sweep 及 group-held-out OOF 研究分開，不會混成單一精準度數字。

## 執行方式

在專案根目錄執行：

```powershell
python tests/public_benchmark/analyze_accuracy_evidence.py `
  --quality-csv "PATH\image-quality-measurements.csv" `
  --experimental-csv "PATH\experimental-image-quality-diagnostics.csv" `
  --copydays-summary "PATH\copydays_summary.csv" `
  --copydays-operating-points "PATH\copydays_threshold_operating_points.csv" `
  --copydays-group-cv "PATH\copydays_feature_research_group_cv.csv" `
  --output-dir "AntiDupl-Accuracy-Evidence"
```

只分析圖片品質時，可以省略所有 `--copydays-*` 參數。

## 輸出

- `accuracy_review.md`：總結與樣本數警示。
- `quality_fixed_thresholds.csv`：事先固定的門檻網格，不會自動挑選「最佳門檻」。
- `quality_category_performance.csv`：依 blur／blockiness 類別分組。
- `quality_format_performance.csv`：依 PNG／JPEG／WebP 格式分組。
- `quality_score_distributions.csv`：positive／negative／observe 的分數分布。
- `copydays_evidence_summary.csv`：Native 基準、threshold sweep、group OOF 分開列示。

品質指標另附 Wilson 95% 區間，避免 3 個正例或 14 個負例的比例看起來過度確定。

## 判讀規則

1. `observe` 不會被當作正例或負例。
2. `container_truth=invalid` 的圖片會從品質指標混淆矩陣排除；它們仍屬容器／解碼測試。
3. 門檻比較使用 `score > threshold`，不會把剛好等於門檻的分數算成陽性。
4. TID2013 MOS 是主觀品質評分，不能直接轉成二元模糊或區塊效應真值。
5. Copydays 在全資料集上選出的 maximum-F1 或 precision 操作點屬探索結果，不是獨立測試集驗證。
6. 外部 HOG／PDQ 等特徵研究不等於 AntiDupl Native 演算法。尤其 `strict_both_groups_held_out` 與 `full_oof_group_holdout` 是不同評估母體，不能混用。

## 本次既有資料的限制

截至基準 Commit：

- 模糊：42 個正例、14 個負例。
- 區塊效應：3 個正例、17 個負例。
- Copydays：386 張圖片、157 個來源群組、314 個正配對及 73,991 個負配對。

目前樣本不足以證明改低模糊門檻或放寬區塊效應判定不會增加真實圖片誤報。此工具因此不會輸出建議部署門檻，也不會自動修改設定。

## 自我測試

```powershell
python -m unittest discover -s tests/public_benchmark -p "test_analyze_accuracy_evidence.py" -v
```

只使用 Python 標準函式庫，不會增加正式程式相依套件。
