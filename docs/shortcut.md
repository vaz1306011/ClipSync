# 捷徑端（iPhone Shortcuts）

ClipSync 的 iPhone 端是 iOS「捷徑」，名稱 **ClipSync v3.1.0**，共 **181 個動作**。
目前 [ClipSync.shortcut](ClipSync.shortcut) 已包含尚未發布到分享連結的修改（見文末「連結沿革」的「未發布」列），匯入前需先用 `shortcuts sign --mode anyone` 簽章。
本文件是從實際捷徑檔解析出來的，動作編號與捷徑 App 裡由上到下的順序一致（註解也算一個動作）。

- 分享連結：https://www.icloud.com/shortcuts/f55c3e0c46c745fdbeb86d426d88a71f（README.md「iPhone」段落）
- 原始檔：[ClipSync.shortcut](ClipSync.shortcut)（未簽章 binary plist，由上面連結的 `shortcut` 欄位下載）
- 重新解析：`python scripts/dump_shortcut.py docs/ClipSync.shortcut`
- 更新捷徑後：重新下載檔案、覆蓋 `ClipSync.shortcut`、重跑解析，並更新本文件與 README 連結。

> 取得方式：`https://www.icloud.com/shortcuts/api/records/<連結ID>` 回傳 JSON，其中 `fields.shortcut.value.downloadURL`（把 `${f}` 換成任意檔名）就是未簽章的 plist。

Windows 端程式以「檔案名稱 + 方法名稱」標示位置（例如 `ClipSyncServer.cs` 的 `MapPost("/clipboard")`），不寫行號，避免程式一改就過期。

## 變數

| 變數 | 設定處 | 用途 |
|---|---|---|
| `shortcutVersion` | 4 | 這個捷徑的版本（整數） |
| `url` | 12、21 | Windows 伺服器位址（如 `http://192.168.x.x:913`） |
| `key` | 13、22 | 配對金鑰，放在 `X-ClipSync-Key` header |
| `sharedItem` | 27 | 從分享表單收到的第一個項目 |
| `sharedExtension` | 29 | `sharedItem` 的副檔名 |
| `sharedName` | 31 | `sharedItem` 的名稱（不含副檔名） |
| `shareResult` | 34、40、45 | 分享上傳的回應 |
| `InitDict` | 95 | 第一次 `/clipboard/meta` 的回應 |
| `lastKnownUpdatedAt` | 97、119、134、168 | 上一次已處理的伺服器 `updatedAt`（判斷電腦端有沒有新內容） |
| `lastUploadedText` | 99、114、166 | 上一次上傳／下載後的手機剪貼簿（判斷文字有沒有變） |
| `lastUploadedSize` | 101、129、167 | 上一次上傳／下載後的手機剪貼簿檔案大小（判斷檔案有沒有變） |
| `lastOtpMessage` | 104、178 | 上一次送出的簡訊內容（避免重複送 `/otp`） |
| `currentClip` | 107 | 本輪迴圈讀到的手機剪貼簿 |
| `Extension` | 109 | `currentClip` 的副檔名（純文字時為空） |
| `CurrentSize` | 126 | `currentClip` 的檔案大小 |
| `MetaDict` | 149 | 本輪 `/clipboard/meta` 回應 |
| `NewUpdatedAt` | 151 | 本輪伺服器 `updatedAt` |
| `RemoteType` | 153 | 本輪伺服器內容種類（`text` / `file`） |
| `RemoteFileName` | 155 | 伺服器檔名（**目前沒有任何動作使用**） |
| `otpMessage` | 175 | 本輪讀到的最近簡訊（多封以 `<<ClipSync:next>>` 串接） |

## 動作逐行說明

### A. 初始化與讀取設定（1–23）

| # | 動作 | 內容 |
|---|---|---|
| 1 | 註解 | `init` |
| 2 | 註解 | `shortcut version: raise together with ClipSyncServer.MinShortcutVersion` |
| 3 | 數字 | **1**（這個捷徑的版本，與 Windows 端的 `MinShortcutVersion` 比較） |
| 4 | 設定變數 | `shortcutVersion` |
| 5 | 註解 | `get host config` |
| 6 | 建立資料夾 | 在「我的iPhone」捷徑儲存位置建立 `ClipSync` |
| 7 | 取得檔案 | 「我的iPhone」下的 `ClipSync/clipsync-config.json`，找不到時**不報錯** |
| 8 | 取得辭典值 | 從動作 7 的「檔案」取 `url` |
| 9 | 如果 | 8 的 `url` **有任何值**（設定檔不存在，或金鑰不符時被清成 `{}` → 進入首次配對） |
| 10 | 取得辭典值 | 從「檔案」取 `url` |
| 11 | 取得辭典值 | 從「檔案」取 `key` |
| 12 | 設定變數 | `url` = 10 的結果 |
| 13 | 設定變數 | `key` = 11 的結果 |
| 14 | 否則 | （設定檔不存在或沒有 `url` → 進入首次配對） |
| 15 | 掃描 QR／條碼 | 掃 Windows 托盤「ペアリング QR コードを表示」的 QR |
| 16 | 取得文字 | 從條碼取文字（JSON：`{"url":..., "key":...}`，見 `PairingQrCode.cs` 的 `BuildPayload`） |
| 17 | 取得辭典 | 從文字解析成辭典 |
| 18 | 儲存檔案 | 存到與動作 7 相同的位置（「我的iPhone」的 `ClipSync/clipsync-config.json`），**覆寫**，不詢問位置 |
| 19 | 取得辭典值 | 取 `url` |
| 20 | 取得辭典值 | 取 `key` |
| 21 | 設定變數 | `url` |
| 22 | 設定變數 | `key` |
| 23 | 結束如果 | |

### A2. 從分享表單傳送（24–63）

捷徑設定了「在分享表單中顯示」。從照片、檔案等 App 分享時，只把那一個項目送到 Windows 後就結束；直接執行時「捷徑輸入」為空，整段略過。

| # | 動作 | 內容 |
|---|---|---|
| 24 | 註解 | `share sheet: send the shared item once and stop` |
| 25 | 如果 | 「捷徑輸入」**有任何值**（從分享表單執行時） |
| 26 | └ 取得清單中的項目 | 捷徑輸入的**第一個項目**（Windows 的剪貼簿一次只放一個內容） |
| 27 | └ 設定變數 | `sharedItem` |
| 28 | └ 取得詳細資料 | `sharedItem` 的「副檔名」 |
| 29 | └ 設定變數 | `sharedExtension` |
| 30 | └ 取得詳細資料 | `sharedItem` 的「名稱」（不含副檔名） |
| 31 | └ 設定變數 | `sharedName` |
| 32 | └ 如果（符合**任一**） | `sharedExtension` **是** `txt`，或**沒有任何值** → 視為文字（與主迴圈 111 相同的判斷） |
| 33 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 34 | └└ 設定變數 | `shareResult` = 33 的 URL 內容 |
| 35 | └ 否則 | （檔案） |
| 36 | └└ 註解 | `a web page or link: send its address as text` |
| 37 | └└ 如果 | `sharedItem` 轉成 URL 後**開頭是** `http`（Safari 分享的「Safari 網頁」或網址） |
| 38 | └└└ 文字 | `sharedItem` 轉成的 URL |
| 39 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = 38 的文字，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 40 | └└└ 設定變數 | `shareResult` = 39 的 URL 內容 |
| 41 | └└ 否則 | （一般檔案；檔案 App 分享的檔案轉成 URL 是 `file://`，會走這裡） |
| 42 | └└└ 文字 | `{sharedName}.{sharedExtension}` |
| 43 | └└└ URL 編碼 | 42 的文字（header 只能放 ASCII，日文等檔名要編碼） |
| 44 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {sharedExtension}`、`X-File-Name: {43}` |
| 45 | └└└ 設定變數 | `shareResult` = 44 的 URL 內容 |
| 46 | └└ 結束如果 | |
| 47 | └ 結束如果 | |
| 48 | └ 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 49 | └ 如果 | `shareResult`（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 50 | └└ 文字 | `{}`（清空設定） |
| 51 | └└ 儲存檔案 | 用 `{}` **覆寫** `ClipSync/clipsync-config.json`（與首次配對相同的位置與設定，不需要刪除權限；下次執行讀不到 `url` 就會重新掃 QR） |
| 52 | └└ 顯示通知 | 「ペアリングキーが一致しません」 |
| 53 | └└ 停止此捷徑 | |
| 54 | └ 結束如果 | |
| 55 | └ 取得辭典 | 從 `shareResult` |
| 56 | └ 取得辭典值 | `updatedAt` |
| 57 | └ 如果 | 56 **有任何值**（Windows 端受理） |
| 58 | └└ 顯示通知 | 「Windows に送信しました」，內容為 `sharedName` |
| 59 | └ 否則 | （回 204：同步暫停或被設定排除） |
| 60 | └└ 顯示通知 | 「Windows が受け付けませんでした」 |
| 61 | └ 結束如果 | |
| 62 | └ 停止此捷徑 | 不進入同步迴圈 |
| 63 | 結束如果 | |

### B. 初始基準（64–104）

| # | 動作 | 內容 |
|---|---|---|
| 64 | 註解 | `first get` |
| 65 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 66 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 67 | 如果 | 65 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 68 | └ 文字 | `{}`（清空設定） |
| 69 | └ 儲存檔案 | 用 `{}` **覆寫** `ClipSync/clipsync-config.json`（與首次配對相同的位置與設定，不需要刪除權限；下次執行讀不到 `url` 就會重新掃 QR） |
| 70 | └ 顯示通知 | 「ペアリングキーが一致しません」 |
| 71 | └ 停止此捷徑 | |
| 72 | 結束如果 | |
| 73 | 註解 | `version check: the Windows app reports the oldest shortcut it works with` |
| 74 | 取得辭典 | 從 65 的 URL 內容 |
| 75 | 取得辭典值 | `minShortcutVersion` |
| 76 | 如果 | 75 **有任何值** |
| 77 | └ 如果 | `shortcutVersion`（數字）**小於** 75（這個捷徑比 Windows 端要求的舊） |
| 78 | └└ 顯示提示 | 「ショートカットの更新が必要です」，有取消按鈕（按取消會停止捷徑） |
| 79 | └└ 註解 | `the README always carries the current share link` |
| 80 | └└ 取得 URL 內容 | `GET https://raw.githubusercontent.com/vaz1306011/ClipSync/main/README.md`（README 的原始內容，發布新捷徑時會更新裡面的共享連結） |
| 81 | └└ 比對文字 | 80 的內容比對 `https://www\.icloud\.com/shortcuts/[0-9a-f]{32}`（只取 32 位十六進位 ID，避開開發說明裡的 `api/records` 範例） |
| 82 | └└ 取得清單中的項目 | 81 的**第一個**相符項目（README「iPhone」段落的連結） |
| 83 | └└ 如果 | 82 **有任何值** |
| 84 | └└└ 打開 URL | 82 的 iCloud 連結（直接開啟捷徑的下載頁） |
| 85 | └└ 否則 | |
| 86 | └└└ 打開 URL | `https://github.com/vaz1306011/ClipSync#iphone`（README 格式改變、取不到連結時的備援） |
| 87 | └└ 結束如果 | |
| 88 | └└ 停止此捷徑 | |
| 89 | └ 結束如果 | |
| 90 | 否則 | （沒有這個欄位 → Windows 端是加入版本檢查前的舊版） |
| 91 | └ 顯示通知 | 「Windows アプリを更新してください」，同步照常繼續 |
| 92 | 結束如果 | |
| 93 | 顯示通知 | 「Windows と同期を開始しました」，內容為 `url`（確認連線與金鑰都正常） |
| 94 | 取得辭典 | 從 URL 內容 |
| 95 | 設定變數 | `InitDict` |
| 96 | 取得辭典值 | `InitDict` 的 `updatedAt` |
| 97 | 設定變數 | `lastKnownUpdatedAt`（先記下電腦端目前版本，所以第一輪不會誤判電腦有新內容） |
| 98 | 取得剪貼簿 | |
| 99 | 設定變數 | `lastUploadedText` = 目前手機剪貼簿（先記下基準，第一輪不會把舊內容當成新複製而上傳） |
| 100 | 取得詳細資料 | 剪貼簿的「檔案大小」 |
| 101 | 設定變數 | `lastUploadedSize` |
| 102 | 註解 | `otp init` |
| 103 | 文字 | 空字串 |
| 104 | 設定變數 | `lastOtpMessage` = 空字串 |

### C. 主迴圈（105–181）

| # | 動作 | 內容 |
|---|---|---|
| 105 | 註解 | `loop start` |
| 106 | 重複 | **99999 次**（`repeat.count`） |
| 107 | 設定變數 | `currentClip` = 剪貼簿 |
| 108 | 取得詳細資料 | `currentClip` 的「副檔名」 |
| 109 | 設定變數 | `Extension` |
| 110 | 註解 | `text` |
| 111 | 如果（符合**任一**） | `Extension` **是** `txt`，或 `Extension` **沒有任何值** → 視為文字 |
| 112 | └ 如果（符合**全部**） | `currentClip` **不是** `lastUploadedText`，且 `currentClip` **有任何值** |
| 113 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`（檔案本文），headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 114 | └└ 設定變數 | `lastUploadedText` = `currentClip` |
| 115 | └└ 註解 | `skip own upload` |
| 116 | └└ 取得辭典 | 從 113 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 117 | └└ 取得辭典值 | `updatedAt` |
| 118 | └└ 如果 | 117 的辭典值**有任何值** |
| 119 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 120 | └└ 結束如果 | |
| 121 | └ 否則 | （空） |
| 122 | └ 結束如果 | |
| 123 | 註解 | `file` |
| 124 | 否則（111 的否則 = 檔案） | |
| 125 | └ 取得詳細資料 | `currentClip` 的「檔案大小」 |
| 126 | └ 設定變數 | `CurrentSize` |
| 127 | └ 如果 | `CurrentSize` **不是** `lastUploadedSize`（單位 B） |
| 128 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {Extension}` |
| 129 | └└ 設定變數 | `lastUploadedSize` = `CurrentSize` |
| 130 | └└ 註解 | `skip own upload` |
| 131 | └└ 取得辭典 | 從 128 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 132 | └└ 取得辭典值 | `updatedAt` |
| 133 | └└ 如果 | 132 的辭典值**有任何值** |
| 134 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 135 | └└ 結束如果 | |
| 136 | └ 否則 | （空） |
| 137 | └ 結束如果 | |
| 138 | 結束如果 | （111 的結束） |
| 139 | 註解 | `download` |
| 140 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 141 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 142 | 如果 | 140 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 143 | └ 文字 | `{}`（清空設定） |
| 144 | └ 儲存檔案 | 用 `{}` **覆寫** `ClipSync/clipsync-config.json`（與首次配對相同的位置與設定，不需要刪除權限；下次執行讀不到 `url` 就會重新掃 QR） |
| 145 | └ 顯示通知 | 「ペアリングキーが一致しません」 |
| 146 | └ 停止此捷徑 | |
| 147 | 結束如果 | |
| 148 | 取得辭典 | |
| 149 | 設定變數 | `MetaDict` |
| 150 | 取得辭典值 | `updatedAt` |
| 151 | 設定變數 | `NewUpdatedAt` = 150 的辭典值（v3.1.0 以前誤接到 154 取 `fileName` 的輸出，`updatedAt` 從未被正確比較，見下方「觀察到的細節」） |
| 152 | 取得辭典值 | `type` |
| 153 | 設定變數 | `RemoteType` |
| 154 | 取得辭典值 | `fileName` |
| 155 | 設定變數 | `RemoteFileName`（未使用） |
| 156 | 如果 | `NewUpdatedAt` **不是** `lastKnownUpdatedAt`（電腦端有新內容） |
| 157 | └ 註解 | `download file` |
| 158 | └ 取得 URL 內容 | `GET {url}/clipboard/data`，header `X-ClipSync-Key: {key}` |
| 159 | └ 如果 | `RemoteType` **是** `file` |
| 160 | └└ 設定剪貼簿 | 158 的 URL 內容（依回應 `Content-Type` 自動變成圖片／檔案） |
| 161 | └ 否則 | |
| 162 | └└ 註解 | `downalod text`（原文拼字） |
| 163 | └└ 設定剪貼簿 | 158 的 URL 內容（文字） |
| 164 | └ 結束如果 | |
| 165 | └ 取得剪貼簿 | 讀回剛寫入的內容 |
| 166 | └ 設定變數 | `lastUploadedText` = 剛寫入後的剪貼簿 |
| 167 | └ 設定變數 | `lastUploadedSize` = 剛寫入後的剪貼簿檔案大小 |
| 168 | └ 設定變數 | `lastKnownUpdatedAt` = `NewUpdatedAt` |
| 169 | 否則 | （空） |
| 170 | 結束如果 | |
| 171 | 註解 | `otp` |
| 172 | 尋找訊息 | 「訊息」App 的訊息，條件：日期在**最近 10 分鐘**內，依日期新到舊排序，不限數量 |
| 173 | 合併文字 | 172 的訊息「內文」，以 `\n<<ClipSync:next>>\n` 串接 |
| 174 | 文字 | 173 的合併文字 |
| 175 | 設定變數 | `otpMessage` |
| 176 | 如果（符合**全部**） | `otpMessage` **不是** `lastOtpMessage`，且 `otpMessage` **有任何值** |
| 177 | └ 取得 URL 內容 | `POST {url}/otp`，body = 174 的文字，header `X-ClipSync-Key: {key}` |
| 178 | └ 設定變數 | `lastOtpMessage` = `otpMessage` |
| 179 | 結束如果 | |
| 180 | 等待 | 沒有設定秒數 → 捷徑預設 **1 秒** |
| 181 | 結束重複 | |

每輪順序固定：**先上傳（手機有新內容才傳）→ 再問電腦有沒有新內容（有才下載）→ 送最近的簡訊給 `/otp` → 等 1 秒**。

## 捷徑 ↔ Windows 端對照

| 捷徑動作 | 呼叫 | Windows 端程式 |
|---|---|---|
| 15–17 | 配對 QR 內容 `{"url","key"}` | `PairingQrCode.cs` `BuildPayload` |
| 65、140 | `GET /clipboard/meta` | `ClipSyncServer.cs` `MapGet("/clipboard/meta")` → `VisibleMeta`；回傳 `ClipboardMetaDto(type, fileName, mimeType, updatedAt)`（camelCase JSON） |
| 33、39、44、113、128 | `POST /clipboard` | `ClipSyncServer.cs` `MapPost("/clipboard")`；受理後回傳 `ToMetaDto(payload)`（55–56、116–119、131–134 讀其 `updatedAt`） |
| 158 | `GET /clipboard/data` | `ClipSyncServer.cs` `MapGet("/clipboard/data")` |
| 177 | `POST /otp` | `ClipSyncServer.cs` `MapPost("/otp")` → `OtpInbox`、`OtpExtractor` |
| 所有請求的 `X-ClipSync-Key` | 驗證 | `ClipSyncServer.cs` `IsAuthorized`；不符時由 `StartAsync` 開頭的中介軟體回 401 與本文 `unauthorized`（49、67、142 判斷） |

### 兩邊必須一致的約定

| 約定 | 捷徑端 | Windows 端 | 改一邊要改另一邊 |
|---|---|---|---|
| 認證 header 名稱 | `X-ClipSync-Key`（33、39、44、65、113、128、140、158、177） | `ClipSyncServer.AuthHeader` | 捷徑 9 個請求都要改 |
| 內容種類 header | `X-Content-Type: text`／`file`（33、39、44、113、128） | `ClipSyncServer.ContentTypeHeader`（只有 `"file"` 走檔案，其他都當文字） | 33、39、44、113、128 |
| 副檔名 header | `X-Extension`（44、128） | `ClipSyncServer.ExtensionHeader`；決定 MIME（`MimeTypesByExtension`）與檔名 `clipboard.<副檔名>`（沒送時改用檔名的副檔名） | 44、128 |
| 檔名 header | 只有分享表單（44）送 `X-File-Name`，值經 URL 編碼（43）；主迴圈 128 沒有送（iOS 剪貼簿不保留檔名） | `ClipSyncServer.FileNameHeader`；`DecodeFileName` 解碼並只留最後一段路徑，有值才覆蓋預設檔名 | 43、44 |
| meta 欄位名 | 讀 `updatedAt`、`type`、`fileName`（96/117/132/150、152、154） | `ClipboardMetaDto` | 150、152、154 的鍵名 |
| meta `type` 值 | 與 `"file"` 比較（159） | `ToMetaDto`（只會是 `"file"` 或 `"text"`） | 159 |
| 端點路徑 | `/clipboard/meta`、`/clipboard`、`/clipboard/data`、`/otp` | `MapGet`／`MapPost` | 33、39、44、65、113、128、140、158、177 |
| 下載回應 | 160、163 直接把 URL 內容設為剪貼簿，靠 `Content-Type` 判斷類型 | 文字 `text/plain; charset=utf-8`；檔案 `payload.MimeType` | MIME 表在 `MimeTypesByExtension`，沒列到的副檔名會變 `application/octet-stream` |
| 金鑰不符的回應 | 與 `unauthorized` 比較（49、67、142） | `StartAsync` 開頭的中介軟體寫出的本文 | 49、67、142 |
| 捷徑版本 | `shortcutVersion`（3）與 meta 的 `minShortcutVersion` 比較（75–77） | `ClipSyncServer.MinShortcutVersion`，由 `ToMetaDto` 放進 meta | 兩側一起改時，3 與 `MinShortcutVersion` 都要調高 |
| 簡訊分隔字串 | `<<ClipSync:next>>`（173） | `OtpInbox` | 173 |
| 配對 QR | 16 取文字、17 解析、19/20 取 `url`/`key` | `PairingQrCode.BuildPayload` JSON 鍵名 `url`、`key` | 10、11、19、20 的鍵名 |
| 輪詢間隔 | 180 等待（預設 1 秒） | 無對應 | 只在捷徑端調 |
| port | 由 QR 的 `url` 帶入 | `AppConfig` 的 Port（預設 913） | 不用改捷徑，重新配對即可 |

## 觀察到的細節（不是已確認的 bug，改邏輯前先知道）

- 113、128 的 `WFJSONValues`（含 `clipboard-image.jepg` 的拼字）是舊版 Base64/JSON 時代的殘留；因為請求本文類型是「檔案」（`WFHTTPBodyType=File`，使用 `currentClip`），實際上不會送出。Windows 端已在 `dda7482` 改為 raw bytes。
- 140、158 這兩個 GET 動作以前也帶著 `WFRequestVariable={currentClip}` 與本文類型「檔案」。剪貼簿是照片時，iOS 會把每一輪的 GET 都算成「分享照片」，一次執行累積約 20 次就以「此動作正在嘗試分享 21 個照片項目」擋下並停止捷徑。已移除這兩個 GET 的本文設定。
- 111 的判斷用「副檔名」：副檔名是 `txt` 或空 → 文字；其他（如 `png`、`heic`、`pdf`）→ 檔案。圖片從相簿複製時副檔名通常有值，所以走檔案分支。
- 文字上傳的判斷看「內容有沒有變」（112），檔案則看「大小有沒有變」（127）；兩個不同大小但不同內容的檔案連續複製不會被偵測到，大小相同的檔案也不會重傳。
- 160 與 163 的動作完全相同，檔案與文字分支目前沒有差別。
- 155 的 `RemoteFileName` 沒有被使用。
- v3.1.0 以前的 151 引用的是 154（取 `fileName`）的輸出，而 154 在 151 之後才執行，所以 `NewUpdatedAt` 拿到的是上一輪的檔名（文字時為空）。電腦端有沒有新內容的判斷因此失準，上傳後的回應 `updatedAt` 也永遠比不上，導致每輪都重新下載、把手機剛複製的內容蓋掉。已改成引用 150。

## 連結沿革（新到舊）

| 日期 | commit | 連結 ID | 備註 |
|---|---|---|---|
| 未發布 | — | — | 上傳後記下回應的 `updatedAt`，不再把自己上傳的內容下載回來（115–120、130–135）；可從分享表單傳送單一項目並保留檔名（24–63）；修正 151 誤接 `fileName` 的引用；Safari 網頁與網址改為以文字送出網址（36–41）；金鑰不符時清空設定檔並通知重新配對，連線成功時通知開始同步（48–54、66–93、141–147）；啟動時比對捷徑版本，太舊時從 README 取出共享連結直接開啟，Windows 端太舊時通知（2–4、73–92）；移除 GET 動作殘留的請求本文，避免複製照片後被 iOS 以分享太多照片為由停止 |
| — | — | `f55c3e0c46c745fdbeb86d426d88a71f` | 目前版本 ClipSync v3.1.0；新增每輪把最近 10 分鐘的簡訊送到 `/otp` |
| 2026-11-25 | — | `8205c3dfd71549cf9a78eb36c2d4ba07` | ClipSync v3.0.2；設定檔的讀取與儲存統一為「我的iPhone」同一位置 |
| 2026-10-08 | `6d5aa97` | `53703918479549869180d8c095528262` | 讀取在「我的iPhone」、儲存在 iCloud Drive |
| 2026-10-05 前 | — | `8fd10748b3ca494eaf19d899d190c8c3` | |
| 2026-10-03 | `de8026d` | — | 「初回同期の上書き修正版」：修正首次同步時手機內容覆蓋電腦剛複製內容的問題（B 段的初始基準應是這次的修正，但尚未與舊版比對確認） |
| 2026-10-02 | — | `9f1789c0cf96416c…`、`249ea8c75f0445c3a05a082…` | README 早期版本（ID 尾碼已截斷） |
