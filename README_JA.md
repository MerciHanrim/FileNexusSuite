<div align="center">

<img src="./docs/images/icon.png" width="88" alt="">

# File Nexus Suite

**ファイルの結合、変換、整形、名前の変更を、ひとつのウィンドウで。**

![Windows](https://img.shields.io/badge/Windows-native-2F5FD0)
![C#](https://img.shields.io/badge/C%23-.NET%2010-2F5FD0)
[![License](https://img.shields.io/badge/license-MIT-2F5FD0)](./LICENSE)

[English](./README.md) · [한국어](./README_KO.md) · **日本語** · [简体中文](./README_ZH_CN.md) · [繁體中文](./README_ZH_TW.md)

<img src="./docs/images/ja/demo.gif" width="860" alt="28 秒のデモ：8 個のファイルをドロップして結合し、改行を修正し、ファイル名にタグを付け、一覧からフォルダを一つ外して残りの写真の名前を変更し、Workflow で 7 つの章を電子書籍にする">

</div>

File Nexus Suite は、原稿、メモ、字幕、スキャン文書、電子書籍など、テキストファイルをたくさん扱う方のための Windows アプリです。ふつうなら 6 つのソフトが必要な作業を、ひとつにまとめました。処理はすべてお使いのパソコンの中で行われ、ファイルがどこかに送信されることはありません。

## ダウンロード

最新版は [Releases](https://github.com/MerciHanrim/FileNexusSuite/releases/latest) ページから入手できます。64 ビット版の Windows 10 と 11 向けに 2 種類あり、どちらもほかに何かをインストールする必要はありません。

| ファイル | 内容 |
|---|---|
| `FileNexusSuite_…_setup.exe` | 自分のアカウントにインストールし、スタートメニューに登録します。管理者権限は不要です |
| `FileNexusSuite_…_portable.zip` | 展開して `FileNexusSuite.exe` を起動します。USB メモリーからも使え、設定と結果はそのフォルダに残ります |

インストール版は、別のフォルダを選ばないかぎり `ドキュメント\File Nexus Suite` に保存します。アンインストールしても結果のファイルは残ります。

> [!NOTE]
> **初めて起動するとき、「Windows によって PC が保護されました」と表示されることがあります。** File Nexus Suite はコード署名証明書を持たない小さな無料プロジェクトなので、Windows が作成者を確認できないためです。有害なものが見つかったという意味ではありません。
>
> 上のページからダウンロードしたファイルであれば、**詳細情報**をクリックし、**実行**を選んでください。本物かどうかを確かめるには、PowerShell の `Get-FileHash <ファイル>` で表示される SHA-256 の値を、そのページの値と比べてください。ソースコードはすべてこのリポジトリで公開しています。

## 7 つの機能

| | |
|---|---|
| **Text Merger** | 複数のファイルをひとつのテキストに結合 |
| **Text Converter** | TXT を EPUB に、EPUB を TXT に変換 |
| **Text Fixer** | ひとつのテキストの乱れた改行を修正し、変更箇所をすべて表示 |
| **Bulk Fixer** | 複数のファイルの改行をまとめて修正 |
| **Tag Editor** | ファイル名の `[タグ]` を追加・削除 |
| **Batch Renamer** | フォルダとファイルの名前をルールに従って変更し、番号を付ける |
| **Workflow** | 複数の機能を順番にまとめて実行 |

## Text Merger

ファイルをドロップして順番を決めると、ひとつのテキストとして保存します。TXT、Markdown、CSV、HTML などのテキストファイルに加え、DOCX、PDF、XLSX、HWPX も読み込めます。文字コードはファイルごとに自動で判別し、結合する前に表示します。

<p align="center"><img src="./docs/images/ja/text-merger.png" width="800" alt="8 個のファイルとそれぞれの文字コードを表示した Text Merger"></p>

## Text Converter

テキストファイルから電子書籍を作ります。タイトルと著者を入力し、区切り線や空行を基準に章を分けられます。画像を選ぶと表紙になります。反対に EPUB を TXT に変換することもでき、本の中の画像をテキストと一緒に保存できます。進み具合と結果はファイルごとに表示されます。

<p align="center"><img src="./docs/images/ja/text-converter.png" width="800" alt="7 個のファイルを EPUB に変換した Text Converter"></p>

## Text Fixer と Bulk Fixer

PDF や古い文書からコピーした文章は、文の途中で改行されていることがよくあります。この 2 つの機能は、途切れた行をつなぎ、余分な空行を減らし、長すぎる段落を分けます。一般文書用と小説用のプリセットがあり、結合のルールは「韓国語·その他」と「English」から選ぶか、自動に任せられます。

ひとつの文章を修正の前後で見比べるなら Text Fixer、フォルダごと処理するなら Bulk Fixer をお使いください。修正した文章は新しいファイルとして保存され、**続けて作業**を押すと、結合など次の機能でそのまま開けます。

<p align="center"><img src="./docs/images/ja/text-fixer.png" width="800" alt="元のテキストと修正済みテキストを並べ、変更箇所に印を付けた Text Fixer"></p>

<p align="center"><picture>
  <source media="(prefers-color-scheme: dark)" srcset="./docs/images/ja/bulk-fixer-dark.png">
  <img src="./docs/images/ja/bulk-fixer.png" width="800" alt="Bulk Fixer で 7 個のファイルを修正した画面。オプションとプレビュー付き">
</picture></p>

## Tag Editor

タグを付ける、外す、新しいタグに置き換える。入力している間に、変更後の名前が元の名前の横に表示されるので、実行する前に結果を確かめられます。

<p align="center"><img src="./docs/images/ja/tag-editor.png" width="800" alt="元の名前と変更後の名前を並べて表示した Tag Editor"></p>

## Batch Renamer

写真にフォルダ名と番号を付けたり、フォルダの名前そのものを変えたりできます。重複する名前は赤く表示され、解決するまで何も変更されません。間違えて追加したフォルダは、× ボタンで一つずつ一覧から外せます。

<p align="center"><img src="./docs/images/ja/batch-renamer.png" width="800" alt="写真にフォルダ名と番号を付ける Batch Renamer"></p>

## Workflow

複数の機能をワンクリックで順番に実行します。原稿の各章を追加すると、改行を修正し、1 つに結合して、電子書籍にします。最後に名前へタグを付けることもできます。各ステップは、それぞれの機能で最後に設定したオプションを使います。元のファイルは読み取るだけで、途中で失敗したり中止したりした場合は何も保存されません。

<p align="center"><img src="./docs/images/ja/workflow.png" width="800" alt="7 つの章を 3 つのステップで 1 冊の電子書籍にした Workflow"></p>

## 安心して使うために

- **ファイルはお使いのパソコンの中だけにあります。** アプリはネットワークを使いません。
- **結合、変換、修正では新しいファイルを作ります。** 同じ名前のファイルがあるときは、先に確認します。
- **名前の変更は元に戻せます。** 途中で止めた場合も同じです。
- **壊れたファイルはお知らせします。** 黙って書き換えることはありません。

## 言語とテーマ

日本語、英語、韓国語、中国語（簡体字・繁体字）に対応しています。テーマはライトとダークがあり、Windows の設定に合わせることもできます。ショートカットキーも変更できます。

この文書とアプリの日本語は、まだ母語話者の確認を受けていません。不自然な表現があれば、[Issues](https://github.com/MerciHanrim/FileNexusSuite/issues) で教えていただけると助かります。

## ソースからビルドする

Windows と [.NET 10 SDK](https://dotnet.microsoft.com/download) が必要です。

```powershell
cd windows
dotnet run -c Release --project src/FileNexus.App
```

テストの方法、コードの構成、v1 との違いは [windows/README.md](./windows/README.md)（英語）にあります。

## リポジトリの構成

| フォルダ | バージョン | 状態 |
|---|---|---|
| [`windows/`](./windows) | v2、C# と WPF で作った Windows ネイティブアプリ | 現在のバージョン |
| [`python/`](./python) | v1.1.4、Python と PySide6 | 開発終了 |

関連文書（英語）：[プロジェクトの始まり](./docs/STORY.md) · [v2 の変更履歴](./windows/CHANGELOG.md) · [v1 の変更履歴](./python/CHANGELOG.md) · [セキュリティポリシー](./SECURITY.md)

## ライセンス

[MIT ライセンス](./LICENSE)。Copyright © 2026 Hanrim

アプリは .NET、AvalonEdit、PdfPig、UTF.Unknown を、インストーラーは Inno Setup を使って作られています。それぞれのライセンスは[第三者に関する通知](./windows/THIRD-PARTY-NOTICES.md)と、アプリの**設定 → ライセンス**にあります。
