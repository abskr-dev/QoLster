**日本語** · [English](README.en.md)

![QoLster — Quick On-Demand Link Holster](docs/media/banner.png)

**QoLster（クォルスター）** は、アプリ、フォルダー、ファイル、Webサイトを自分で決めたキーワードで開ける Windows ランチャーです。ファイルを登録済みのアプリにドロップすれば、開くアプリをその都度選べます。

## ダウンロード

[QoLster 1.0.0](https://github.com/abskr-dev/QoLster/releases/tag/v1.0.0) · Windows x64

| 配布版 | 初めて使う |
| --- | --- |
| QoLster（同梱版） | [初回用 (90 MB)](https://github.com/abskr-dev/QoLster/releases/download/v1.0.0/QoLster-1.0.0-windows-x64.zip) |
| QoLster Lite | [初回用 (711 KB)](https://github.com/abskr-dev/QoLster/releases/download/v1.0.0/QoLster-Lite-1.0.0-windows-x64.zip) |

迷ったら **同梱版** を選んでください。.NET の追加インストールは不要です。

[動作環境](#動作環境) · [使い始める](#使い始める) · [更新方法](#更新方法) · [操作デモ](#操作デモ) · [ソースから起動](#ソースから起動) · [MIT](LICENSE)

<kbd>Ctrl</kbd> + <kbd>Space</kbd> で呼び出す → <code>cmd</code> と入力 → <kbd>Enter</kbd> でコマンドプロンプトを起動

[![cmd でコマンドプロンプトを検索し、Enter で起動](docs/media/launch.gif)](docs/media/launch.mp4)

## 動作環境

Windows x64 向けです。**迷ったら同梱版を選んでください。**

| 配布版 | .NET のインストール |
| --- | --- |
| 同梱版（QoLster） | 不要。ランタイムを同梱しています。 |
| 軽量版（QoLster-Lite） | [.NET Desktop Runtime 10（Windows x64）](https://dotnet.microsoft.com/ja-jp/download/dotnet/10.0) が未導入の場合のみ必要です。 |

どちらも実行に .NET SDK は不要です。

## 使い始める

1. [ダウンロード](#ダウンロード)から **初回用** ZIP を選びます。ソースから試す場合は[ソースから起動](#ソースから起動)へ。
2. ZIP を右クリックして **「すべて展開」** を選び、書き込み可能な新しいフォルダーに展開します。
3. 展開先の **`QoLster.exe`** をダブルクリックします。見つからない場合はエクスプローラーで `QoLster.exe` を検索してください。ほかのファイルも展開先に残してください。
4. 初回ガイドで呼び出しキーと保存先を確認します。初期設定のポータブル版では、本体と同じフォルダーにデータを保存します。
5. 「アプリの一括登録」で **コマンド プロンプト** にチェックを入れたまま「登録」を押すと、上の操作を試せます。

<kbd>Tab</kbd> で次の候補へ移動、<kbd>F2</kbd> でキーワードを編集、<kbd>Esc</kbd> で画面を隠せます。

## 更新方法

初回公開では初回用 ZIP のみ配布します。次回以降、更新用 ZIP が公開されたら以下の手順で更新できます。

1. [ダウンロード](#ダウンロード)から同じ配布版の **更新用** ZIP を選びます。**展開は不要です。**
2. QoLster の **「…」→「ZIP から更新…」** でその ZIP を選び、バージョンを確認して更新します。
3. 再起動後もリンクと設定は引き継がれます。戻す場合は「…」→「以前のバージョンに戻す…」で `backup` 内の ZIP を選びます。復元対象は本体のみです。

初回用の `-windows-x64.zip` と GitHub の「Source code」は更新には使えません。「更新を確認」は指定フォルダーを検索します。

## 操作デモ

<details open>
<summary>右クリックから「管理者として実行」を選ぶ</summary>

[![コマンドプロンプトの右クリックメニューとショートカット Ctrl + Enter](docs/media/admin.gif)](docs/media/admin.mp4)

</details>

<details open>
<summary>ファイルをアプリにドロップして開く（CSVはExcelやVS Code、PNGはペイント）</summary>

[![ファイルを開きたいアプリの行にドロップ](docs/media/open-with.gif)](docs/media/open-with.mp4)

</details>

<details open>
<summary>フォルダーとアプリはドロップ、URLは検索欄に貼り付けて登録</summary>

[![素材集とメモ帳をドロップし、GitHubのURLを検索欄でCtrl + Vして登録](docs/media/register.gif)](docs/media/register.mp4)

</details>

## ソースから起動

### 使用パッケージ一覧

| 名前 | 用途 |
| --- | --- |
| .NET 10（WPF・Windows Forms） | 画面の表示とタスクトレイへの常駐 |
| SQLite（Windows 標準の `winsqlite3.dll`） | 利用履歴の保存。追加インストールは不要です。 |
| [YamlDotNet 18.1.2](YamlDotNet-LICENSE.txt) | リンクと設定の読み書き。両版に同梱されているため、個別のインストールは不要です。 |

### 開発環境


<details>
<summary>.NET 10 SDK と PowerShell 7 で試す</summary>

Windows x64 の環境で、リポジトリ直下から次のコマンドを実行します。初回は NuGet から依存パッケージを取得します。

~~~powershell
dotnet run --project QoLster.csproj -c Debug
~~~

</details>

[使い方とビルド](GUIDE.md) · [変更履歴](CHANGELOG.md) · [プライバシー](docs/プライバシー.html)

QoLster は、生成AIに自然言語で指示を出す「バイブコーディング」で開発しています。

## ライセンス

QoLster のコード、ドキュメント、ロゴ、アイコンは [MIT License](LICENSE) で利用できます。第三者の素材やライブラリには、それぞれのライセンスが適用されます。
