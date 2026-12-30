[English](README.md) · [**日本語**]

# Headroom Taskbar

Headroom Taskbar は、AI の残量を Windows 11 のタスクバーの中に常時表示します。独立したウィンドウはなく、確認も設定もタスクバーから行います。デスクトップウィジェット版の [Headroom](https://github.com/tesuheee/headroom-ai-usage-monitor) から派生したアプリです。

対応している AI:

- Codex
- Claude Code
- Muse
- Gemini

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/taskbar-dark.png">
  <img src="docs/images/taskbar-light.png" alt="Windows のタスクバーの、アプリのボタンと通知領域の間に表示された Claude、Codex、Muse、Gemini の使用量">
</picture>

## 表示の見方

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/images/usage-dark.png">
  <img src="docs/images/usage-light.png" width="880" alt="タスクバーに並んだ Claude、Codex、Muse、Gemini の使用量。枠ごとの残量、線、リセットまでの残り時間">
</picture>

通知領域の左に、各サービスを並べて表示します。

- Claude のロゴと青い線: Claude Code
- OpenAI のロゴと緑の線: Codex
- Muse のロゴと紫の線: [Muse](#muse)
- Gemini のロゴと水色の線: [Gemini](#gemini)

初期状態では Claude Code と Codex を表示します。表示するサービスは `表示` メニューで、並び順は `表示 > 並び順` で選べます。文字の色は、タスクバーの明るさ（ライト / ダーク）に合わせて変わります。

| 表示 | 意味 |
|---|---|
| `5h` / `7d` | 5時間枠 / 週間枠 |
| 数字と線 | 残量（%） |
| 右の文字 | リセットまでの残り時間、またはリセット時刻 |
| 線が黄色 / 赤 | 残量がしきい値以下（初期値は 50% / 30%） |
| 数字が赤い | 残量が赤のしきい値以下。使い切ると 0% になります |
| 灰色 | API の制限や接続エラーで最後の値を表示中、または週間枠を使い切って5時間枠を使えない状態 |

- 数字（%）か線を左クリックすると、全サービスの残量と使用量が切り替わります。残量は線と数字が99%から減り、使用量は0%から増えます。
- リセットの表示を左クリックすると、全サービスの5時間枠と週間枠がまとめて残り時間と日時の間で切り替わります。個別に設定するには「表示」メニューを使います。
- ロゴを左クリックするか、表示内を右クリックすると、詳細と設定のメニューが開きます。

### アプリのアイコンとの配置

タスクバーのボタンの位置を読み取り、空いている場所にだけ表示します。空きが減ると線を短くし、次にリセットの文字を省きます。それでも入らない間は、通知領域のアイコンで表示します。

タスクバー内の表示は Windows 11 のメインディスプレイで動作します。Windows の公開された拡張機能ではないため、Windows の更新で動作が変わることがあります。

### 通知領域のアイコン

メニューの `表示 > 通知領域のアイコンに表示` で切り替えられます。Windows 10 では常にこの形です。数字は5時間枠、下のバーは週間枠の残量で、`!` はログインが必要、`–` はデータなしを表します。

## Muse

`表示 > Muse を表示` で、Meta のパーソナルエージェント [muse.ai](https://muse.ai) の週間枠を追加できます。追加トークンがあるアカウントでは、その残高を2段目に `+` として表示します。`ログイン…` を選び、開いたウィンドウの muse.ai でサインインしてください。使用量を読み取れるとウィンドウは自動で閉じます。サインインの状態はこのアプリ専用のブラウザプロファイルに保存され、アプリがパスワードや Cookie を読み取ることはありません。`ログアウト` でプロファイルの内容を消去します。

Muse には5時間枠と公式の使用量 API がありません。サイトの設定画面が使う値を読み取るため、muse.ai の変更で取得できなくなることがあります。更新は最短5分間隔です。Windows 11 に標準で入っている [WebView2 ランタイム](https://developer.microsoft.com/microsoft-edge/webview2/)が必要です。

## Gemini

`表示 > Gemini を表示` で、Gemini アプリの5時間枠と週間枠を追加できます。[gemini.google.com/usage](https://gemini.google.com/usage) に表示される値で、Gemini CLI、Antigravity、Gemini API の使用枠とは別のものです。`ログイン…` を選び、開いたウィンドウで Google にサインインしてください。Muse と同じく、サインインの状態はこのアプリ専用のブラウザプロファイルに保存され、`ログアウト` で消去します。アプリがパスワードや Cookie を読み取ることはありません。

公式の使用量 API がないため、サイトの変更で取得できなくなることがあります。更新は最短5分間隔で、WebView2 ランタイムが必要です。

## 商標

このアプリは非公式で、Anthropic、OpenAI、Meta、Google とは関係ありません。ロゴは各社の商標です。

## メニュー

- **今すぐ更新** / **ブースト**（一定時間だけ高頻度で更新）
- **表示**: 表示する場所、表示するサービスと並び順、表示の言語、残量 / 使用量、リセットの残り時間 / 時刻
- **更新間隔**、**警告する残量**
- **Claude / Codex / Muse / Gemini アカウント**: ログイン、ログアウト。Claude と Codex はログイン方法（ブラウザOAuth / CLI / 自動）も選択
- **Windows の起動時に開始**
- **メニューの言語**: 表示の言語とは別に設定できます

## 動作環境

64bit の Windows 10 / 11 と .NET Framework 4.8 以上。

## データの保存先

- 認証情報: `%USERPROFILE%\.claude\.credentials.json` と `%USERPROFILE%\.codex\auth.json`（各 CLI と共用）
- 設定: `%LOCALAPPDATA%\HeadroomTaskbar\settings.json`。初回起動時に、バージョン 1.0.0（`HeadroomTray`）または Headroom の設定があれば、その値を引き継ぎます
- Muse と Gemini のサインイン状態: `%LOCALAPPDATA%\HeadroomTaskbar\muse-browser` と `gemini-browser`
- ログ: `%USERPROFILE%\.headroom-taskbar`

Headroom と同時に起動できます。その場合、使用量 API への問い合わせはそれぞれが行います。

## ビルドとテスト

.NET Framework 4.8 Developer Pack が必要です。初回のビルドで、WebView2 SDK を nuget.org から `packages\` に取得します。

```powershell
.\build.ps1
.\tests\run-tests.ps1
```

`bin\HeadroomTaskbar.exe` ができます。バージョンは `VERSION` ファイルで決まります。`.\build.ps1 -Version 1.0.0` で `releases\` に配布用 zip を作ります。`v` + `VERSION` のタグを push すると GitHub Release が公開されます。

API を呼ばずに表示を確認する場合は、[フィクスチャ](docs/fixtures/README.md)を指定して起動します。

```powershell
.\bin\HeadroomTaskbar.exe --fixture .\docs\fixtures\03-weekly-exhausted
```
