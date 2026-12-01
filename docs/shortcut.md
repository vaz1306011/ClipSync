# 捷徑端（iPhone Shortcuts）

ClipSync 的 iPhone 端是 iOS「捷徑」，名稱 **ClipSync v3.1.0**，共 **190 個動作**。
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
| `isWebLink` | 38、42 | 分享的項目是不是 Safari 網頁（`yes`／`no`） |
| `shareResult` | 34、49、54 | 分享上傳的回應 |
| `InitDict` | 104 | 第一次 `/clipboard/meta` 的回應 |
| `lastKnownUpdatedAt` | 106、128、143、177 | 上一次已處理的伺服器 `updatedAt`（判斷電腦端有沒有新內容） |
| `lastUploadedText` | 108、123、175 | 上一次上傳／下載後的手機剪貼簿（判斷文字有沒有變） |
| `lastUploadedSize` | 110、138、176 | 上一次上傳／下載後的手機剪貼簿檔案大小（判斷檔案有沒有變） |
| `lastOtpMessage` | 113、187 | 上一次送出的簡訊內容（避免重複送 `/otp`） |
| `currentClip` | 116 | 本輪迴圈讀到的手機剪貼簿 |
| `Extension` | 118 | `currentClip` 的副檔名（純文字時為空） |
| `CurrentSize` | 135 | `currentClip` 的檔案大小 |
| `MetaDict` | 158 | 本輪 `/clipboard/meta` 回應 |
| `NewUpdatedAt` | 160 | 本輪伺服器 `updatedAt` |
| `RemoteType` | 162 | 本輪伺服器內容種類（`text` / `file`） |
| `RemoteFileName` | 164 | 伺服器檔名（**目前沒有任何動作使用**） |
| `otpMessage` | 184 | 本輪讀到的最近簡訊（多封以 `<<ClipSync:next>>` 串接） |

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

### A2. 從分享表單傳送（24–72）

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
| 32 | └ 如果（符合**任一**） | `sharedExtension` **是** `txt`，或**沒有任何值** → 視為文字（與主迴圈 120 相同的判斷） |
| 33 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 34 | └└ 設定變數 | `shareResult` = 33 的 URL 內容 |
| 35 | └ 否則 | （檔案） |
| 36 | └└ 註解 | `only a web page is turned into its address; an image would fail to become a URL` |
| 37 | └└ 文字 | `no` |
| 38 | └└ 設定變數 | `isWebLink` = `no` |
| 39 | └└ 如果 | `sharedExtension` **是** `html`（Safari 分享的「Safari 網頁」） |
| 40 | └└└ 如果 | `sharedItem` 轉成 URL 後**開頭是** `http`（只在 html 時才轉：影像轉成 URL 會報錯「無法從影像轉換成 URL」而停止捷徑） |
| 41 | └└└└ 文字 | `yes` |
| 42 | └└└└ 設定變數 | `isWebLink` = `yes` |
| 43 | └└└ 結束如果 | |
| 44 | └└ 結束如果 | |
| 45 | └└ 註解 | `a web page or link: send its address as text` |
| 46 | └└ 如果 | `isWebLink` **是** `yes`（網頁 → 送網址文字；其他 → 當檔案送） |
| 47 | └└└ 文字 | `sharedItem` 轉成的 URL |
| 48 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = 47 的文字，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 49 | └└└ 設定變數 | `shareResult` = 48 的 URL 內容 |
| 50 | └└ 否則 | （不是網頁：照片、檔案等當檔案送） |
| 51 | └└└ 文字 | `{sharedName}.{sharedExtension}` |
| 52 | └└└ URL 編碼 | 51 的文字（header 只能放 ASCII，日文等檔名要編碼） |
| 53 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {sharedExtension}`、`X-File-Name: {52}` |
| 54 | └└└ 設定變數 | `shareResult` = 53 的 URL 內容 |
| 55 | └└ 結束如果 | |
| 56 | └ 結束如果 | |
| 57 | └ 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 58 | └ 如果 | `shareResult`（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 59 | └└ 文字 | `{}`（清空設定） |
| 60 | └└ 儲存檔案 | 用 `{}` **覆寫** `ClipSync/clipsync-config.json`（與首次配對相同的位置與設定，不需要刪除權限；下次執行讀不到 `url` 就會重新掃 QR） |
| 61 | └└ 顯示通知 | 「ペアリングキーが一致しません」 |
| 62 | └└ 停止此捷徑 | |
| 63 | └ 結束如果 | |
| 64 | └ 取得辭典 | 從 `shareResult` |
| 65 | └ 取得辭典值 | `updatedAt` |
| 66 | └ 如果 | 65 **有任何值**（Windows 端受理） |
| 67 | └└ 顯示通知 | 「Windows に送信しました」，內容為 `sharedName` |
| 68 | └ 否則 | （回 204：同步暫停或被設定排除） |
| 69 | └└ 顯示通知 | 「Windows が受け付けませんでした」 |
| 70 | └ 結束如果 | |
| 71 | └ 停止此捷徑 | 不進入同步迴圈 |
| 72 | 結束如果 | |

### B. 初始基準（73–113）

| # | 動作 | 內容 |
|---|---|---|
| 73 | 註解 | `first get` |
| 74 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 75 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 76 | 如果 | 74 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 77 | └ 文字 | `{}`（清空設定） |
| 78 | └ 儲存檔案 | 用 `{}` **覆寫** `ClipSync/clipsync-config.json`（與首次配對相同的位置與設定，不需要刪除權限；下次執行讀不到 `url` 就會重新掃 QR） |
| 79 | └ 顯示通知 | 「ペアリングキーが一致しません」 |
| 80 | └ 停止此捷徑 | |
| 81 | 結束如果 | |
| 82 | 註解 | `version check: the Windows app reports the oldest shortcut it works with` |
| 83 | 取得辭典 | 從 74 的 URL 內容 |
| 84 | 取得辭典值 | `minShortcutVersion` |
| 85 | 如果 | 84 **有任何值** |
| 86 | └ 如果 | `shortcutVersion`（數字）**小於** 84（這個捷徑比 Windows 端要求的舊） |
| 87 | └└ 顯示提示 | 「ショートカットの更新が必要です」，有取消按鈕（按取消會停止捷徑） |
| 88 | └└ 註解 | `the README always carries the current share link` |
| 89 | └└ 取得 URL 內容 | `GET https://raw.githubusercontent.com/vaz1306011/ClipSync/main/README.md`（README 的原始內容，發布新捷徑時會更新裡面的共享連結） |
| 90 | └└ 比對文字 | 89 的內容比對 `https://www\.icloud\.com/shortcuts/[0-9a-f]{32}`（只取 32 位十六進位 ID，避開開發說明裡的 `api/records` 範例） |
| 91 | └└ 取得清單中的項目 | 90 的**第一個**相符項目（README「iPhone」段落的連結） |
| 92 | └└ 如果 | 91 **有任何值** |
| 93 | └└└ 打開 URL | 91 的 iCloud 連結（直接開啟捷徑的下載頁） |
| 94 | └└ 否則 | |
| 95 | └└└ 打開 URL | `https://github.com/vaz1306011/ClipSync#iphone`（README 格式改變、取不到連結時的備援） |
| 96 | └└ 結束如果 | |
| 97 | └└ 停止此捷徑 | |
| 98 | └ 結束如果 | |
| 99 | 否則 | （沒有這個欄位 → Windows 端是加入版本檢查前的舊版） |
| 100 | └ 顯示通知 | 「Windows アプリを更新してください」，同步照常繼續 |
| 101 | 結束如果 | |
| 102 | 顯示通知 | 「Windows と同期を開始しました」，內容為 `url`（確認連線與金鑰都正常） |
| 103 | 取得辭典 | 從 URL 內容 |
| 104 | 設定變數 | `InitDict` |
| 105 | 取得辭典值 | `InitDict` 的 `updatedAt` |
| 106 | 設定變數 | `lastKnownUpdatedAt`（先記下電腦端目前版本，所以第一輪不會誤判電腦有新內容） |
| 107 | 取得剪貼簿 | |
| 108 | 設定變數 | `lastUploadedText` = 目前手機剪貼簿（先記下基準，第一輪不會把舊內容當成新複製而上傳） |
| 109 | 取得詳細資料 | 剪貼簿的「檔案大小」 |
| 110 | 設定變數 | `lastUploadedSize` |
| 111 | 註解 | `otp init` |
| 112 | 文字 | 空字串 |
| 113 | 設定變數 | `lastOtpMessage` = 空字串 |

### C. 主迴圈（114–190）

| # | 動作 | 內容 |
|---|---|---|
| 114 | 註解 | `loop start` |
| 115 | 重複 | **99999 次**（`repeat.count`） |
| 116 | 設定變數 | `currentClip` = 剪貼簿 |
| 117 | 取得詳細資料 | `currentClip` 的「副檔名」 |
| 118 | 設定變數 | `Extension` |
| 119 | 註解 | `text` |
| 120 | 如果（符合**任一**） | `Extension` **是** `txt`，或 `Extension` **沒有任何值** → 視為文字 |
| 121 | └ 如果（符合**全部**） | `currentClip` **不是** `lastUploadedText`，且 `currentClip` **有任何值** |
| 122 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`（檔案本文），headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 123 | └└ 設定變數 | `lastUploadedText` = `currentClip` |
| 124 | └└ 註解 | `skip own upload` |
| 125 | └└ 取得辭典 | 從 122 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 126 | └└ 取得辭典值 | `updatedAt` |
| 127 | └└ 如果 | 126 的辭典值**有任何值** |
| 128 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 129 | └└ 結束如果 | |
| 130 | └ 否則 | （空） |
| 131 | └ 結束如果 | |
| 132 | 註解 | `file` |
| 133 | 否則（120 的否則 = 檔案） | |
| 134 | └ 取得詳細資料 | `currentClip` 的「檔案大小」 |
| 135 | └ 設定變數 | `CurrentSize` |
| 136 | └ 如果 | `CurrentSize` **不是** `lastUploadedSize`（單位 B） |
| 137 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {Extension}` |
| 138 | └└ 設定變數 | `lastUploadedSize` = `CurrentSize` |
| 139 | └└ 註解 | `skip own upload` |
| 140 | └└ 取得辭典 | 從 137 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 141 | └└ 取得辭典值 | `updatedAt` |
| 142 | └└ 如果 | 141 的辭典值**有任何值** |
| 143 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 144 | └└ 結束如果 | |
| 145 | └ 否則 | （空） |
| 146 | └ 結束如果 | |
| 147 | 結束如果 | （120 的結束） |
| 148 | 註解 | `download` |
| 149 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 150 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 151 | 如果 | 149 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 152 | └ 文字 | `{}`（清空設定） |
| 153 | └ 儲存檔案 | 用 `{}` **覆寫** `ClipSync/clipsync-config.json`（與首次配對相同的位置與設定，不需要刪除權限；下次執行讀不到 `url` 就會重新掃 QR） |
| 154 | └ 顯示通知 | 「ペアリングキーが一致しません」 |
| 155 | └ 停止此捷徑 | |
| 156 | 結束如果 | |
| 157 | 取得辭典 | |
| 158 | 設定變數 | `MetaDict` |
| 159 | 取得辭典值 | `updatedAt` |
| 160 | 設定變數 | `NewUpdatedAt` = 159 的辭典值（v3.1.0 以前誤接到 163 取 `fileName` 的輸出，`updatedAt` 從未被正確比較，見下方「觀察到的細節」） |
| 161 | 取得辭典值 | `type` |
| 162 | 設定變數 | `RemoteType` |
| 163 | 取得辭典值 | `fileName` |
| 164 | 設定變數 | `RemoteFileName`（未使用） |
| 165 | 如果 | `NewUpdatedAt` **不是** `lastKnownUpdatedAt`（電腦端有新內容） |
| 166 | └ 註解 | `download file` |
| 167 | └ 取得 URL 內容 | `GET {url}/clipboard/data`，header `X-ClipSync-Key: {key}` |
| 168 | └ 如果 | `RemoteType` **是** `file` |
| 169 | └└ 設定剪貼簿 | 167 的 URL 內容（依回應 `Content-Type` 自動變成圖片／檔案） |
| 170 | └ 否則 | |
| 171 | └└ 註解 | `downalod text`（原文拼字） |
| 172 | └└ 設定剪貼簿 | 167 的 URL 內容（文字） |
| 173 | └ 結束如果 | |
| 174 | └ 取得剪貼簿 | 讀回剛寫入的內容 |
| 175 | └ 設定變數 | `lastUploadedText` = 剛寫入後的剪貼簿 |
| 176 | └ 設定變數 | `lastUploadedSize` = 剛寫入後的剪貼簿檔案大小 |
| 177 | └ 設定變數 | `lastKnownUpdatedAt` = `NewUpdatedAt` |
| 178 | 否則 | （空） |
| 179 | 結束如果 | |
| 180 | 註解 | `otp` |
| 181 | 尋找訊息 | 「訊息」App 的訊息，條件：日期在**最近 10 分鐘**內，依日期新到舊排序，不限數量 |
| 182 | 合併文字 | 181 的訊息「內文」，以 `\n<<ClipSync:next>>\n` 串接 |
| 183 | 文字 | 182 的合併文字 |
| 184 | 設定變數 | `otpMessage` |
| 185 | 如果（符合**全部**） | `otpMessage` **不是** `lastOtpMessage`，且 `otpMessage` **有任何值** |
| 186 | └ 取得 URL 內容 | `POST {url}/otp`，body = 183 的文字，header `X-ClipSync-Key: {key}` |
| 187 | └ 設定變數 | `lastOtpMessage` = `otpMessage` |
| 188 | 結束如果 | |
| 189 | 等待 | 沒有設定秒數 → 捷徑預設 **1 秒** |
| 190 | 結束重複 | |

每輪順序固定：**先上傳（手機有新內容才傳）→ 再問電腦有沒有新內容（有才下載）→ 送最近的簡訊給 `/otp` → 等 1 秒**。

## 捷徑 ↔ Windows 端對照

| 捷徑動作 | 呼叫 | Windows 端程式 |
|---|---|---|
| 15–17 | 配對 QR 內容 `{"url","key"}` | `PairingQrCode.cs` `BuildPayload` |
| 74、149 | `GET /clipboard/meta` | `ClipSyncServer.cs` `MapGet("/clipboard/meta")` → `VisibleMeta`；回傳 `ClipboardMetaDto(type, fileName, mimeType, updatedAt)`（camelCase JSON） |
| 33、48、53、122、137 | `POST /clipboard` | `ClipSyncServer.cs` `MapPost("/clipboard")`；受理後回傳 `ToMetaDto(payload)`（64–65、125–128、140–143 讀其 `updatedAt`） |
| 167 | `GET /clipboard/data` | `ClipSyncServer.cs` `MapGet("/clipboard/data")` |
| 186 | `POST /otp` | `ClipSyncServer.cs` `MapPost("/otp")` → `OtpInbox`、`OtpExtractor` |
| 所有請求的 `X-ClipSync-Key` | 驗證 | `ClipSyncServer.cs` `IsAuthorized`；不符時由 `StartAsync` 開頭的中介軟體回 401 與本文 `unauthorized`（58、76、151 判斷） |

### 兩邊必須一致的約定

| 約定 | 捷徑端 | Windows 端 | 改一邊要改另一邊 |
|---|---|---|---|
| 認證 header 名稱 | `X-ClipSync-Key`（33、48、53、74、122、137、149、167、186） | `ClipSyncServer.AuthHeader` | 捷徑 9 個請求都要改 |
| 內容種類 header | `X-Content-Type: text`／`file`（33、48、53、122、137） | `ClipSyncServer.ContentTypeHeader`（只有 `"file"` 走檔案，其他都當文字） | 33、48、53、122、137 |
| 副檔名 header | `X-Extension`（53、137） | `ClipSyncServer.ExtensionHeader`；決定 MIME（`MimeTypesByExtension`）與檔名 `clipboard.<副檔名>`（沒送時改用檔名的副檔名） | 53、137 |
| 檔名 header | 只有分享表單（53）送 `X-File-Name`，值經 URL 編碼（52）；主迴圈 137 沒有送（iOS 剪貼簿不保留檔名） | `ClipSyncServer.FileNameHeader`；`DecodeFileName` 解碼並只留最後一段路徑，有值才覆蓋預設檔名 | 52、53 |
| meta 欄位名 | 讀 `updatedAt`、`type`、`fileName`（105/126/141/159、161、163） | `ClipboardMetaDto` | 159、161、163 的鍵名 |
| meta `type` 值 | 與 `"file"` 比較（168） | `ToMetaDto`（只會是 `"file"` 或 `"text"`） | 168 |
| 端點路徑 | `/clipboard/meta`、`/clipboard`、`/clipboard/data`、`/otp` | `MapGet`／`MapPost` | 33、48、53、74、122、137、149、167、186 |
| 下載回應 | 169、172 直接把 URL 內容設為剪貼簿，靠 `Content-Type` 判斷類型 | 文字 `text/plain; charset=utf-8`；檔案 `payload.MimeType` | MIME 表在 `MimeTypesByExtension`，沒列到的副檔名會變 `application/octet-stream` |
| 金鑰不符的回應 | 與 `unauthorized` 比較（58、76、151） | `StartAsync` 開頭的中介軟體寫出的本文 | 58、76、151 |
| 捷徑版本 | `shortcutVersion`（3）與 meta 的 `minShortcutVersion` 比較（84–86） | `ClipSyncServer.MinShortcutVersion`，由 `ToMetaDto` 放進 meta | 兩側一起改時，3 與 `MinShortcutVersion` 都要調高 |
| 簡訊分隔字串 | `<<ClipSync:next>>`（182） | `OtpInbox` | 182 |
| 配對 QR | 16 取文字、17 解析、19/20 取 `url`/`key` | `PairingQrCode.BuildPayload` JSON 鍵名 `url`、`key` | 10、11、19、20 的鍵名 |
| 輪詢間隔 | 189 等待（預設 1 秒） | 無對應 | 只在捷徑端調 |
| port | 由 QR 的 `url` 帶入 | `AppConfig` 的 Port（預設 913） | 不用改捷徑，重新配對即可 |

## 觀察到的細節（不是已確認的 bug，改邏輯前先知道）

- 122、137 的 `WFJSONValues`（含 `clipboard-image.jepg` 的拼字）是舊版 Base64/JSON 時代的殘留；因為請求本文類型是「檔案」（`WFHTTPBodyType=File`，使用 `currentClip`），實際上不會送出。Windows 端已在 `dda7482` 改為 raw bytes。
- 149、167 這兩個 GET 動作以前也帶著 `WFRequestVariable={currentClip}` 與本文類型「檔案」。剪貼簿是照片時，iOS 會把每一輪的 GET 都算成「分享照片」，一次執行累積約 20 次就以「此動作正在嘗試分享 21 個照片項目」擋下並停止捷徑。已移除這兩個 GET 的本文設定。
- 120 的判斷用「副檔名」：副檔名是 `txt` 或空 → 文字；其他（如 `png`、`heic`、`pdf`）→ 檔案。圖片從相簿複製時副檔名通常有值，所以走檔案分支。
- 文字上傳的判斷看「內容有沒有變」（121），檔案則看「大小有沒有變」（136）；兩個不同大小但不同內容的檔案連續複製不會被偵測到，大小相同的檔案也不會重傳。
- 169 與 172 的動作完全相同，檔案與文字分支目前沒有差別。
- 164 的 `RemoteFileName` 沒有被使用。
- v3.1.0 以前的 160 引用的是 163（取 `fileName`）的輸出，而 163 在 160 之後才執行，所以 `NewUpdatedAt` 拿到的是上一輪的檔名（文字時為空）。電腦端有沒有新內容的判斷因此失準，上傳後的回應 `updatedAt` 也永遠比不上，導致每輪都重新下載、把手機剛複製的內容蓋掉。已改成引用 159。

## 連結沿革（新到舊）

| 日期 | commit | 連結 ID | 備註 |
|---|---|---|---|
| 未發布 | — | — | 上傳後記下回應的 `updatedAt`，不再把自己上傳的內容下載回來（124–129、139–144）；可從分享表單傳送單一項目並保留檔名（24–72）；修正 160 誤接 `fileName` 的引用；Safari 網頁與網址改為以文字送出網址（45–50）；金鑰不符時清空設定檔並通知重新配對，連線成功時通知開始同步（57–63、75–102、150–156）；啟動時比對捷徑版本，太舊時從 README 取出共享連結直接開啟，Windows 端太舊時通知（2–4、82–101）；移除 GET 動作殘留的請求本文，避免複製照片後被 iOS 以分享太多照片為由停止；分享時只把 html（Safari 網頁）轉成網址，避免影像轉 URL 失敗（36–44） |
| — | — | `f55c3e0c46c745fdbeb86d426d88a71f` | 目前版本 ClipSync v3.1.0；新增每輪把最近 10 分鐘的簡訊送到 `/otp` |
| 2026-11-25 | — | `8205c3dfd71549cf9a78eb36c2d4ba07` | ClipSync v3.0.2；設定檔的讀取與儲存統一為「我的iPhone」同一位置 |
| 2026-10-08 | `6d5aa97` | `53703918479549869180d8c095528262` | 讀取在「我的iPhone」、儲存在 iCloud Drive |
| 2026-10-05 前 | — | `8fd10748b3ca494eaf19d899d190c8c3` | |
| 2026-10-03 | `de8026d` | — | 「初回同期の上書き修正版」：修正首次同步時手機內容覆蓋電腦剛複製內容的問題（B 段的初始基準應是這次的修正，但尚未與舊版比對確認） |
| 2026-10-02 | — | `9f1789c0cf96416c…`、`249ea8c75f0445c3a05a082…` | README 早期版本（ID 尾碼已截斷） |
