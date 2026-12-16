# AntiDupl vcpkg 二進位快取修正

- Repository：`love80312/AntiDupl`
- Branch：`a_float`
- 基準 Commit：`7d9ea4815fe2f544c048bab46c1f693dbca03378`
- Commit 訊息：`精準度修正檔案`
- 修改檔案：`.github/workflows/A_CI.yml`

## 已確認的根因

本次建置 #215 的 `.vcpkg-cache` 外層 GitHub Actions 快取命中既有固定 Key。vcpkg 仍依每個套件的 ABI Hash 檢查是否能安全重用；當 ABI 不同時，它正確地拒絕舊二進位套件並重新編譯。

建置完成日誌最後顯示 `Cache hit occurred on the primary key ..., not saving cache.`。這代表外層快取命中原 Key，因此 GitHub 不會用新內容覆寫該快取。此次新 ABI 的套件雖已編譯，卻沒有形成下一次可還原的新快照。

比較 #214 與 #215 的 vcpkg 日誌，兩次實際偵測到的 v143 編譯器都是 `14.44.35207`，但套件 ABI Hash 已不同。vcpkg ABI 會考慮編譯器、port 內容、triplet、相依套件及建置工具版本；目前日誌不足以把 ABI 變化歸因於單一環境元件，因此本修正不猜測或硬編碼特定 ABI 原因。

## 修正內容

1. 將單一步驟 `actions/cache@v5` 改為 `actions/cache/restore@v5` 與 `actions/cache/save@v5`，讓還原與儲存時機分開控制。
2. 快取輸入指紋包含 `src/vcpkg.json`、`src/triplets/**` 及 `src/ports/**`。自訂 overlay port 修改會切換快取群組。
3. 還原時優先選取同一組輸入的最新快照；若沒有，回退到相同 vcpkg baseline 的既有快取，包含原本的舊 Key。vcpkg 仍會逐套件比對 ABI，不會因為外層快取命中就強制使用舊二進位檔。
4. 原生核心建置步驟結束後，對 `.vcpkg-cache` 每個檔案計算 SHA256，再計算整個快取內容的指紋；列舉時包含隱藏檔，並以 Ordinal 順序排序，避免 Runner 地區排序設定影響 Key。
5. 指紋步驟與保存步驟在未取消的情況下，即使原生核心建置失敗也會執行。vcpkg 已成功產生的套件封存檔仍可保存，避免後續因核心連結或其他建置錯誤而重建已完成的相依套件；取消工作則不保存。
6. 儲存 Key 使用內容指紋。若套件快取內容沒有變化，Key 不變，GitHub 不會重複保存相同快照；只有新增或變更二進位快取檔案時才會建立新快照。
7. 移除外層快取 Key 對 `VCToolsVersion.default.txt` 的依賴。該版本代表 MSBuild 使用的預設 MSVC；而 repo 的 vcpkg triplet 明確指定 v143，日誌顯示 vcpkg 實際偵測的是另一個 v143 編譯器。套件相容性應由 vcpkg ABI Hash 判斷，而不是使用不代表 vcpkg 實際編譯器的外層版本字串。
8. 不修改 C++／C# 原始碼、vcpkg 套件版本、triplet 內容、演算法門檻、測試範圍或 Portable 封裝流程。

## 預期執行方式

- 第一次套用後：優先還原可用的舊快取。ABI 不相符的套件仍會重新編譯；原生核心建置步驟結束後，已完成的二進位快取內容會得到新的內容指紋並保存，即使核心建置後段失敗也不會丟棄已完成的套件快取。
- 下一次相同環境建置：還原最新快照，ABI 相符的套件應直接重用。因為內容指紋相同，儲存步驟會遇到已存在的相同 Key，不會再複製一份相同快取。
- 未來若 runner／工具鏈使 ABI 改變：vcpkg 會安全地重建不相符套件；內容指紋改變後才保存下一個快照。

## 上傳後的驗證方式

在 `A_CI.yml` 的 Actions 日誌檢查：

1. `還原 vcpkg 二進位快取快照` 應顯示還原到相同輸入群組的快照；第一次執行可能使用舊 Key 前綴。
2. `編譯原生圖片比對核心` 中，已在快取的 ABI 相符套件應出現毫秒級安裝時間，不應再次完整建置 `simd` 等套件。
3. `計算 vcpkg 二進位快取內容指紋` 應列出快取檔數量及內容 SHA256。
4. `儲存變更後的 vcpkg 二進位快取快照` 第一次有新增內容時應建立新快取；下一次內容未變時，應顯示該 Key 已存在並略過重複儲存。

## 驗證限制

此交付已在本機檢查 YAML 結構、快取 Key、步驟順序與 ZIP 完整性；目前未在 GitHub Runner 執行 Windows/MSVC/vcpkg 建置，因此「下一次 `simd` 是否命中 ABI 快取」仍須由你上傳後的第一輪及第二輪 Actions 日誌確認。
