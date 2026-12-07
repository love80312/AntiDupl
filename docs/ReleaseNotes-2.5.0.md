# AntiDupl.NET 2.5.0 發布說明

## 新增演算法

- **Block SSIM（編號 4）**：4 × 4 灰階區塊各自計算 SSIM，以 80% 面積加權平均差異與 20% 最差區域差異組合；支援位移補償。
- **Hybrid（編號 5）**：整體灰階 SSIM 與局部 RGB 色彩區塊比較必須同時通過，差異分數取兩者較大值；不支援位移補償。
- `Dinov2 = 2` 保持原編號，不被新演算法佔用。
- 原有 SquaredSum、SSIM、LocalColor 的比較本體與預設值不變。

## 版本同步

- `src/version.txt`：2.5.0
- WinForms：AssemblyVersion / FileVersion 2.5.0.0，Version 2.5.0
- .NET Core：AssemblyVersion / FileVersion 2.5.0.0，Version 2.5.0
- `docs/version.xml`：2.5.0

Native `AD_VERSION` 與 .NET Core `External.Version` 由建置腳本根據 `src/version.txt` 自動產生，不需要手動新增產生檔。

## 驗證提醒

2.5.0 的新增演算法仍應以代表性圖片集進行功能與品質驗證。建置成功及既有 Runtime Safety Tests 通過，不能取代演算法的誤判率、門檻及位移比對測試。
