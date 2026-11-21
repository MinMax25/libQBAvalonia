# libQBAvalonia

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE.txt)
[![.NET](https://img.shields.io/badge/.NET-10.0-blueviolet)](https://dotnet.microsoft.com/)
[![Avalonia UI](https://img.shields.io/badge/Avalonia%20UI-12.1.6-purple)](https://avaloniaui.net/)
[![CommunityToolkit.Mvvm](https://img.shields.io/badge/MVVM%20Toolkit-8.4.2-orange)](https://github.com/CommunityToolkit/dotnet)

QBシリーズ向けのC# / Avalonia共通ライブラリです。対象フレームワークは .NET 10 です。QBTemplateとは独立したリポジトリで管理します。

```sh
dotnet restore libQBAvalonia.sln
dotnet build libQBAvalonia.sln -c Debug
dotnet build libQBAvalonia.sln -c Release
dotnet pack libQBAvalonia.csproj -c Release -o ./artifacts
```

現時点のパッケージIDとアセンブリ名はプロジェクト名から既定で `libQBAvalonia`、バージョンは `1.0.0` です。上記のpackはローカル生成のみで、パッケージ公開や認証設定は行いません。配布方法が確定するまでQBTemplateはProjectReferenceを使います。Overlay / Modal Progressの使用方法は [ProgressServices/README.md](ProgressServices/README.md) を参照してください。

ビルド出力、ローカル設定、認証情報や生成パッケージはコミットしないでください。

## ドキュメント

| 文書 | 内容 |
|---|---|
| [docs/Overview.md](docs/Overview.md) | 対象環境、提供機能の一覧、利用アプリとの責務分担 |
| [docs/Architecture.md](docs/Architecture.md) | 全体構成、UIサービス、UndoRedo、表示補助、永続化の位置づけ |
| [docs/ClassReference.md](docs/ClassReference.md) | 主要な公開型・APIのモジュール別リファレンス |

### 機能別ガイド

| 文書 | 内容 |
|---|---|
| [docs/Localization.md](docs/Localization.md) | `LocalizationManager`、キー解決、動的言語切り替え、外部言語パックの検証規則、RESXの形式 |
| [docs/Settings.md](docs/Settings.md) | `ISettingStore<T>` / `TomlSettingStore<T>`、読み込み結果の分類、バックアップ、保存、例外 |
| [ProgressServices/README.md](ProgressServices/README.md) | Overlay / Modal Progressの使用方法 |

利用例は [QBTemplate](https://github.com/MinMax25/QBTemplate) を参照してください。アプリ側の使い方・起動時の扱い・通知は、QBTemplateの `docs/`(Architecture / Navigation / Localization / Settings)にあります。ライブラリは仕組みと異常の分類を担い、保存先の決定、起動の継続・中止の判断、通知の文言はアプリの責務となります。
