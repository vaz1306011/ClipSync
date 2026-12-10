# ClipSync

Windows と iPhone の間でクリップボードをリアルタイムに同期する小さなツールです。テキスト・画像・任意のファイルに対応し、ローカルネットワーク経由で直接転送します。

## ダウンロード

### Windows

[最新の Release をダウンロード](https://github.com/vaz1306011/ClipSync/releases/latest)

### iPhone

[Shortcuts ショートカットを開く](https://www.icloud.com/shortcuts/22838cb2d2af4986be8675e53a603ad8)

Safari でリンクを開き、「ショートカットを追加」をタップして保存します。下の QR コードを iPhone のカメラで読み取ってもリンクを開けます。

<img src="https://quickchart.io/qr?text=https%3A%2F%2Fwww.icloud.com%2Fshortcuts%2F22838cb2d2af4986be8675e53a603ad8&size=200" alt="ショートカットのダウンロード用 QR コード" width="200">

## 使い方

1. 上記リンクから最新の Release の `ClipSync.WindowsApp.exe` をダウンロードして起動する。初回は設定画面が開き、アプリはシステムトレイに常駐する
2. iPhone にショートカットを追加する
3. ショートカットを初めて実行すると「このネットワークの接続先がありません」と表示されるので、「QR コードで追加」を選び、Windows のトレイメニューから「ペアリング QR コードを表示」を開いてスキャンする。接続先は Wi-Fi の名前ごとに保存され、次回からは今いるネットワークの接続先に自動でつながる。別のネットワーク（別の Wi-Fi や、iPhone のインターネット共有）で使うときも、同じ手順でそのネットワークの接続先を追加する
4. ショートカットはループ処理になっており、実行中は数秒おきに双方のクリップボードを比較して自動的に同期する
   - Windows でコピーした内容（テキスト・画像・任意のファイル）が iPhone 側に反映される
   - iPhone でコピーした内容も同様に Windows 側に反映される
5. 同期を止めたいときは、実行中の画面に表示されている停止ボタンをタップしてショートカットを終了する
6. 写真やファイルを 1 つだけ送りたいときは、写真・ファイルなどの App の共有メニューから「ClipSync」を選ぶ。その項目を Windows のクリップボードに送って通知を出し、同期のループには入らずに終了する。ファイルや URL を受け取った Windows 側にも通知が出て、クリックするとファイルはフォルダーに表示し、URL はブラウザーで開く。受け取ったファイルは「ダウンロード」フォルダー（設定画面の「一般」の「ダウンロード先」で変更可能）に保存し、同じ名前のファイルがあれば上書きせずに `名前 (1).拡張子` のように番号を付ける。保存先に書き込めないときは一時フォルダー（`%TEMP%`）に保存する。同期のループで届いたファイルは貼り付け用なので、常に一時フォルダーに置く

注意事項：

- 使い始めの数回は、iPhone でコピーしたときに、項目を Windows（の IP アドレス）に送信してよいかの確認が出ます。ショートカット App が、送信する内容を数ごと・種類ごとに確認するためです。「常に許可」を選ぶと、何回か選んだあとは実行し直しても聞かれなくなります。ショートカットが作った内容では確認が出ないため、起動時にまとめて出すことはできません。SMS の確認は、QR コードで接続先を追加した直後に最新の SMS を使って出すので、同期中に最初の SMS が届いたときに止まることはありません。
- iPhone でコピーしたファイルは、iOS のクリップボードが元のファイル名を保持しないため、`clipboard.<拡張子>` という名前で Windows 側に届きます。共有メニューから送った場合は元のファイル名のまま届きます。
- iOS が種類を知らない拡張子（どの App も登録していない `.aaa` など）のファイルは、Windows からコピーしても iPhone に貼り付けられません。iOS はそうしたファイルを種類不明として扱い、「ファイル」App などが貼り付けを受け付けないためです。そうしたファイルは zip に圧縮してからコピーしてください。
- iPhone でコピー・共有した `.txt` ファイルは、Windows にはファイルではなくテキストとして届きます。iOS は `.txt` ファイルを中身のテキストとして渡し、選択してコピーしたテキストと区別できないためです（元のファイル名も残りません）。ファイルのまま送りたいときは zip に圧縮してください。
- iPhone と Windows は同じローカルネットワーク上にある必要があります。デフォルトのリッスンポートは `913` です。
- 初回起動時に `%AppData%\ClipSync\config.json` が自動生成され、ランダムなペアリングキーも作成されます。

### トレイメニュー

トレイアイコンをダブルクリックすると設定画面が開きます。設定画面の「一般」で、ペアリング QR コードの表示に変更できます。起動時に設定画面を開かずに常駐させたい場合は、「一般」の「サイレント起動」をオンにします。

- 「設定」：iPhone との接続状態の確認（「一般」。直近 5 秒以内に通信があるか、WebSocket がつながっていれば「接続中」。共有メニューからの送信は通信に数えない。ただし v.3.2.4 より前のショートカットから共有したテキストや URL は区別できず、数える）、同期する内容、認証コードの検出と通知、ポート番号と共有キーなどを変更（「一般」から初期値へのリセットも可能）
- 「ペアリング QR コードを表示」：Shortcuts などでスキャンしてペアリング
- 「設定を再読み込み」：設定ファイルを変更した後に反映

## 主な機能

- **QR コードによるワンタップペアリング**：トレイメニューから QR コードを表示でき、サーバー URL とキーを含む。Shortcuts でスキャンするだけで設定完了。
- **テキスト / 画像 / 任意のファイル**：クリップボードの内容は常に生のバイト列（raw bytes）で転送し、Base64 や JSON でラップしない。拡張子から MIME タイプを判定。
- **認証コードの通知**：`/otp` に SMS 本文（複数可）を送ると、まだ処理していないメッセージから認証コードを抽出する。テキスト入力中ならカーソルの近くに浮動ボタンを表示し、クリックするとコードを直接入力する（右クリックで閉じる）。入力中でなければ通知を出し、クリックしたときだけコピーする。どちらの場合も通知は Windows の通知センターに残り、後からクリックしてもコピーできる。ショートカットは同期中、直近 10 分のメッセージを `/otp` に送る。
- **更新の確認**：Windows アプリは起動時に GitHub の最新 Release を確認し、新しいバージョンがあれば通知する（クリックで Release のページを開く）。ショートカットは起動時に Windows アプリが求める最低バージョンと比べ、古ければこの README の共有リンクから最新版を開く。
- **キー認証**：すべての API 呼び出しは `X-ClipSync-Key` ヘッダーで認証される。キーは初回起動時に自動生成される。

## アーキテクチャ

プロジェクトは Windows アプリ 1 つで構成されています。

```
Windows（トレイ常駐アプリ、内蔵 HTTP サーバー）
   ▲
   │  数秒おきにクリップボードを比較・取得／送信
   ▼
iPhone（Shortcuts）
```

| コンポーネント          | パス                                               | 説明                                                                                                                        |
| ----------------------- | -------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| **ClipSync.WindowsApp** | [src/ClipSync.WindowsApp](src/ClipSync.WindowsApp) | Windows のシステムトレイ常駐アプリ。ASP.NET Core (Kestrel) サーバーを内蔵し、クリップボードの監視・提供、ペアリングを担当。 |

主な API：

| メソッド | パス              | 説明                                                                                                                                                                                                      |
| -------- | ----------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `POST`   | `/clipboard`      | テキストまたはファイルをアップロード（生のバイト列。ファイルの場合は `X-Content-Type: file`、`X-File-Name`、`X-Extension` ヘッダーを付与。日本語などを含むファイル名はパーセントエンコードする）。受け付けたときは `/clipboard/meta` と同じ形式でメタ情報を返す。共有メニューからの送信には `X-ClipSync-Share` ヘッダーを付け、そのファイルや URL は Windows で通知する（このヘッダーがなくても、`X-File-Name` のあるファイルは通知する） |
| `GET`    | `/clipboard/meta` | 現在のクリップボードのメタ情報（種類・ファイル名・MIME・更新日時）と、このサーバーで動くショートカットの最低バージョン（`minShortcutVersion`）を取得                                                                                                                                  |
| `GET`    | `/clipboard/data` | 現在のクリップボードの実体（生のバイト列）を取得                                                                                                                                                          |
| `POST`   | `/otp`            | SMS 本文（UTF-8 テキスト、64 KB まで。複数は `<<ClipSync:next>>` 区切り、新しい順）から認証コードを抽出して通知。処理済みは無視する                                                                       |
| `POST`   | `/probe`          | 本文を受け取って捨てる（クリップボードにも認証コードの検出にも使わない）。ショートカットがペアリング直後に同期ループから最新の SMS を一度送り、Shortcuts の「この接続先にメッセージを送信するか」の確認を、同期中に最初の SMS が届いたときではなく最初に出させるためのもの |

## 開発

- .NET SDK（`net10.0` / `net10.0-windows`。`dotnet --version` で確認可能）：<https://dotnet.microsoft.com/ja-jp/download>
- Windows 側は WinForms を使用するため Windows 上での実行が必須

ソースから実行する場合：

```bash
dotnet run --project src/ClipSync.WindowsApp
```

テストを実行する場合（Windows のみ。サーバーはループバックの空きポートで起動する）：

```bash
dotnet test tests/ClipSync.WindowsApp.Tests
```

ショートカットのファイルを Windows 側と照らし合わせて検査する場合（どの OS でも可）：

```bash
python3 shortcut/check_shortcut.py
```

`main` への push と Pull Request では、GitHub Actions がこの 2 つを自動的に実行します。

`v*` タグを push すると、GitHub Actions が自動的にビルドして Release を作成します。

## プログラムの調整方法

以下のファイルは、特に断りがなければ [src/ClipSync.WindowsApp](src/ClipSync.WindowsApp) からの相対パスです。

### 機能と実装場所

| 機能                                       | 主な実装場所                                                                  |
| ------------------------------------------ | ----------------------------------------------------------------------------- |
| 起動                                       | `Program.cs`                                                                  |
| トレイメニュー、各部品の接続、通知         | `TrayApplicationContext.cs`                                                   |
| Windows のクリップボードの監視・書き込み   | `ClipboardWatcher.cs`                                                         |
| HTTP API、キー認証、アップロード内容の判定 | `Server/ClipSyncServer.cs`                                                    |
| 同期中の内容の保持                         | `Server/ClipboardStore.cs`、`Server/ClipboardPayload.cs`                      |
| HEIC → PNG 変換                            | `Server/HeicConverter.cs`                                                     |
| 設定ファイル（`config.json`）              | `Server/AppConfig.cs`                                                         |
| 設定画面                                   | `SettingsWindow.xaml`、`SettingsWindow.xaml.cs`                               |
| ペアリング QR コード                       | `PairingQrCode.cs`（内容と画像）、`QrCodeForm.cs`（画面）                     |
| QR コードに入れる IP アドレスの選択        | `LocalNetworkInfo.cs`                                                         |
| 認証コードの抽出                           | `Server/OtpExtractor.cs`                                                      |
| 受信済みメッセージの除外                   | `Server/OtpInbox.cs`                                                          |
| 認証コードの浮動ボタン                     | `OtpPopupForm.cs`                                                             |
| 入力欄・カーソル位置の検出                 | `TextInputLocator.cs`                                                         |
| コードの直接入力                           | `KeyboardTyper.cs`                                                            |
| Win32 API の共通呼び出し                   | `NativeMethods.cs`                                                            |
| iOS アプリ向けのサイレントプッシュ         | `Server/PushNotificationService.cs`、`ApnsClient.cs`、`RelayPushClient.cs` 他 |

### よくある変更

| 変えたいこと                         | 変更する場所                                                                                                                  |
| ------------------------------------ | ----------------------------------------------------------------------------------------------------------------------------- |
| ポート番号（自分の環境だけ）         | `%AppData%\ClipSync\config.json` の `Port` を変更し、「設定を再読み込み」の後に再ペアリング                                   |
| ポート番号の初期値                   | `Server/AppConfig.cs` の `Port`（プロパティの初期値と `LoadOrCreate` の 2 か所）                                              |
| 対応する拡張子と MIME タイプ         | `MimeTypesByExtension`。`Server/ClipSyncServer.cs`（受信、`.` なし）と `ClipboardWatcher.cs`（送信、`.` あり）の両方にある    |
| API の追加                           | `Server/ClipSyncServer.cs` の `StartAsync`（キー認証はすべてのパスに適用される）                                              |
| トレイメニューの項目                 | `TrayApplicationContext.cs` のコンストラクター                                                                                |
| 認証コードとみなす条件               | キーワードと追加の正規表現（1 行に 1 ルール、上から順）は設定画面。桁数などは `Server/OtpExtractor.cs` の `CodeRegex`         |
| `/otp` の上限サイズ                  | `Server/ClipSyncServer.cs` の `MaxOtpBodyBytes`                                                                               |
| 「接続中」とみなす時間               | `Server/ClipSyncServer.cs` の `ContactTimeout`                                                                                |
| 同じメッセージを無視する時間         | `Server/OtpInbox.cs` の `Memory`                                                                                              |
| 浮動ボタンの表示時間・大きさ・見た目 | 表示時間は設定画面。他は `OtpPopupForm.cs` の `BaseWidth` / `BaseHeight`、コンストラクター（色）、`OnPaint`（文字・アイコン） |

ペアリング情報は iPhone 側の `ClipSync/clipsync-config.json` に、Wi-Fi の名前ごとの接続先（`{"hosts":[{"network","url","key"}]}`）として保存されます。共有キーが一致しないときは、今のネットワークの接続先だけが自動で削除されます。すべて設定し直すには、このファイルを削除してからショートカットを実行してください。

### ショートカットの変更

ショートカットの全アクション、使用している変数、Windows 側との対応は [shortcut/README.md](shortcut/README.md)（中国語）にまとめています。

次の項目は両側で一致させる必要があります。片方を変えたら、もう片方も変更してください。

- API のパス（`/clipboard`、`/clipboard/meta`、`/clipboard/data`）
- ヘッダー名（`X-ClipSync-Key`、`X-Content-Type`、`X-Extension`、`X-ClipSync-Share`）
- `/clipboard/meta` の項目名（`updatedAt`、`type`、`fileName`）と `type` の値（`text` / `file`）
- ペアリング QR コードの項目名（`url`、`key`）
- ショートカットのバージョン（`ClipSyncServer.MinShortcutVersion` とショートカット冒頭の `shortcutVersion`。両側が一緒に変わったときは両方を上げる）
- `/otp` の区切り文字（`OtpInbox.Separator`。ショートカットの「テキストを結合」アクション）

同期の間隔はショートカットだけで変更できます（ループ末尾の「待機」アクション）。

変更を公開する手順：

1. iPhone のショートカットアプリで編集し、共有メニューから新しい iCloud リンクをコピーする
2. この README の「iPhone」にあるリンクを差し替える。リンクの ID は文字のリンクと QR コード（[QuickChart](https://quickchart.io/) で表示している画像の URL）の 2 か所にあるので、両方を変える（QR コードの画像は保存していないので、生成し直す必要はない）。設定画面の「このアプリについて」に出すリンク（`PairingQrCode.ShortcutShareLink`）も同じものに変える。3 か所の ID が一致しているかは `check_shortcut.py` が検査する
3. `https://www.icloud.com/shortcuts/api/records/<リンクの ID>` を開き、`fields.shortcut.value.downloadURL` の URL（`${f}` は任意のファイル名に置き換える）からダウンロードして `shortcut/ClipSync.shortcut` を上書きする
4. 内容を解析して、[shortcut/README.md](shortcut/README.md) を更新する

```bash
python3 shortcut/dump_shortcut.py shortcut/ClipSync.shortcut
```

5. 検査スクリプトで、Windows 側との食い違い（存在しないパスやヘッダー、後で実行されるアクションの出力の参照、本文付きの GET、バージョンの不一致など）がないことを確認する

```bash
python3 shortcut/check_shortcut.py
```
