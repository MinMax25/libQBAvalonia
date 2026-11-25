# libQBAvalonia 概要

## 目的と位置づけ

libQBAvaloniaはQBシリーズのAvaloniaアプリケーションで再利用する、UI・アプリケーション基盤ライブラリです。WPF用の`libQB`とは別実装であり、QBTemplateがアプリ側の構成例となります。ライブラリ自身はアプリの起動処理やComposition Rootを所有しません。

## 動作環境

| 項目 | 現行構成 |
|---|---|
| Target Framework | `net10.0` |
| ライブラリのバージョン | `1.0.0` |
| UI | Avalonia 12.1.6 |
| 対象環境 | デスクトップ向け（`IClassicDesktopStyleApplicationLifetime` を使うAvaloniaデスクトップアプリ）。モバイル・ブラウザ、AOT・トリミングは対象外 |
| Nullable参照型 | 有効 |
| 主な依存 | Avalonia.Controls.DataGrid 12.1.2、Xaml.Behaviors.Avalonia 12.1.5、CommunityToolkit.Mvvm 8.4.2、Material.Icons.Avalonia 3.0.2、Tomlyn 2.11.1 |
| ライセンス | MIT（[LICENSE.txt](../LICENSE.txt)） |

上記は`libQBAvalonia.csproj`に記載された構成です。QBTemplateは別プロジェクトなので、依存パッケージやアプリの対応環境を混同しないようにしてください。

## 提供機能の全体像

| 名前空間・フォルダ | 提供内容 | 詳細 |
|---|---|---|
| `Attributes` | DI登録意図を示す属性、`PageCacheMode` | [公開型リファレンス](ClassReference.md) |
| `Behaviors` | コンテキストメニュー要求を抑制するBehavior | [アーキテクチャ](Architecture.md) |
| `DialogServices` | ファイル・フォルダ選択、共通メッセージダイアログ | [公開型リファレンス](ClassReference.md) |
| `WindowServices` | DIで解決したViewModelを使うモーダルウィンドウ | [公開型リファレンス](ClassReference.md) |
| `ProgressServices` | Overlay / Modal進捗表示、キャンセル・進捗報告 | [利用ガイド](../ProgressServices/README.md) |
| `UndoRedo` | アクションによるUndo/Redo履歴 | [公開型リファレンス](ClassReference.md) |
| `Localization` | 内蔵リソースと外部RESXの切り替え、検証 | [Localization](Localization.md) |
| `Settings` | 汎用設定ストア、TOML、破損時の分類・保護 | [Settings](Settings.md) |
| `ValueConverters` | テーマ・真偽値・数値・文字列のBinding変換 | [公開型リファレンス](ClassReference.md) |
| `Enums` | `BaseTheme` などの共通型 | [公開型リファレンス](ClassReference.md) |

## 利用アプリケーション側で実装するもの

- DIコンテナの構築、属性のスキャンと登録規則
- ページの遷移制御、View/ViewModelの寿命管理
- 言語パックの配置場所、リソース登録、選択言語の保存、警告表示
- 設定モデルと保存先、設定エラー時の起動継続・中止の判断
- 共通ダイアログに与えるアプリ固有の文言

QBTemplateにおける具体的な実装は[QBTemplateのArchitecture](https://github.com/MinMax25/QBTemplate/blob/main/docs/Architecture.md)を参照してください。

## ビルド・配布の現状

`README.md`にある`dotnet restore`、`dotnet build`、`dotnet pack`の手順を参照してください。`dotnet pack`はローカルパッケージを作る操作であり、NuGetへの公開を意味しません。QBTemplateは現時点でProjectReferenceを利用します。

## 関連文書

- [アーキテクチャ](Architecture.md)：モジュール構成と責務
- [公開型リファレンス](ClassReference.md)：主要な公開型・API
- [Localization](Localization.md)：言語パックとキー解決
- [Settings](Settings.md)：設定ストアの読み書きと異常処理
- [ProgressServicesガイド](../ProgressServices/README.md)：進捗表示の使用例
