# libQBAvalonia 概要

更新者：Codex
最終更新日時：2026-12-03 13:52

## 目的と位置づけ

libQBAvaloniaはQBシリーズのAvaloniaアプリケーションで再利用する、UI・アプリケーション基盤ライブラリです。WPF用の`libQB`とは別実装です。ライブラリ自身はアプリの起動処理やComposition Rootを所有しません。

## 動作環境

| 項目 | 現行構成 |
|---|---|
| Target Framework | `net10.0` |
| ライブラリのバージョン | `2.0.0` |
| UI | Avalonia 12.2.1 |
| 対象環境 | デスクトップ向け（`IClassicDesktopStyleApplicationLifetime` を使うAvaloniaデスクトップアプリ）。モバイル・ブラウザ、AOT・トリミングは対象外 |
| Nullable参照型 | 有効 |
| 主な依存 | Avalonia 12.2.1、Avalonia.Controls.DataGrid 12.1.2、Avalonia.Controls.ColorPicker 12.2.1、Xaml.Behaviors.Avalonia 12.2.0、CommunityToolkit.Mvvm 8.4.2、Tomlyn 2.11.1 |
| ライセンス | MIT（[LICENSE.txt](../LICENSE.txt)） |

上記は`libQBAvalonia.csproj`に記載された構成です。利用アプリの依存パッケージや対応環境は、ライブラリの構成とは別に確認してください。

## 提供機能の全体像

| 名前空間・フォルダ | 提供内容 | 詳細 |
|---|---|---|
| `Attributes` | DI登録意図を示す属性、`PageCacheMode` | [公開型リファレンス](ClassReference.md) |
| `Behaviors` | コンテキストメニュー要求の抑制、DataGrid操作・件数通知Behavior | [共通UI拡張](Controls.md)、[アーキテクチャ](Architecture.md) |
| `Controls` | ComboBoxクリア補助、FlyoutColorPicker、DataGridStatusBar | [共通UI拡張](Controls.md) |
| `Themes` | FluentTheme向けクリア付きComboBox／TextBoxの選択式Style | [共通UI拡張](Controls.md) |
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

## テスト責務の分離と検証実績

テストは 4 層モデルで責務を分離します。

| 層 | `libQBAvalonia` の責務 | 利用側アプリの責務 |
|---|---|---|
| 第 1 層（単体・統合） | ライブラリ提供サービス・設定ストア・ローカライズ・UndoRedo 等の契約検証 | アプリ固有モデル、DI 構成、実データ連携、I/O・出力境界の検証 |
| 第 2 層（Headless UI） | ライブラリ提供コントロール・Behavior・ダイアログサービスの単体 Headless 検証 | アプリの `App` 起動、XAML・リソース解決、画面遷移、Binding エラー 0 件の統合検証 |
| 第 3 層（実機 GUI スモーク） | 対象外（利用側アプリ経由で確認） | 各対象 OS 実機での起動、OS 標準ダイアログ、表示・入力・再起動永続化の確認 |
| 第 4 層（外部連携） | 対象外 | 製品固有の外部アプリ・機器・サービスとの連携確認 |

`libQBAvalonia` の 3 OS CI（CI #8 / コミット `223e75f`、Avalonia 12.2.0 構成）では、Windows x64・Linux x64・macOS ARM64 の Debug/Release で各 181/181 PASS（スキップ 0、警告 0）を確認しています。これは第 1・2 層の検証実績であり、Linux・macOS の実画面 GUI や未検証環境での動作を保証しません。現行の Avalonia 12.2.1 構成の CI は未実施です（ローカルの Windows 実行は 186/186 PASS）。利用側アプリでの Headless テスト実装指針と保証範囲の詳細は、[テストガイド](TestingGuide.md)を参照してください。

## 導入・ビルド

NuGetパッケージ`libQBAvalonia`として利用します。導入方法とソースからのビルド・テスト手順は、[README](../README.md)を参照してください。

## 関連文書

- [共通UI拡張](Controls.md)：共通UIのStyle登録、AXAML例と公開契約
- [アーキテクチャ](Architecture.md)：モジュール構成と責務
- [公開型リファレンス](ClassReference.md)：主要な公開型・API
- [Localization](Localization.md)：言語パックとキー解決
- [Settings](Settings.md)：設定ストアの読み書きと異常処理
- [テストガイド](TestingGuide.md)：テスト責務の分離、3 OS CI 検証実績と保証範囲、利用側アプリの Headless テスト指針
- [ProgressServicesガイド](../ProgressServices/README.md)：進捗表示の使用例
