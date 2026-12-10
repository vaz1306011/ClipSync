# 捷徑端（iPhone Shortcuts）

ClipSync 的 iPhone 端是 iOS「捷徑」，名稱 **ClipSync v3.3.0**（捷徑內的版本 `shortcutVersion` = 1），共 **326 個動作**。

本文件是從實際捷徑檔解析出來的，動作編號與捷徑 App 裡由上到下的順序一致（註解也算一個動作）。

- 分享連結：https://www.icloud.com/shortcuts/914821a1057f46de927d4d5a08241b93（README.md「iPhone」段落）
- 原始檔：[ClipSync.shortcut](ClipSync.shortcut)（未簽章 binary plist，由上面連結的 `shortcut` 欄位下載）
- 重新解析：`python shortcut/dump_shortcut.py shortcut/ClipSync.shortcut`
- 更新捷徑後：重新下載檔案、覆蓋 `ClipSync.shortcut`、重跑解析與 `python shortcut/check_shortcut.py`，並更新本文件與 README 的連結（文字連結和 QuickChart 的 QR code 網址兩處，`check_shortcut.py` 會檢查兩處是否一致）。

> 取得方式：`https://www.icloud.com/shortcuts/api/records/<連結ID>` 回傳 JSON，其中 `fields.shortcut.value.downloadURL`（把 `${f}` 換成任意檔名）就是未簽章的 plist。

Windows 端程式以「檔案名稱 + 方法名稱」標示位置（例如 `ClipSyncServer.cs` 的 `MapPost("/clipboard")`），不寫行號，避免程式一改就過期。

## 變數

| 變數 | 設定處 | 用途 |
|---|---|---|
| `shortcutVersion` | 4 | 這個捷徑的版本（整數） |
| `url` | 36、49 | Windows 伺服器位址（如 `http://192.168.x.x:913`），取自目前網路的那一筆連線資料 |
| `key` | 38、51 | 配對金鑰，放在 `X-ClipSync-Key` header |
| `currentNetwork` | 9 | 目前的 Wi-Fi 名稱（熱點或行動網路時為空） |
| `networkKey` | 11 | `{currentNetwork}#`，用來比對（空名稱也能比） |
| `hosts` | 13、23、56 | 設定檔的連線資料清單，每筆 `{"network","url","key"}` |
| `currentIndex` | 25、39、58 | 目前使用 `hosts` 的第幾筆（從 1 開始） |
| `needsSave` | 27、60 | `yes` 時，第一次請求成功後（163–185）把 `hosts` 寫回設定檔 |
| `hostsJson`、`hostsSep` | 儲存設定檔時 | 組 `hosts` 的 JSON 用 |
| `sharedItem` | 68 | 從分享表單收到的第一個項目 |
| `sharedExtension` | 70 | `sharedItem` 的副檔名 |
| `sharedName` | 72 | `sharedItem` 的名稱（不含副檔名） |
| `isWebLink` | 79、83 | 分享的項目是不是 Safari 網頁（`yes`／`no`） |
| `shareResult` | 75、90、95 | 分享上傳的回應 |
| `InitDict` | 208 | 第一次 `/clipboard/meta` 的回應 |
| `lastKnownUpdatedAt` | 210、244、259、313 | 上一次已處理的伺服器 `updatedAt`（判斷電腦端有沒有新內容） |
| `lastUploadedText` | 212、239、311 | 上一次上傳／下載後的手機剪貼簿（判斷文字有沒有變） |
| `lastUploadedSize` | 214、254、312 | 上一次上傳／下載後的手機剪貼簿檔案大小（判斷檔案有沒有變） |
| `lastOtpMessage` | 217、323 | 上一次送出的簡訊內容（避免重複送 `/otp`） |
| `currentClip` | 220、229 | 本輪迴圈讀到的手機剪貼簿 |
| `Extension` | 222、231 | `currentClip` 的副檔名（純文字時為空） |
| `CurrentSize` | 251 | `currentClip` 的檔案大小 |
| `MetaDict` | 294 | 本輪 `/clipboard/meta` 回應 |
| `NewUpdatedAt` | 296 | 本輪伺服器 `updatedAt` |
| `RemoteType` | 298 | 本輪伺服器內容種類（`text` / `file`） |
| `RemoteFileName` | 300 | 伺服器檔名（**目前沒有任何動作使用**） |
| `otpMessage` | 320 | 本輪讀到的最近簡訊（多封以 `<<ClipSync:next>>` 串接） |

## 動作逐行說明

### A. 初始化與讀取設定（1–64）

設定檔 `ClipSync/clipsync-config.json` 的格式：`{"hosts":[{"network":"<Wi-Fi 名稱，熱點時為空>","url":...,"key":...}]}`。啟動時用目前的 Wi-Fi 名稱找出對應的那一筆；換到沒有連線資料的網路時，**連線前**就跳出選單，不會卡到 iOS 的連線逾時。舊格式 `{"url","key"}` 第一次執行時會自動轉成目前網路的那一筆。

| # | 動作 | 內容 |
|---|---|---|
| 1 | 註解 | `init` |
| 2 | 註解 | `shortcut version: raise together with ClipSyncServer.MinShortcutVersion` |
| 3 | 數字 | **1**（這個捷徑的版本，與 Windows 端的 `MinShortcutVersion` 比較） |
| 4 | 設定變數 | `shortcutVersion` |
| 5 | 註解 | `get host config: one entry per network, picked by the Wi-Fi name` |
| 6 | 建立資料夾 | 在「我的iPhone」捷徑儲存位置建立 `ClipSync` |
| 7 | 取得檔案 | 「我的iPhone」下的 `ClipSync/clipsync-config.json`，找不到時**不報錯** |
| 8 | 取得網路詳細資料 | Wi-Fi 的「網路名稱」（iPhone 開熱點或用行動網路時為空） |
| 9 | 設定變數 | `currentNetwork` |
| 10–11 | 文字／設定變數 | `networkKey` = `{currentNetwork}#`（加上 `#`，讓空的名稱也能比對） |
| 12–13 | 取得辭典值／設定變數 | `hosts` = 設定檔的 `hosts`（連線資料的清單） |
| 14 | 取得辭典值 | 設定檔的 `url`（舊格式才有） |
| 15 | 註解 | `old config with a single url/key: keep it as this network's entry` |
| 16 | 如果 | `hosts` **沒有任何值** |
| 17 | └ 如果 | 14 **有任何值**（舊格式 `{"url","key"}`） |
| 18 | └└ 取得辭典值 | 設定檔的 `key` |
| 19–27 | └└ 新增連線資料 | 以 `currentNetwork` 為 `network`、舊的 `url`／`key` 組成一筆 JSON（19–20 把 `\` 和 `"` 跳脫），轉成辭典後加到 `hosts`；`currentIndex` = `hosts` 的數量；`needsSave` = `yes` |
| 28 | └ 結束如果 | |
| 29 | 結束如果 | |
| 30 | 註解 | `find the entry for this network` |
| 31 | 重複每個項目 | `hosts` |
| 32–33 | └ 取得辭典值／文字 | 這筆的 `network` 加上 `#` |
| 34 | └ 如果 | 33 **是** `networkKey` |
| 35–38 | └└ 取得辭典值／設定變數 | `url`、`key` = 這筆的值 |
| 39 | └└ 設定變數 | `currentIndex` = 重複索引（第幾筆，從 1 開始） |
| 40 | └ 結束如果 | |
| 41 | 結束重複 | |
| 42 | 如果 | `url` **沒有任何值**（這個網路沒有連線資料） |
| 43 | └ 從選單中選擇 | 「このネットワークの接続先がありません」：`QR コードで追加`、`キャンセル` |
| 44 | └ QR コードで追加 | |
| 45 | └└ 掃描 QR／條碼 | 掃 Windows 托盤「ペアリング QR コードを表示」的 QR |
| 46–47 | └└ 取得文字／取得辭典 | QR 的內容（JSON：`{"url":..., "key":...}`，見 `PairingQrCode.cs` 的 `BuildPayload`） |
| 48–51 | └└ 取得辭典值／設定變數 | `url`、`key` |
| 52–60 | └└ 新增連線資料 | 同 19–27：以目前網路加到 `hosts`，`currentIndex` 指向這筆，`needsSave` = `yes`（**還沒寫入檔案**，連線成功後才在 163–185 寫入） |
| 61 | └ キャンセル | |
| 62 | └└ 停止此捷徑 | |
| 63 | └ 結束選單 | |
| 64 | 結束如果 | |

### A2. 從分享表單傳送（65–133）

捷徑設定了「在分享表單中顯示」。從照片、檔案等 App 分享時，只把那一個項目送到 Windows 後就結束；直接執行時「捷徑輸入」為空，整段略過。

| # | 動作 | 內容 |
|---|---|---|
| 65 | 註解 | `share sheet: send the shared item once and stop` |
| 66 | 如果 | 「捷徑輸入」**有任何值**（從分享表單執行時） |
| 67 | └ 取得清單中的項目 | 捷徑輸入的**第一個項目**（Windows 的剪貼簿一次只放一個內容） |
| 68 | └ 設定變數 | `sharedItem` |
| 69 | └ 取得詳細資料 | `sharedItem` 的「副檔名」 |
| 70 | └ 設定變數 | `sharedExtension` |
| 71 | └ 取得詳細資料 | `sharedItem` 的「名稱」（不含副檔名） |
| 72 | └ 設定變數 | `sharedName` |
| 73 | └ 如果（符合**任一**） | `sharedExtension` **是** `txt`，或**沒有任何值** → 視為文字（與主迴圈 236 相同的判斷） |
| 74 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text`、`X-ClipSync-Share: 1` |
| 75 | └└ 設定變數 | `shareResult` = 74 的 URL 內容 |
| 76 | └ 否則 | （檔案） |
| 77 | └└ 註解 | `only a web page is turned into its address; an image would fail to become a URL` |
| 78 | └└ 文字 | `no` |
| 79 | └└ 設定變數 | `isWebLink` = `no` |
| 80 | └└ 如果 | `sharedExtension` **是** `html`（Safari 分享的「Safari 網頁」） |
| 81 | └└└ 如果 | `sharedItem` 轉成 URL 後**開頭是** `http`（只在 html 時才轉：影像轉成 URL 會報錯「無法從影像轉換成 URL」而停止捷徑） |
| 82 | └└└└ 文字 | `yes` |
| 83 | └└└└ 設定變數 | `isWebLink` = `yes` |
| 84 | └└└ 結束如果 | |
| 85 | └└ 結束如果 | |
| 86 | └└ 註解 | `a web page or link: send its address as text` |
| 87 | └└ 如果 | `isWebLink` **是** `yes`（網頁 → 送網址文字；其他 → 當檔案送） |
| 88 | └└└ 文字 | `sharedItem` 轉成的 URL |
| 89 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = 88 的文字，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text`、`X-ClipSync-Share: 1` |
| 90 | └└└ 設定變數 | `shareResult` = 89 的 URL 內容 |
| 91 | └└ 否則 | （不是網頁：照片、檔案等當檔案送） |
| 92 | └└└ 文字 | `{sharedName}.{sharedExtension}` |
| 93 | └└└ URL 編碼 | 92 的文字（header 只能放 ASCII，日文等檔名要編碼） |
| 94 | └└└ 取得 URL 內容 | `POST {url}/clipboard`，body = `sharedItem`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {sharedExtension}`、`X-File-Name: {93}`、`X-ClipSync-Share: 1` |
| 95 | └└└ 設定變數 | `shareResult` = 94 的 URL 內容 |
| 96 | └└ 結束如果 | |
| 97 | └ 結束如果 | |
| 98 | └ 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 99 | └ 如果 | `shareResult`（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 100–121 | └└ 儲存設定檔 | 用 `hosts` **重建** `ClipSync/clipsync-config.json`，略過第 `currentIndex` 筆（只刪掉目前使用的這組，其他網路的連線資料保留；寫法同 164–184） |
| 122 | └└ 顯示通知 | 「ペアリングキーが一致しません」（このネットワークの接続先を削除しました…） |
| 123 | └└ 停止此捷徑 | |
| 124 | └ 結束如果 | |
| 125 | └ 取得辭典 | 從 `shareResult` |
| 126 | └ 取得辭典值 | `updatedAt` |
| 127 | └ 如果 | 126 **有任何值**（Windows 端受理） |
| 128 | └└ 顯示通知 | 「Windows に送信しました」，內容為 `sharedName` |
| 129 | └ 否則 | （回 204：同步暫停或被設定排除） |
| 130 | └└ 顯示通知 | 「Windows が受け付けませんでした」 |
| 131 | └ 結束如果 | |
| 132 | └ 停止此捷徑 | 不進入同步迴圈 |
| 133 | 結束如果 | |

### B. 初始基準（134–217）

| # | 動作 | 內容 |
|---|---|---|
| 134 | 註解 | `first get` |
| 135 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 136 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 137 | 如果 | 135 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 138–159 | └ 儲存設定檔 | 用 `hosts` **重建** `ClipSync/clipsync-config.json`，略過第 `currentIndex` 筆（只刪掉目前使用的這組，其他網路的連線資料保留；寫法同 164–184） |
| 160 | └ 顯示通知 | 「ペアリングキーが一致しません」（このネットワークの接続先を削除しました…） |
| 161 | └ 停止此捷徑 | |
| 162 | 結束如果 | |
| 163 | 註解 | `connected: remember a new or converted entry` |
| 164 | 如果 | `needsSave` **是** `yes`（第一次的請求已經成功、金鑰也正確：連不上時捷徑會在 135 停止，不會走到這裡，所以連不到的連線資料不會被記住） |
| 165–169 | └ 註解／文字／設定變數 | `save hosts`；`hostsJson`、`hostsSep` = 空字串 |
| 170 | └ 重複每個項目 | `hosts` |
| 171–176 | └└ 取得辭典值／取代文字／文字 | 這筆的 `network`（跳脫 `\`、`"`）、`url`、`key` 組成 JSON |
| 177–180 | └└ 文字／設定變數 | `hostsJson` = `{hostsJson}{hostsSep}{這筆}`；`hostsSep` = `,` |
| 181 | └ 結束重複 | |
| 182 | └ 文字 | `{"hosts":[{hostsJson}]}` |
| 183 | └ 取得辭典 | 182 的 JSON 文字轉成辭典（直接儲存文字時 iOS 會加上 `.txt`，存成 `clipsync-config.json.txt`，下次就讀不到） |
| 184 | └ 儲存檔案 | **覆寫** `ClipSync/clipsync-config.json`，不詢問位置（存的是辭典，所以是真正的 `.json`） |
| 185 | 結束如果 | |
| 186 | 註解 | `version check: the Windows app reports the oldest shortcut it works with` |
| 187 | 取得辭典 | 從 135 的 URL 內容 |
| 188 | 取得辭典值 | `minShortcutVersion` |
| 189 | 如果 | 188 **有任何值** |
| 190 | └ 如果 | `shortcutVersion`（數字）**小於** 188（這個捷徑比 Windows 端要求的舊） |
| 191 | └└ 顯示提示 | 「ショートカットの更新が必要です」，有取消按鈕（按取消會停止捷徑） |
| 192 | └└ 註解 | `the README always carries the current share link` |
| 193 | └└ 取得 URL 內容 | `GET https://raw.githubusercontent.com/vaz1306011/ClipSync/main/README.md`（README 的原始內容，發布新捷徑時會更新裡面的共享連結） |
| 194 | └└ 比對文字 | 193 的內容比對 `https://www\.icloud\.com/shortcuts/[0-9a-f]{73}`（只取 73 位十六進位 ID，避開開發說明裡的 `api/records` 範例） |
| 195 | └└ 取得清單中的項目 | 194 的**第一個**相符項目（README「iPhone」段落的連結） |
| 196 | └└ 如果 | 195 **有任何值** |
| 197 | └└└ 打開 URL | 195 的 iCloud 連結（直接開啟捷徑的下載頁） |
| 198 | └└ 否則 | |
| 199 | └└└ 打開 URL | `https://github.com/vaz1306011/ClipSync#iphone`（README 格式改變、取不到連結時的備援） |
| 200 | └└ 結束如果 | |
| 201 | └└ 停止此捷徑 | |
| 202 | └ 結束如果 | |
| 203 | 否則 | （沒有這個欄位 → Windows 端是加入版本檢查前的舊版） |
| 204 | └ 顯示通知 | 「Windows アプリを更新してください」，同步照常繼續 |
| 205 | 結束如果 | |
| 206 | 顯示通知 | 「Windows と同期を開始しました」，內容為 `url`（確認連線與金鑰都正常） |
| 204 | 取得辭典 | 從 URL 內容 |
| 208 | 設定變數 | `InitDict` |
| 209 | 取得辭典值 | `InitDict` 的 `updatedAt` |
| 210 | 設定變數 | `lastKnownUpdatedAt`（先記下電腦端目前版本，所以第一輪不會誤判電腦有新內容） |
| 211 | 取得剪貼簿 | |
| 212 | 設定變數 | `lastUploadedText` = 目前手機剪貼簿（先記下基準，第一輪不會把舊內容當成新複製而上傳） |
| 213 | 取得詳細資料 | 剪貼簿的「檔案大小」 |
| 214 | 設定變數 | `lastUploadedSize` |
| 215 | 註解 | `otp init` |
| 216 | 文字 | 空字串 |
| 217 | 設定變數 | `lastOtpMessage` = 空字串 |

### C. 主迴圈（218–326）

| # | 動作 | 內容 |
|---|---|---|
| 218 | 註解 | `loop start` |
| 219 | 重複 | **99999 次**（`repeat.count`） |
| 220 | 設定變數 | `currentClip` = 剪貼簿 |
| 221 | 取得詳細資料 | `currentClip` 的「副檔名」 |
| 222 | 設定變數 | `Extension` |
| 223 | 註解 | `a copied address arrives as an .html item: send it as its text` |
| 224 | 如果 | `Extension` **是** `html`（Safari 的網址列「拷貝」和「拷貝連結」都是這種項目，類型為 URL；選取文字後的「拷貝」不是 html） |
| 225 | └ 文字 | `currentClip` 轉成 URL |
| 226 | └ 文字 | `currentClip` 轉成文字 |
| 227 | └ 如果 | 226 **開頭是** `http` |
| 228 | └└ 如果 | 226 **是** 225（文字就是網址本身；不看顯示的類型名稱，不受系統語言影響） |
| 229 | └└└ 設定變數 | `currentClip` = 226 的網址文字 |
| 230–231 | └└└ 文字／設定變數 | `Extension` = `txt` → 走下面的文字分支（設成空字串會被當成「有值」而走檔案分支），以 `lastUploadedText` 比對，不會每輪重送 |
| 232 | └└ 結束如果 | |
| 233 | └ 結束如果 | |
| 234 | 結束如果 | |
| 235 | 註解 | `text` |
| 236 | 如果（符合**任一**） | `Extension` **是** `txt`，或 `Extension` **沒有任何值** → 視為文字 |
| 237 | └ 如果（符合**全部**） | `currentClip`（轉成文字）**不是** `lastUploadedText`，且 `currentClip` **有任何值** |
| 238 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`（檔案本文），headers：`X-ClipSync-Key: {key}`、`X-Content-Type: text` |
| 239 | └└ 設定變數 | `lastUploadedText` = `currentClip` |
| 240 | └└ 註解 | `skip own upload` |
| 241 | └└ 取得辭典 | 從 238 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 242 | └└ 取得辭典值 | `updatedAt` |
| 243 | └└ 如果 | 242 的辭典值**有任何值** |
| 244 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 245 | └└ 結束如果 | |
| 246 | └ 否則 | （空） |
| 247 | └ 結束如果 | |
| 248 | 註解 | `file` |
| 249 | 否則（236 的否則 = 檔案） | |
| 250 | └ 取得詳細資料 | `currentClip` 的「檔案大小」 |
| 251 | └ 設定變數 | `CurrentSize` |
| 252 | └ 如果 | `CurrentSize` **不是** `lastUploadedSize`（單位 B） |
| 253 | └└ 取得 URL 內容 | `POST {url}/clipboard`，body = `currentClip`，headers：`X-ClipSync-Key: {key}`、`X-Content-Type: file`、`X-Extension: {Extension}` |
| 254 | └└ 設定變數 | `lastUploadedSize` = `CurrentSize` |
| 255 | └└ 註解 | `skip own upload` |
| 256 | └└ 取得辭典 | 從 253 的 URL 內容（上傳成功時 Windows 端回傳與 `/clipboard/meta` 相同的 JSON；暫停同步或被設定排除時回 204，內容為空） |
| 257 | └└ 取得辭典值 | `updatedAt` |
| 258 | └└ 如果 | 257 的辭典值**有任何值** |
| 259 | └└└ 設定變數 | `lastKnownUpdatedAt` = 剛上傳內容的 `updatedAt`（下一輪不會把自己上傳的內容再下載回來） |
| 260 | └└ 結束如果 | |
| 261 | └ 否則 | （空） |
| 262 | └ 結束如果 | |
| 263 | 結束如果 | （236 的結束） |
| 264 | 註解 | `download` |
| 265 | 取得 URL 內容 | `GET {url}/clipboard/meta`，header `X-ClipSync-Key: {key}` |
| 266 | 註解 | `key mismatch: forget the pairing and ask to scan again` |
| 267 | 如果 | 265 的 URL 內容（轉成文字）**是** `unauthorized`（金鑰不符時 Windows 端回 401 與這個本文） |
| 268–289 | └ 儲存設定檔 | 用 `hosts` **重建** `ClipSync/clipsync-config.json`，略過第 `currentIndex` 筆（只刪掉目前使用的這組，其他網路的連線資料保留；寫法同 164–184） |
| 290 | └ 顯示通知 | 「ペアリングキーが一致しません」（このネットワークの接続先を削除しました…） |
| 291 | └ 停止此捷徑 | |
| 292 | 結束如果 | |
| 293 | 取得辭典 | |
| 294 | 設定變數 | `MetaDict` |
| 295 | 取得辭典值 | `updatedAt` |
| 296 | 設定變數 | `NewUpdatedAt` = 295 的辭典值（v3.1.0 以前誤接到 299 取 `fileName` 的輸出，`updatedAt` 從未被正確比較，見下方「觀察到的細節」） |
| 297 | 取得辭典值 | `type` |
| 298 | 設定變數 | `RemoteType` |
| 299 | 取得辭典值 | `fileName` |
| 300 | 設定變數 | `RemoteFileName`（未使用） |
| 301 | 如果 | `NewUpdatedAt` **不是** `lastKnownUpdatedAt`（電腦端有新內容） |
| 302 | └ 註解 | `download file` |
| 303 | └ 取得 URL 內容 | `GET {url}/clipboard/data`，header `X-ClipSync-Key: {key}` |
| 304 | └ 如果 | `RemoteType` **是** `file` |
| 305 | └└ 設定剪貼簿 | 303 的 URL 內容（依回應 `Content-Type` 自動變成圖片／檔案） |
| 306 | └ 否則 | |
| 307 | └└ 註解 | `downalod text`（原文拼字） |
| 308 | └└ 設定剪貼簿 | 303 的 URL 內容（文字） |
| 309 | └ 結束如果 | |
| 310 | └ 取得剪貼簿 | 讀回剛寫入的內容 |
| 311 | └ 設定變數 | `lastUploadedText` = 剛寫入後的剪貼簿 |
| 312 | └ 設定變數 | `lastUploadedSize` = 剛寫入後的剪貼簿檔案大小 |
| 313 | └ 設定變數 | `lastKnownUpdatedAt` = `NewUpdatedAt` |
| 314 | 否則 | （空） |
| 315 | 結束如果 | |
| 316 | 註解 | `otp` |
| 317 | 尋找訊息 | 「訊息」App 的訊息，條件：日期在**最近 10 分鐘**內，依日期新到舊排序，不限數量 |
| 318 | 合併文字 | 317 的訊息「內文」，以 `\n<<ClipSync:next>>\n` 串接 |
| 319 | 文字 | 318 的合併文字 |
| 320 | 設定變數 | `otpMessage` |
| 321 | 如果（符合**全部**） | `otpMessage` **不是** `lastOtpMessage`，且 `otpMessage` **有任何值** |
| 322 | └ 取得 URL 內容 | `POST {url}/otp`，body = 319 的文字，header `X-ClipSync-Key: {key}` |
| 323 | └ 設定變數 | `lastOtpMessage` = `otpMessage` |
| 324 | 結束如果 | |
| 325 | 等待 | 沒有設定秒數 → 捷徑預設 **1 秒** |
| 326 | 結束重複 | |

每輪順序固定：**先上傳（手機有新內容才傳）→ 再問電腦有沒有新內容（有才下載）→ 送最近的簡訊給 `/otp` → 等 1 秒**。

## 捷徑 ↔ Windows 端對照

| 捷徑動作 | 呼叫 | Windows 端程式 |
|---|---|---|
| 45–47 | 配對 QR 內容 `{"url","key"}` | `PairingQrCode.cs` `BuildPayload` |
| 135、265 | `GET /clipboard/meta` | `ClipSyncServer.cs` `MapGet("/clipboard/meta")` → `VisibleMeta`；回傳 `ClipboardMetaDto(type, fileName, mimeType, updatedAt)`（camelCase JSON） |
| 74、89、94、238、253 | `POST /clipboard` | `ClipSyncServer.cs` `MapPost("/clipboard")`；受理後回傳 `ToMetaDto(payload)`（125–126、241–244、256–259 讀其 `updatedAt`） |
| 303 | `GET /clipboard/data` | `ClipSyncServer.cs` `MapGet("/clipboard/data")` |
| 322 | `POST /otp` | `ClipSyncServer.cs` `MapPost("/otp")` → `OtpInbox`、`OtpExtractor` |
| 所有請求的 `X-ClipSync-Key` | 驗證 | `ClipSyncServer.cs` `IsAuthorized`；不符時由 `StartAsync` 開頭的中介軟體回 401 與本文 `unauthorized`（99、137、267 判斷） |

### 兩邊必須一致的約定

| 約定 | 捷徑端 | Windows 端 | 改一邊要改另一邊 |
|---|---|---|---|
| 認證 header 名稱 | `X-ClipSync-Key`（74、89、94、135、238、253、265、303、322） | `ClipSyncServer.AuthHeader` | 捷徑 9 個請求都要改 |
| 內容種類 header | `X-Content-Type: text`／`file`（74、89、94、238、253） | `ClipSyncServer.ContentTypeHeader`（只有 `"file"` 走檔案，其他都當文字） | 74、89、94、238、253 |
| 副檔名 header | `X-Extension`（94、253） | `ClipSyncServer.ExtensionHeader`；決定 MIME（`MimeTypesByExtension`）與檔名 `clipboard.<副檔名>`（沒送時改用檔名的副檔名） | 94、253 |
| 檔名 header | 只有分享表單（94）送 `X-File-Name`，值經 URL 編碼（93）；主迴圈 253 沒有送（iOS 剪貼簿不保留檔名） | `ClipSyncServer.FileNameHeader`；`DecodeFileName` 解碼並只留最後一段路徑，有值才覆蓋預設檔名 | 93、94 |
| 分享 header | 只有分享表單（74、89、94）送 `X-ClipSync-Share: 1`；主迴圈 238、253 不送（`check_shortcut.py` 檢查） | `ClipSyncServer.ShareHeader`；`IsSharedItem` 據此對檔案與網址跳通知（沒送時，有 `X-File-Name` 的檔案也會通知）；一般文字（含以文字送出的 `.txt`）即使有這個 header 也不通知 | 74、89、94 |
| meta 欄位名 | 讀 `updatedAt`、`type`、`fileName`（209/242/257/295、297、299） | `ClipboardMetaDto` | 295、297、299 的鍵名 |
| meta `type` 值 | 與 `"file"` 比較（304） | `ToMetaDto`（只會是 `"file"` 或 `"text"`） | 304 |
| 端點路徑 | `/clipboard/meta`、`/clipboard`、`/clipboard/data`、`/otp` | `MapGet`／`MapPost` | 74、89、94、135、238、253、265、303、322 |
| 下載回應 | 305、308 直接把 URL 內容設為剪貼簿，靠 `Content-Type` 判斷類型 | 文字 `text/plain; charset=utf-8`；檔案 `payload.MimeType` | MIME 表在 `MimeTypesByExtension`，沒列到的副檔名會變 `application/octet-stream` |
| 金鑰不符的回應 | 與 `unauthorized` 比較（99、137、267） | `StartAsync` 開頭的中介軟體寫出的本文 | 99、137、267 |
| 捷徑版本 | `shortcutVersion`（3）與 meta 的 `minShortcutVersion` 比較（188–190） | `ClipSyncServer.MinShortcutVersion`，由 `ToMetaDto` 放進 meta | 兩側一起改時，3 與 `MinShortcutVersion` 都要調高 |
| 簡訊分隔字串 | `<<ClipSync:next>>`（318） | `OtpInbox` | 318 |
| 配對 QR | 46 取文字、47 解析、48/50 取 `url`/`key` | `PairingQrCode.BuildPayload` JSON 鍵名 `url`、`key` | 48、50 的鍵名 |
| 輪詢間隔 | 325 等待（預設 1 秒） | 無對應 | 只在捷徑端調 |
| port | 由 QR 的 `url` 帶入 | `AppConfig` 的 Port（預設 913） | 不用改捷徑，重新配對即可 |

## 觀察到的細節（不是已確認的 bug，改邏輯前先知道）

- 238、253 的 `WFJSONValues`（含 `clipboard-image.jepg` 的拼字）是舊版 Base64/JSON 時代的殘留；因為請求本文類型是「檔案」（`WFHTTPBodyType=File`，使用 `currentClip`），實際上不會送出。Windows 端已在 `dda7482` 改為 raw bytes。
- 265、303 這兩個 GET 動作以前也帶著 `WFRequestVariable={currentClip}` 與本文類型「檔案」。剪貼簿是照片時，iOS 會把每一輪的 GET 都算成「分享照片」，一次執行累積約 20 次就以「此動作正在嘗試分享 21 個照片項目」擋下並停止捷徑。已移除這兩個 GET 的本文設定。
- 236 的判斷用「副檔名」：副檔名是 `txt` 或空 → 文字；其他（如 `png`、`heic`、`pdf`）→ 檔案。圖片從相簿複製時副檔名通常有值，所以走檔案分支。
- 文字上傳的判斷看「內容有沒有變」（237），檔案則看「大小有沒有變」（252）；兩個不同大小但不同內容的檔案連續複製不會被偵測到，大小相同的檔案也不會重傳。
- 305 與 308 的動作完全相同，檔案與文字分支目前沒有差別。
- 300 的 `RemoteFileName` 沒有被使用。
- v3.1.0 以前的 296 引用的是 299（取 `fileName`）的輸出，而 299 在 296 之後才執行，所以 `NewUpdatedAt` 拿到的是上一輪的檔名（文字時為空）。電腦端有沒有新內容的判斷因此失準，上傳後的回應 `updatedAt` 也永遠比不上，導致每輪都重新下載、把手機剛複製的內容蓋掉。已改成引用 295。

## 連結沿革（新到舊）

| 日期 | commit | 連結 ID | 備註 |
|---|---|---|---|
| 2026-12-10 | — | `914821a1057f46de927d4d5a08241b93` | 目前版本 ClipSync v3.3.0：「我的iPhone」的位置（6、7、121、159、184、289）加上 `fileProviderDomainID`（`com.apple.FileProvider.LocalStorage`）。v.3.2.3 只有 `LocalStorage`，iOS 27 以前讀不到；只用捷徑預設資料夾則需要 iCloud Drive，關掉時會顯示位置不存在 |
| 2026-12-06 | — | `3d9a38ecaf314723ba7f662fa765accd` | ClipSync v.3.2.4：分享表單的上傳（74、89、94）加上 `X-ClipSync-Share: 1`，Windows 端據此對分享的網址與檔案跳通知（`shortcutVersion` 維持 1，舊版仍可使用，只是分享網址時不通知） |
| 2026-12-04 | — | `4baf19eea8164e9da471c6d11fa74959` | ClipSync v.3.2.3：「我的iPhone」的位置（6、7、121、159、184、289）從裝置專屬的絕對路徑改成「On My iPhone」（LocalStorage），不再依賴原本那台 iPhone 的 App Group 路徑 |
| 2026-12-02 | — | `0c43875a5bbd456ab1e731990c5feacf` | ClipSync v3.2.2：從 Safari 拷貝的網址（網址列、拷貝連結）在同步迴圈裡改成以文字送出，不再變成 html 檔（223–234） |
| 2026-12-02 | — | `dd28baaf068d498389f317f5065c1667` | ClipSync v3.2.1：設定檔改成先轉成辭典再儲存（121、159、184、289 前），修正 v3.2.0 把設定存成 `clipsync-config.json.txt`、每次啟動都要求掃 QR 的問題 |
| 2026-12-02 | — | `8f6f71a43ce543b189f51c8570ce1f77` | ClipSync v3.2.0（`shortcutVersion` 1；同內容先以名稱 ClipSync 發布過 `26b2358ab12e4d9bad54d2317acd2a61`，已改名重發）：上傳後記下回應的 `updatedAt`，不再把自己上傳的內容下載回來（240–245、255–260）；可從分享表單傳送單一項目並保留檔名（65–133）；修正 296 誤接 `fileName` 的引用；Safari 網頁與網址改為以文字送出網址（86–91）；金鑰不符時清空設定檔並通知重新配對，連線成功時通知開始同步（98–124、136–206、266–292）；啟動時比對捷徑版本，太舊時從 README 取出共享連結直接開啟，Windows 端太舊時通知（2–4、186–205）；移除 GET 動作殘留的請求本文，避免複製照片後被 iOS 以分享太多照片為由停止；分享時只把 html（Safari 網頁）轉成網址，避免影像轉 URL 失敗（77–85）；連線資料改成依 Wi-Fi 名稱分組儲存，換到沒有資料的網路時連線前就提示，新增的資料在連線成功後才寫入（5–64、163–185），金鑰不符時只刪除目前那一組 |
| — | — | `f55c3e0c46c745fdbeb86d426d88a71f` | ClipSync v3.1.0；新增每輪把最近 10 分鐘的簡訊送到 `/otp` |
| 2026-11-25 | — | `8205c3dfd71549cf9a78eb36c2d4ba07` | ClipSync v3.0.2；設定檔的讀取與儲存統一為「我的iPhone」同一位置 |
| 2026-10-08 | `6d5aa97` | `53703918479549869180d8c095528262` | 讀取在「我的iPhone」、儲存在 iCloud Drive |
| 2026-10-05 前 | — | `8fd10748b3ca494eaf19d899d190c8c3` | |
| 2026-10-03 | `de8026d` | — | 「初回同期の上書き修正版」：修正首次同步時手機內容覆蓋電腦剛複製內容的問題（B 段的初始基準應是這次的修正，但尚未與舊版比對確認） |
| 2026-10-02 | — | `9f1789c0cf96416c…`、`249ea8c75f0445c3a05a082…` | README 早期版本（ID 尾碼已截斷） |
