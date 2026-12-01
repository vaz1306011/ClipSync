# 捷徑端（iPhone Shortcuts）

ClipSync 的 iPhone 端是 iOS「捷徑」，名稱 **ClipSync v3.1.0**，共 **163 個動作**。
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
| `url` | 8、17 | Windows 伺服器位址（如 `http://192.168.x.x:913`） |
| `key` | 9、18 | 配對金鑰，放在 `X-ClipSync-Key` header |
| `sharedItem` | 23 | 從分享表單收到的第一個項目 |
| `sharedExtension` | 25 | `sharedItem` 的副檔名 |
| `sharedName` | 27 | `sharedItem` 的名稱（不含副檔名） |
| `shareResult` | 30、36、41 | 分享上傳的回應 |
| `InitDict` | 75 | 第一次 `/clipboard/meta` 的回應 |
| `lastKnownUpdatedAt` | 77、99、114、150 | 上一次已處理的伺服器 `updatedAt`（判斷電腦端有沒有新內容） |
| `lastUploadedText` | 79、94、148 | 上一次上傳／下載後的手機剪貼簿（判斷文字有沒有變） |
| `lastUploadedSize` | 81、109、149 | 上一次上傳／下載後的手機剪貼簿檔案大小（判斷檔案有沒有變） |
| `lastOtpMessage` | 84、160 | 上一次送出的簡訊內容（避免重複送 `/otp`） |
| `currentClip` | 87 | 本輪迴圈讀到的手機剪貼簿 |
| `Extension` | 89 | `currentClip` 的副檔名（純文字時為空） |
| `CurrentSize` | 106 | `currentClip` 的檔案大小 |
| `MetaDict` | 131 | 本輪 `/clipboard/meta` 回應 |
| `NewUpdatedAt` | 133 | 本輪伺服器 `updatedAt` |
| `RemoteType` | 135 | 本輪伺服器內容種類（`text` / `file`） |
| `RemoteFileName` | 137 | 伺服器檔名（**目前沒有任何動作使用**） |
| `otpMessage` | 157 | 本輪讀到的最近簡訊（多封以 `<<ClipSync:next>>` 串接） |

## 動作逐行說明

### A. 初始化與讀取設定（1–19）

| # | 動作 | 內容 |
|---|---|---|
| 1 | 註解 | `init` |
| 2 | 註解 | `get host config` |
| 3 | 建立資料夾 | 在「我的iPhone」捷徑儲存位置建立 `ClipSync` |
| 4 | 取得檔案 | 「我的iPhone」下的 `ClipSync/clipsync-config.json`，找不到時**不報錯** |
| 5 | 如果 | 動作 4 的「檔案」**有任何值** |
| 6 | 取得辭典值 | 從「檔案」取 `url` |
| 7 | 取得辭典值 | 從「檔案」取 `key` |
| 8 | 設定變數 | `url` = 6 的結果 |
| 9 | 設定變數 | `key` = 7 的結果 |
| 10 | 否則 | （設定檔不存在 → 進入首次配對） |
| 11 | 掃描 QR／條碼 | 掃 Windows 托盤「ペアリング QR コードを表示」的 QR |
| 12 | 取得文字 | 從條碼取文字（JSON：`{"url":..., "key":...}`，見 `PairingQrCode.cs` 的 `BuildPayload`） |
| 13 | 取得辭典 | 從文字解析成辭典 |
| 14 | 儲存檔案 | 存到與動作 4 相同的位置（「我的iPhone」的 `ClipSync/clipsync-config.json`），**覆寫**，不詢問位置 |
| 15 | 取得辭典值 | 取 `url` |
| 16 | 取得辭典值 | 取 `key` |
| 17 | 設定變數 | `url` |
| 18 | 設定變數 | `key` |
| 19 | 結束如果 | |

### A2. 從分享表單傳送（20–61）

捷徑設定了「在分享表單中顯示」。從照片、檔案等 App 分享時，只把那一個項目送到 Windows 後就結束；直接執行時「捷徑輸入」為空，整段略過。

| # | 動作 | 內容 |
|---|---|---|
| 20 | 註解 | `share sheet: send the shared item once and stop` |
| 21 | 如果 | 「捷徑輸入」**有任何值**（從分享表單執行時） |
| 22 | └ 取得清單中的項目 | 捷徑輸入的**第一個項目**（Windows 的剪貼簿一次只放一個內容） |
| 23 | └ 設定變數 | `sharedItem` |
| 24 | └ 取得詳細資料 | `sharedItem` 的「副檔名」 |
| 25 | └ 設定變數 | `sharedExtension` |
| 26 | └ 取得詳細資料 | `sharedItem` 的「名稱」（不含副檔名） |
| 27 | └ 設定變數 | `sharedName` |
| 28 | └ 如果（符合**任一**） | `sharedExtension` **是** `txt`，或**沒有任何值** → 視為文字（與主迴圈 91 相同的判斷） |
| 29 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 30 | └└ 設定變數 | `shareResult` = 29 的 URL 內容 |
| 31 | └ 否則 | （檔案） |
| 32 | └└ 註解 | `a web page or link: send its address as text` |
| 33 | └└ 如果 | `sharedItem` 轉成 URL 後**開頭是** `http`（Safari 分享的「Safari 網頁」或網址） |
| 34 | └└└ 文字 | `sharedItem` 轉成的 URL |
| 35 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = 34 的文字，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 36 | └└└ 設定變數 | `shareResult` = 35 的 URL 內容 |
| 37 | └└ 否則 | （一般檔案；檔案 App 分享的檔案轉成 URL 是 `file://`，會走這裡） |
| 38 | └└└ 文字 | `{sharedName}.{sharedExtension}` |
| 39 | └└└ URL 編碼 | 38 的文字（header 只能放 ASCII，日文等檔名要編碼） |
| 40 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {sharedExtension}`、`X-File-Name: {39}` |
| 41 | └└└ 設定變數 | `shareResult` = 40 的 URL 內容 |
| 42 | └└ 結束如果 | |
| 43 | └ 結束如果 | |
| 44 | └ 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 45 | └ 如果 | `shareResult`（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 46 | └└ 取得檔案 | 與 4 相同的 `ClipSync/clipsync-config.json` |
| 47 | └└ 如果 | 46 的「檔案」**有任何值** |
| 48 | └└└ 刪除檔案 | 刪除設定檔，不詢問（下次執行會重新掃 QR） |
| 49 | └└ 結束如果 | |
| 50 | └└ 顯示通知 | 「ペアリングキーが一致しません」 |
| 51 | └└ 停止此捷徑 | |
| 52 | └ 結束如果 | |
| 53 | └ 取得辭典 | 從 `shareResult` |
| 54 | └ 取得辭典值 | `updatedAt` |
| 55 | └ 如果 | 54 **有任何值**（Windows 端受理） |
| 56 | └└ 顯示通知 | 「Windows に送信しました」，內容為 `sharedName` |
| 57 | └ 否則 | （回 204：同步暫停或被設定排除） |
| 58 | └└ 顯示通知 | 「Windows が受け付けませんでした」 |
| 59 | └ 結束如果 | |
| 60 | └ 停止此捷徑 | 不進入同步迴圈 |
| 61 | 結束如果 | |

### B. 初始基準（62–84）

| # | 動作 | 內容 |
|---|---|---|
| 62 | 註解 | `first get` |
| 63 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 64 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 65 | 如果 | 63 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 66 | └ 取得檔案 | 與 4 相同的 `ClipSync/clipsync-config.json` |
| 67 | └ 如果 | 66 的「檔案」**有任何值** |
| 68 | └└ 刪除檔案 | 刪除設定檔，不詢問（下次執行會重新掃 QR） |
| 69 | └ 結束如果 | |
| 70 | └ 顯示通知 | 「ペアリングキーが一致しません」 |
| 71 | └ 停止此捷徑 | |
| 72 | 結束如果 | |
| 73 | 顯示通知 | 「Windows と同期を開始しました」，內容為 `url`（確認連線與金鑰都正常） |
| 74 | 取得辭典 | 從 URL 內容 |
| 75 | 設定變數 | `InitDict` |
| 76 | 取得辭典值 | `InitDict` 的 `updatedAt` |
| 77 | 設定變數 | `lastKnownUpdatedAt`（先記下電腦端目前版本，所以第一輪不會誤判電腦有新內容） |
| 78 | 取得剪貼簿 | |
| 79 | 設定變數 | `lastUploadedText` = 目前手機剪貼簿（先記下基準，第一輪不會把舊內容當成新複製而上傳） |
| 80 | 取得詳細資料 | 剪貼簿的「檔案大小」 |
| 81 | 設定變數 | `lastUploadedSize` |
| 82 | 註解 | `otp init` |
| 83 | 文字 | 空字串 |
| 84 | 設定變數 | `lastOtpMessage` = 空字串 |

### C. 主迴圈（85–163）

| # | 動作 | 內容 |
|---|---|---|
| 85 | 註解 | `loop start` |
| 86 | 重複 | **99999 次**（`repeat.count`） |
| 87 | 設定變數 | `currentClip` = 剪貼簿 |
| 88 | 取得詳細資料 | `currentClip` 的「副檔名」 |
| 89 | 設定變數 | `Extension` |
| 90 | 註解 | `text` |
| 91 | 如果（符合**任一**） | `Extension` **是** `txt`，或 `Extension` **沒有任何值** → 視為文字 |
| 92 | └ 如果（符合**全部**） | `currentClip` **不是** `lastUploadedText`，且 `currentClip` **有任何值** |
| 93 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`（檔案本文），headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 94 | └└ 設定變數 | `lastUploadedText` = `currentClip` |
| 95 | └└ 註解 | `skip own upload` |
| 96 | └└ 取得辭典 | 從 93 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 97 | └└ 取得辭典值 | `updatedAt` |
| 98 | └└ 如果 | 97 的辭典值**有任何值** |
| 99 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 100 | └└ 結束如果 | |
| 101 | └ 否則 | （空） |
| 102 | └ 結束如果 | |
| 103 | 註解 | `file` |
| 104 | 否則（91 的否則 = 檔案） | |
| 105 | └ 取得詳細資料 | `currentClip` 的「檔案大小」 |
| 106 | └ 設定變數 | `CurrentSize` |
| 107 | └ 如果 | `CurrentSize` **不是** `lastUploadedSize`（單位 B） |
| 108 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {Extension}` |
| 109 | └└ 設定變數 | `lastUploadedSize` = `CurrentSize` |
| 110 | └└ 註解 | `skip own upload` |
| 111 | └└ 取得辭典 | 從 108 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 112 | └└ 取得辭典值 | `updatedAt` |
| 113 | └└ 如果 | 112 的辭典值**有任何值** |
| 114 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 115 | └└ 結束如果 | |
| 116 | └ 否則 | （空） |
| 117 | └ 結束如果 | |
| 118 | 結束如果 | （91 的結束） |
| 119 | 註解 | `download` |
| 120 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 121 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 122 | 如果 | 120 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 123 | └ 取得檔案 | 與 4 相同的 `ClipSync/clipsync-config.json` |
| 124 | └ 如果 | 123 的「檔案」**有任何值** |
| 125 | └└ 刪除檔案 | 刪除設定檔，不詢問（下次執行會重新掃 QR） |
| 126 | └ 結束如果 | |
| 127 | └ 顯示通知 | 「ペアリングキーが一致しません」 |
| 128 | └ 停止此捷徑 | |
| 129 | 結束如果 | |
| 130 | 取得辭典 | |
| 131 | 設定變數 | `MetaDict` |
| 132 | 取得辭典值 | `updatedAt` |
| 133 | 設定變數 | `NewUpdatedAt` = 132 的辭典值（v3.1.0 以前誤接到 136 取 `fileName` 的輸出，`updatedAt` 從未被正確比較，見下方「觀察到的細節」） |
| 134 | 取得辭典值 | `type` |
| 135 | 設定變數 | `RemoteType` |
| 136 | 取得辭典值 | `fileName` |
| 137 | 設定變數 | `RemoteFileName`（未使用） |
| 138 | 如果 | `NewUpdatedAt` **不是** `lastKnownUpdatedAt`（電腦端有新內容） |
| 139 | └ 註解 | `download file` |
| 140 | └ 取得 URL 內容 | `GET {url}/clipboard/data`，header `X-ClipSync-Key: {key}` |
| 141 | └ 如果 | `RemoteType` **是** `file` |
| 142 | └└ 設定剪貼簿 | 140 的 URL 內容（依回應 `Content-Type` 自動變成圖片／檔案） |
| 143 | └ 否則 | |
| 144 | └└ 註解 | `downalod text`（原文拼字） |
| 145 | └└ 設定剪貼簿 | 140 的 URL 內容（文字） |
| 146 | └ 結束如果 | |
| 147 | └ 取得剪貼簿 | 讀回剛寫入的內容 |
| 148 | └ 設定變數 | `lastUploadedText` = 剛寫入後的剪貼簿 |
| 149 | └ 設定變數 | `lastUploadedSize` = 剛寫入後的剪貼簿檔案大小 |
| 150 | └ 設定變數 | `lastKnownUpdatedAt` = `NewUpdatedAt` |
| 151 | 否則 | （空） |
| 152 | 結束如果 | |
| 153 | 註解 | `otp` |
| 154 | 尋找訊息 | 「訊息」App 的訊息，條件：日期在**最近 10 分鐘**內，依日期新到舊排序，不限數量 |
| 155 | 合併文字 | 154 的訊息「內文」，以 `\n<<ClipSync:next>>\n` 串接 |
| 156 | 文字 | 155 的合併文字 |
| 157 | 設定變數 | `otpMessage` |
| 158 | 如果（符合**全部**） | `otpMessage` **不是** `lastOtpMessage`，且 `otpMessage` **有任何值** |
| 159 | └ 取得 URL 內容 | `POST {url}/otp`，body = 156 的文字，header `X-ClipSync-Key: {key}` |
| 160 | └ 設定變數 | `lastOtpMessage` = `otpMessage` |
| 161 | 結束如果 | |
| 162 | 等待 | 沒有設定秒數 → 捷徑預設 **1 秒** |
| 163 | 結束重複 | |

每輪順序固定：**先上傳（手機有新內容才傳）→ 再問電腦有沒有新內容（有才下載）→ 送最近的簡訊給 `/otp` → 等 1 秒**。

## 捷徑 ↔ Windows 端對照

| 捷徑動作 | 呼叫 | Windows 端程式 |
|---|---|---|
| 11–13 | 配對 QR 內容 `{"url","key"}` | `PairingQrCode.cs` `BuildPayload` |
| 63、120 | `GET /clipboard/meta` | `ClipSyncServer.cs` `MapGet("/clipboard/meta")` → `VisibleMeta`；回傳 `ClipboardMetaDto(type, fileName, mimeType, updatedAt)`（camelCase JSON） |
| 29、35、40、93、108 | `POST /clipboard` | `ClipSyncServer.cs` `MapPost("/clipboard")`；受理後回傳 `ToMetaDto(payload)`（53–54、96–99、111–114 讀其 `updatedAt`） |
| 140 | `GET /clipboard/data` | `ClipSyncServer.cs` `MapGet("/clipboard/data")` |
| 159 | `POST /otp` | `ClipSyncServer.cs` `MapPost("/otp")` → `OtpInbox`、`OtpExtractor` |
| 所有請求的 `X-ClipSync-Key` | 驗證 | `ClipSyncServer.cs` `IsAuthorized`；不符時由 `StartAsync` 開頭的中介軟體回 401 與本文 `unauthorized`（45、65、122 判斷） |

### 兩邊必須一致的約定

| 約定 | 捷徑端 | Windows 端 | 改一邊要改另一邊 |
|---|---|---|---|
| 認證 header 名稱 | `X-ClipSync-Key`（29、35、40、63、93、108、120、140、159） | `ClipSyncServer.AuthHeader` | 捷徑 9 個請求都要改 |
| 內容種類 header | `X-Content-Type: text`／`file`（29、35、40、93、108） | `ClipSyncServer.ContentTypeHeader`（只有 `"file"` 走檔案，其他都當文字） | 29、35、40、93、108 |
| 副檔名 header | `X-Extension`（40、108） | `ClipSyncServer.ExtensionHeader`；決定 MIME（`MimeTypesByExtension`）與檔名 `clipboard.<副檔名>`（沒送時改用檔名的副檔名） | 40、108 |
| 檔名 header | 只有分享表單（40）送 `X-File-Name`，值經 URL 編碼（39）；主迴圈 108 沒有送（iOS 剪貼簿不保留檔名） | `ClipSyncServer.FileNameHeader`；`DecodeFileName` 解碼並只留最後一段路徑，有值才覆蓋預設檔名 | 39、40 |
| meta 欄位名 | 讀 `updatedAt`、`type`、`fileName`（76/97/112/132、134、136） | `ClipboardMetaDto` | 132、134、136 的鍵名 |
| meta `type` 值 | 與 `"file"` 比較（141） | `ToMetaDto`（只會是 `"file"` 或 `"text"`） | 141 |
| 端點路徑 | `/clipboard/meta`、`/clipboard`、`/clipboard/data`、`/otp` | `MapGet`／`MapPost` | 29、35、40、63、93、108、120、140、159 |
| 下載回應 | 142、145 直接把 URL 內容設為剪貼簿，靠 `Content-Type` 判斷類型 | 文字 `text/plain; charset=utf-8`；檔案 `payload.MimeType` | MIME 表在 `MimeTypesByExtension`，沒列到的副檔名會變 `application/octet-stream` |
| 金鑰不符的回應 | 與 `unauthorized` 比較（45、65、122） | `StartAsync` 開頭的中介軟體寫出的本文 | 45、65、122 |
| 簡訊分隔字串 | `<<ClipSync:next>>`（155） | `OtpInbox` | 155 |
| 配對 QR | 12 取文字、13 解析、15/16 取 `url`/`key` | `PairingQrCode.BuildPayload` JSON 鍵名 `url`、`key` | 6、7、15、16 的鍵名 |
| 輪詢間隔 | 162 等待（預設 1 秒） | 無對應 | 只在捷徑端調 |
| port | 由 QR 的 `url` 帶入 | `AppConfig` 的 Port（預設 913） | 不用改捷徑，重新配對即可 |

## 觀察到的細節（不是已確認的 bug，改邏輯前先知道）

- 93、108、120、140 的 `WFJSONValues`（含 `clipboard-image.jepg` 的拼字）是舊版 Base64/JSON 時代的殘留；因為請求本文類型是「檔案」（`WFHTTPBodyType=File`，使用 `currentClip`），實際上不會送出。Windows 端已在 `dda7482` 改為 raw bytes。
- 120、140 這兩個 GET 動作也帶著 `WFRequestVariable={currentClip}` 與本文類型「檔案」，GET 通常不會送 body，但若伺服器行為異常可先檢查這裡。
- 91 的判斷用「副檔名」：副檔名是 `txt` 或空 → 文字；其他（如 `png`、`heic`、`pdf`）→ 檔案。圖片從相簿複製時副檔名通常有值，所以走檔案分支。
- 文字上傳的判斷看「內容有沒有變」（92），檔案則看「大小有沒有變」（107）；兩個不同大小但不同內容的檔案連續複製不會被偵測到，大小相同的檔案也不會重傳。
- 142 與 145 的動作完全相同，檔案與文字分支目前沒有差別。
- 137 的 `RemoteFileName` 沒有被使用。
- v3.1.0 以前的 133 引用的是 136（取 `fileName`）的輸出，而 136 在 133 之後才執行，所以 `NewUpdatedAt` 拿到的是上一輪的檔名（文字時為空）。電腦端有沒有新內容的判斷因此失準，上傳後的回應 `updatedAt` 也永遠比不上，導致每輪都重新下載、把手機剛複製的內容蓋掉。已改成引用 132。

## 連結沿革（新到舊）

| 日期 | commit | 連結 ID | 備註 |
|---|---|---|---|
| 未發布 | — | — | 上傳後記下回應的 `updatedAt`，不再把自己上傳的內容下載回來（95–100、110–115）；可從分享表單傳送單一項目並保留檔名（20–61）；修正 133 誤接 `fileName` 的引用；Safari 網頁與網址改為以文字送出網址（32–37）；金鑰不符時刪除設定檔並通知重新配對，連線成功時通知開始同步（44–52、64–73、121–129） |
| — | — | `f55c3e0c46c745fdbeb86d426d88a71f` | 目前版本 ClipSync v3.1.0；新增每輪把最近 10 分鐘的簡訊送到 `/otp` |
| 2026-11-25 | — | `8205c3dfd71549cf9a78eb36c2d4ba07` | ClipSync v3.0.2；設定檔的讀取與儲存統一為「我的iPhone」同一位置 |
| 2026-10-08 | `6d5aa97` | `53703918479549869180d8c095528262` | 讀取在「我的iPhone」、儲存在 iCloud Drive |
| 2026-10-05 前 | — | `8fd10748b3ca494eaf19d899d190c8c3` | |
| 2026-10-03 | `de8026d` | — | 「初回同期の上書き修正版」：修正首次同步時手機內容覆蓋電腦剛複製內容的問題（B 段的初始基準應是這次的修正，但尚未與舊版比對確認） |
| 2026-10-02 | — | `9f1789c0cf96416c…`、`249ea8c75f0445c3a05a082…` | README 早期版本（ID 尾碼已截斷） |
