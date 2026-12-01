# 捷徑端（iPhone Shortcuts）

ClipSync 的 iPhone 端是 iOS「捷徑」，名稱 **ClipSync v3.1.0**，共 **128 個動作**。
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
| `shareResult` | 30、35 | 分享上傳的回應 |
| `InitDict` | 49 | 第一次 `/clipboard/meta` 的回應 |
| `lastKnownUpdatedAt` | 51、73、88、115 | 上一次已處理的伺服器 `updatedAt`（判斷電腦端有沒有新內容） |
| `lastUploadedText` | 53、68、113 | 上一次上傳／下載後的手機剪貼簿（判斷文字有沒有變） |
| `lastUploadedSize` | 55、83、114 | 上一次上傳／下載後的手機剪貼簿檔案大小（判斷檔案有沒有變） |
| `lastOtpMessage` | 58、125 | 上一次送出的簡訊內容（避免重複送 `/otp`） |
| `currentClip` | 61 | 本輪迴圈讀到的手機剪貼簿 |
| `Extension` | 63 | `currentClip` 的副檔名（純文字時為空） |
| `CurrentSize` | 80 | `currentClip` 的檔案大小 |
| `MetaDict` | 96 | 本輪 `/clipboard/meta` 回應 |
| `NewUpdatedAt` | 98 | 本輪伺服器 `updatedAt` |
| `RemoteType` | 100 | 本輪伺服器內容種類（`text` / `file`） |
| `RemoteFileName` | 102 | 伺服器檔名（**目前沒有任何動作使用**） |
| `otpMessage` | 122 | 本輪讀到的最近簡訊（多封以 `<<ClipSync:next>>` 串接） |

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

### A2. 從分享表單傳送（20–45）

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
| 28 | └ 如果（符合**任一**） | `sharedExtension` **是** `txt`，或**沒有任何值** → 視為文字（與主迴圈 65 相同的判斷） |
| 29 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 30 | └└ 設定變數 | `shareResult` = 29 的 URL 內容 |
| 31 | └ 否則 | （檔案） |
| 32 | └└ 文字 | `{sharedName}.{sharedExtension}` |
| 33 | └└ URL 編碼 | 32 的文字（header 只能放 ASCII，日文等檔名要編碼） |
| 34 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {sharedExtension}`、`X-File-Name: {33}` |
| 35 | └└ 設定變數 | `shareResult` = 34 的 URL 內容 |
| 36 | └ 結束如果 | |
| 37 | └ 取得辭典 | 從 `shareResult` |
| 38 | └ 取得辭典值 | `updatedAt` |
| 39 | └ 如果 | 38 **有任何值**（Windows 端受理） |
| 40 | └└ 顯示通知 | 「Windows に送信しました」，內容為 `sharedName` |
| 41 | └ 否則 | （回 204：同步暫停或被設定排除） |
| 42 | └└ 顯示通知 | 「Windows が受け付けませんでした」 |
| 43 | └ 結束如果 | |
| 44 | └ 停止此捷徑 | 不進入同步迴圈 |
| 45 | 結束如果 | |

### B. 初始基準（46–58）

| # | 動作 | 內容 |
|---|---|---|
| 46 | 註解 | `first get` |
| 47 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 48 | 取得辭典 | 從 URL 內容 |
| 49 | 設定變數 | `InitDict` |
| 50 | 取得辭典值 | `InitDict` 的 `updatedAt` |
| 51 | 設定變數 | `lastKnownUpdatedAt`（先記下電腦端目前版本，所以第一輪不會誤判電腦有新內容） |
| 52 | 取得剪貼簿 | |
| 53 | 設定變數 | `lastUploadedText` = 目前手機剪貼簿（先記下基準，第一輪不會把舊內容當成新複製而上傳） |
| 54 | 取得詳細資料 | 剪貼簿的「檔案大小」 |
| 55 | 設定變數 | `lastUploadedSize` |
| 56 | 註解 | `otp init` |
| 57 | 文字 | 空字串 |
| 58 | 設定變數 | `lastOtpMessage` = 空字串 |

### C. 主迴圈（59–128）

| # | 動作 | 內容 |
|---|---|---|
| 59 | 註解 | `loop start` |
| 60 | 重複 | **99999 次**（`repeat.count`） |
| 61 | 設定變數 | `currentClip` = 剪貼簿 |
| 62 | 取得詳細資料 | `currentClip` 的「副檔名」 |
| 63 | 設定變數 | `Extension` |
| 64 | 註解 | `text` |
| 65 | 如果（符合**任一**） | `Extension` **是** `txt`，或 `Extension` **沒有任何值** → 視為文字 |
| 66 | └ 如果（符合**全部**） | `currentClip` **不是** `lastUploadedText`，且 `currentClip` **有任何值** |
| 67 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`（檔案本文），headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 68 | └└ 設定變數 | `lastUploadedText` = `currentClip` |
| 69 | └└ 註解 | `skip own upload` |
| 70 | └└ 取得辭典 | 從 67 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 71 | └└ 取得辭典值 | `updatedAt` |
| 72 | └└ 如果 | 71 的辭典值**有任何值** |
| 73 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 74 | └└ 結束如果 | |
| 75 | └ 否則 | （空） |
| 76 | └ 結束如果 | |
| 77 | 註解 | `file` |
| 78 | 否則（65 的否則 = 檔案） | |
| 79 | └ 取得詳細資料 | `currentClip` 的「檔案大小」 |
| 80 | └ 設定變數 | `CurrentSize` |
| 81 | └ 如果 | `CurrentSize` **不是** `lastUploadedSize`（單位 B） |
| 82 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {Extension}` |
| 83 | └└ 設定變數 | `lastUploadedSize` = `CurrentSize` |
| 84 | └└ 註解 | `skip own upload` |
| 85 | └└ 取得辭典 | 從 82 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 86 | └└ 取得辭典值 | `updatedAt` |
| 87 | └└ 如果 | 86 的辭典值**有任何值** |
| 88 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 89 | └└ 結束如果 | |
| 90 | └ 否則 | （空） |
| 91 | └ 結束如果 | |
| 92 | 結束如果 | （65 的結束） |
| 93 | 註解 | `download` |
| 94 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 95 | 取得辭典 | |
| 96 | 設定變數 | `MetaDict` |
| 97 | 取得辭典值 | `updatedAt` |
| 98 | 設定變數 | `NewUpdatedAt` = 97 的辭典值（v3.1.0 以前誤接到 101 取 `fileName` 的輸出，`updatedAt` 從未被正確比較，見下方「觀察到的細節」） |
| 99 | 取得辭典值 | `type` |
| 100 | 設定變數 | `RemoteType` |
| 101 | 取得辭典值 | `fileName` |
| 102 | 設定變數 | `RemoteFileName`（未使用） |
| 103 | 如果 | `NewUpdatedAt` **不是** `lastKnownUpdatedAt`（電腦端有新內容） |
| 104 | └ 註解 | `download file` |
| 105 | └ 取得 URL 內容 | `GET {url}/clipboard/data`，header `X-ClipSync-Key: {key}` |
| 106 | └ 如果 | `RemoteType` **是** `file` |
| 107 | └└ 設定剪貼簿 | 105 的 URL 內容（依回應 `Content-Type` 自動變成圖片／檔案） |
| 108 | └ 否則 | |
| 109 | └└ 註解 | `downalod text`（原文拼字） |
| 110 | └└ 設定剪貼簿 | 105 的 URL 內容（文字） |
| 111 | └ 結束如果 | |
| 112 | └ 取得剪貼簿 | 讀回剛寫入的內容 |
| 113 | └ 設定變數 | `lastUploadedText` = 剛寫入後的剪貼簿 |
| 114 | └ 設定變數 | `lastUploadedSize` = 剛寫入後的剪貼簿檔案大小 |
| 115 | └ 設定變數 | `lastKnownUpdatedAt` = `NewUpdatedAt` |
| 116 | 否則 | （空） |
| 117 | 結束如果 | |
| 118 | 註解 | `otp` |
| 119 | 尋找訊息 | 「訊息」App 的訊息，條件：日期在**最近 10 分鐘**內，依日期新到舊排序，不限數量 |
| 120 | 合併文字 | 119 的訊息「內文」，以 `\n<<ClipSync:next>>\n` 串接 |
| 121 | 文字 | 120 的合併文字 |
| 122 | 設定變數 | `otpMessage` |
| 123 | 如果（符合**全部**） | `otpMessage` **不是** `lastOtpMessage`，且 `otpMessage` **有任何值** |
| 124 | └ 取得 URL 內容 | `POST {url}/otp`，body = 121 的文字，header `X-ClipSync-Key: {key}` |
| 125 | └ 設定變數 | `lastOtpMessage` = `otpMessage` |
| 126 | 結束如果 | |
| 127 | 等待 | 沒有設定秒數 → 捷徑預設 **1 秒** |
| 128 | 結束重複 | |

每輪順序固定：**先上傳（手機有新內容才傳）→ 再問電腦有沒有新內容（有才下載）→ 送最近的簡訊給 `/otp` → 等 1 秒**。

## 捷徑 ↔ Windows 端對照

| 捷徑動作 | 呼叫 | Windows 端程式 |
|---|---|---|
| 11–13 | 配對 QR 內容 `{"url","key"}` | `PairingQrCode.cs` `BuildPayload` |
| 47、94 | `GET /clipboard/meta` | `ClipSyncServer.cs` `MapGet("/clipboard/meta")` → `VisibleMeta`；回傳 `ClipboardMetaDto(type, fileName, mimeType, updatedAt)`（camelCase JSON） |
| 29、34、67、82 | `POST /clipboard` | `ClipSyncServer.cs` `MapPost("/clipboard")`；受理後回傳 `ToMetaDto(payload)`（37–38、70–73、85–88 讀其 `updatedAt`） |
| 105 | `GET /clipboard/data` | `ClipSyncServer.cs` `MapGet("/clipboard/data")` |
| 124 | `POST /otp` | `ClipSyncServer.cs` `MapPost("/otp")` → `OtpInbox`、`OtpExtractor` |
| 所有請求的 `X-ClipSync-Key` | 驗證 | `ClipSyncServer.cs` `IsAuthorized`（不符回 401） |

### 兩邊必須一致的約定

| 約定 | 捷徑端 | Windows 端 | 改一邊要改另一邊 |
|---|---|---|---|
| 認證 header 名稱 | `X-ClipSync-Key`（29、34、47、67、82、94、105、124） | `ClipSyncServer.AuthHeader` | 捷徑 8 個請求都要改 |
| 內容種類 header | `X-Content-Type: text`／`file`（29、34、67、82） | `ClipSyncServer.ContentTypeHeader`（只有 `"file"` 走檔案，其他都當文字） | 29、34、67、82 |
| 副檔名 header | `X-Extension`（34、82） | `ClipSyncServer.ExtensionHeader`；決定 MIME（`MimeTypesByExtension`）與檔名 `clipboard.<副檔名>`（沒送時改用檔名的副檔名） | 34、82 |
| 檔名 header | 只有分享表單（34）送 `X-File-Name`，值經 URL 編碼（33）；主迴圈 82 沒有送（iOS 剪貼簿不保留檔名） | `ClipSyncServer.FileNameHeader`；`DecodeFileName` 解碼並只留最後一段路徑，有值才覆蓋預設檔名 | 33、34 |
| meta 欄位名 | 讀 `updatedAt`、`type`、`fileName`（50/71/86/97、99、101） | `ClipboardMetaDto` | 97、99、101 的鍵名 |
| meta `type` 值 | 與 `"file"` 比較（106） | `ToMetaDto`（只會是 `"file"` 或 `"text"`） | 106 |
| 端點路徑 | `/clipboard/meta`、`/clipboard`、`/clipboard/data`、`/otp` | `MapGet`／`MapPost` | 29、34、47、67、82、94、105、124 |
| 下載回應 | 107、110 直接把 URL 內容設為剪貼簿，靠 `Content-Type` 判斷類型 | 文字 `text/plain; charset=utf-8`；檔案 `payload.MimeType` | MIME 表在 `MimeTypesByExtension`，沒列到的副檔名會變 `application/octet-stream` |
| 簡訊分隔字串 | `<<ClipSync:next>>`（120） | `OtpInbox` | 120 |
| 配對 QR | 12 取文字、13 解析、15/16 取 `url`/`key` | `PairingQrCode.BuildPayload` JSON 鍵名 `url`、`key` | 6、7、15、16 的鍵名 |
| 輪詢間隔 | 127 等待（預設 1 秒） | 無對應 | 只在捷徑端調 |
| port | 由 QR 的 `url` 帶入 | `AppConfig` 的 Port（預設 913） | 不用改捷徑，重新配對即可 |

## 觀察到的細節（不是已確認的 bug，改邏輯前先知道）

- 67、82、94、105 的 `WFJSONValues`（含 `clipboard-image.jepg` 的拼字）是舊版 Base64/JSON 時代的殘留；因為請求本文類型是「檔案」（`WFHTTPBodyType=File`，使用 `currentClip`），實際上不會送出。Windows 端已在 `dda7482` 改為 raw bytes。
- 94、105 這兩個 GET 動作也帶著 `WFRequestVariable={currentClip}` 與本文類型「檔案」，GET 通常不會送 body，但若伺服器行為異常可先檢查這裡。
- 65 的判斷用「副檔名」：副檔名是 `txt` 或空 → 文字；其他（如 `png`、`heic`、`pdf`）→ 檔案。圖片從相簿複製時副檔名通常有值，所以走檔案分支。
- 文字上傳的判斷看「內容有沒有變」（66），檔案則看「大小有沒有變」（81）；兩個不同大小但不同內容的檔案連續複製不會被偵測到，大小相同的檔案也不會重傳。
- 107 與 110 的動作完全相同，檔案與文字分支目前沒有差別。
- 102 的 `RemoteFileName` 沒有被使用。
- v3.1.0 以前的 98 引用的是 101（取 `fileName`）的輸出，而 101 在 98 之後才執行，所以 `NewUpdatedAt` 拿到的是上一輪的檔名（文字時為空）。電腦端有沒有新內容的判斷因此失準，上傳後的回應 `updatedAt` 也永遠比不上，導致每輪都重新下載、把手機剛複製的內容蓋掉。已改成引用 97。

## 連結沿革（新到舊）

| 日期 | commit | 連結 ID | 備註 |
|---|---|---|---|
| 未發布 | — | — | 上傳後記下回應的 `updatedAt`，不再把自己上傳的內容下載回來（69–74、84–89）；可從分享表單傳送單一項目並保留檔名（20–45）；修正 98 誤接 `fileName` 的引用 |
| — | — | `f55c3e0c46c745fdbeb86d426d88a71f` | 目前版本 ClipSync v3.1.0；新增每輪把最近 10 分鐘的簡訊送到 `/otp` |
| 2026-11-25 | — | `8205c3dfd71549cf9a78eb36c2d4ba07` | ClipSync v3.0.2；設定檔的讀取與儲存統一為「我的iPhone」同一位置 |
| 2026-10-8 | `6d5aa97` | `53703918479549869180d8c095528262` | 讀取在「我的iPhone」、儲存在 iCloud Drive |
| 2026-10-5 前 | — | `8fd10748b3ca494eaf19d899d190c8c3` | |
| 2026-10-3 | `de8026d` | — | 「初回同期の上書き修正版」：修正首次同步時手機內容覆蓋電腦剛複製內容的問題（B 段的初始基準應是這次的修正，但尚未與舊版比對確認） |
| 2026-10-2 | — | `9f1789c0cf96416c…`、`249ea8c75f0445c3a05a082…` | README 早期版本（ID 尾碼已截斷） |
