# libQBAvalonia

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/MinMax25/libQBAvalonia/blob/main/LICENSE.txt)
[![.NET](https://img.shields.io/badge/.NET-10.0-blueviolet)](https://dotnet.microsoft.com/)
[![Avalonia UI](https://img.shields.io/badge/Avalonia%20UI-12.2.1-purple)](https://avaloniaui.net/)
[![NuGet](https://img.shields.io/nuget/v/libQBAvalonia)](https://www.nuget.org/packages/libQBAvalonia)
[![CI](https://github.com/MinMax25/libQBAvalonia/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/MinMax25/libQBAvalonia/actions/workflows/ci.yml)

A shared Avalonia desktop application library for the QB series. It provides dialog services, progress reporting, localization, settings management, and undo/redo support for Avalonia desktop applications on .NET 10.

QBシリーズのAvaloniaデスクトップアプリケーションで共用するUI・アプリケーション基盤ライブラリです。アプリ固有の機能から独立した共通サービスや表示補助を提供します。

現在のバージョンは `2.0.0`、Target Frameworkは `net10.0` です。

## 主な機能

- 共通メッセージダイアログ、ファイル／フォルダー選択、3ボタン選択ダイアログ
- DIから解決したViewModelを使うモーダルWindowサービス
- Overlay／Modalの進捗表示とキャンセル
- Undo/Redoの履歴管理とプロパティ変更アクション
- ResourceManagerと外部resx言語パックを統合するローカライズ基盤（`{loc:Loc …}` によるAXAMLからの参照、実行中の言語切り替え）
- TOML形式の汎用設定ストア（破損の検出とバックアップ）
- Avaloniaの表示補助（ComboBoxHelper、開閉通知付きFlyoutColorPicker、DataGridの件数表示と操作Behavior、コンテキストメニューBehavior、値コンバーター）
- DI登録意図を表す属性メタデータ

起動処理、DIコンテナーの構築と属性のスキャン、画面遷移、アプリ固有の設定モデルは含みません。これらは利用側アプリケーションで実装します。

## 動作環境と対応範囲

| 項目 | 内容 |
|---|---|
| Target Framework | `net10.0` |
| UI | Avalonia 12.2.1 |
| 対象 | **デスクトップ向け**（`IClassicDesktopStyleApplicationLifetime` を使うAvaloniaデスクトップアプリ） |
| 対象外 | モバイル、ブラウザ、AOT・トリミング |
| 対応OS | **Windows が主対象**です。Linux・macOS は**実験的・参考対応**で、全環境での正常動作は保証しません |
| 主な依存 | Avalonia 12.2.1、Avalonia.Controls.DataGrid 12.1.2、Avalonia.Controls.ColorPicker 12.2.1、Xaml.Behaviors.Avalonia 12.2.0、CommunityToolkit.Mvvm 8.4.2、Tomlyn 2.11.1 |

## 導入

```sh
dotnet add package libQBAvalonia --version 2.0.0
```

または、プロジェクトファイルに追加します。

```xml
<PackageReference Include="libQBAvalonia" Version="2.0.0" />
```

## 最小の使い方

### ダイアログ

Material.Iconsへの依存を廃止し、独自のGeometryによる標準ダイアログアイコンを内蔵しています。カスタムダイアログでは `Icon` にAvaloniaの `Geometry` を指定し、`IconColor` で色を指定できます。アイコンを表示しない場合は `Icon = null` を指定します。1.xと以前のプレビューからの移行は [ダイアログアイコンの移行ガイド](docs/DialogIconMigration.md) を参照してください。

DIコンテナーへ登録して利用します。

```csharp
using libQBAvalonia.DialogServices;
using Microsoft.Extensions.DependencyInjection;

services.AddSingleton<IDialogService, DialogService>();

// ViewModelなどで利用
bool? answer = await dialog.ShowConfirmAsync("保存しますか？");
if (answer == true)
{
    // 「はい」が選択された
}

// キャンセル、または表示できなかった場合は null
string? path = await dialog.ShowOpenFileDialog("開く", "テキスト (*.txt)|*.txt");
```

ダイアログは、デスクトップ型lifetimeのMainWindowを親として表示します。MainWindowがない場合は、何も表示せず、キャンセル相当の値を返します（例外にはしません）。

### ローカライズ

アプリ起動時に、利用側のResourcesクラスの `ResourceManager` を登録し、外部言語パックのフォルダーを指定します。

```csharp
using libQBAvalonia.Localization;

LocalizationManager.Instance.RegisterResourceManager("MyApp.Resources", MyApp.Resources.ResourceManager);
LocalizationManager.Instance.Initialize(Path.Combine(AppContext.BaseDirectory, "Languages"));
LocalizationManager.Instance.SetCulture("ja-JP");
```

AXAMLからは、`グループ名.キー名` の形式で参照します。

```xml
<Window xmlns:loc="using:libQBAvalonia.Localization">
    <TextBlock Text="{loc:Loc MyApp.Resources.Title_Main}" />
</Window>
```

`LocalizationManager` はスレッド安全ではありません。登録と初期化はアプリ起動時のUIスレッドで行い、`SetCulture` もUIスレッドから呼び出してください。

### 設定ストア

```csharp
using libQBAvalonia.Settings;

public sealed class AppSettings
{
    public string ThemeColor { get; set; } = "Steel";
}

var store = new TomlSettingStore<AppSettings>(Path.Combine(settingsDirectory, "Setting.toml"));

SettingLoadResult<AppSettings> result = store.Load();
// result.Status は Loaded / FileNotFound / Invalid。Invalid の場合は既定値が返り、
// 元のファイルは result.BackupPath にバックアップされます。
AppSettings settings = result.Settings;

store.Save(settings);
```

保存先と、破損時に起動を続けるか止めるかの判断は、利用側アプリの責務です。

## ドキュメント

| 文書 | 内容 |
|---|---|
| [docs/Controls.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Controls.md) | 共通UIのStyle登録、AXAML例と公開契約 |
| [docs/Overview.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Overview.md) | 対象環境、提供機能の一覧、利用アプリとの責務分担 |
| [docs/Architecture.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Architecture.md) | 全体構成、UIサービス、UndoRedo、表示補助、永続化の位置づけ |
| [docs/ClassReference.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/ClassReference.md) | 主要な公開型・APIのリファレンスと、各サービスの契約 |
| [docs/Localization.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Localization.md) | `LocalizationManager`、キー解決、動的言語切り替え、外部言語パックの検証規則、RESXの形式 |
| [docs/Settings.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/Settings.md) | `ISettingStore<T>` / `TomlSettingStore<T>`、読み込み結果の分類、バックアップ、保存、例外 |
| [docs/TestingGuide.md](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/TestingGuide.md) | テスト責務の分離、3 OS CI 検証実績と保証範囲、利用側アプリの Headless テスト指針 |
| [ProgressServices/README.md](https://github.com/MinMax25/libQBAvalonia/blob/main/ProgressServices/README.md) | Overlay／Modal Progressの使用方法 |

## サポート範囲と既知の制約

- デスクトップ向けです。モバイルとブラウザは対象外です。AOT・トリミングには対応していません。
- `LocalizationManager` と `DialogTextProvider` は、アプリ起動時に設定し、以後は変更しない前提です。スレッド安全ではありません。
- `DialogService` は、MainWindowがない場合に例外を投げず、キャンセル相当の値を返します。`WindowService` と `ProgressDialogService` は、ownerが得られない場合に例外を投げます。契約の詳細は [ClassReference](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/ClassReference.md) を参照してください。
- 動作確認の状況：**CI 実績（旧構成）**：CI（GitHub Actions、CI #8 / コミット `223e75f`、Avalonia 12.2.0 構成）では、Windows x64（`windows-2025`）・Linux x64（`ubuntu-24.04`）・macOS ARM64（`macos-15`）のデスクトップ 3 OS で Debug/Release のビルドと単体・Headless テスト（画面表示なし）を実行し、各構成 181/181 PASS（スキップ 0、警告 0）を確認しています。**現行構成（Avalonia 12.2.1）の CI は未実施**で、ローカルの Windows 実行（Debug/Release）では 186/186 PASS（警告 0）です。実画面での動作確認の範囲は、リリースノートに記載します。**Linux の実画面での確認は、本ライブラリを使うテンプレートアプリ（QBTemplate）を Ubuntu 24.04.5 LTS（x86_64、VMware 上、GNOME・Wayland、`ja_JP.UTF-8`）で起動し、基本操作を確認した限定的な範囲だけで、他の環境は未確認です。macOS の実機は未検証です**。CIや単体・Headlessテストの成功は、実画面での動作確認や全環境での動作保証を意味しません。
- テスト責務の境界：ライブラリ自身のテスト（CI #8 時点で 181 件、現行構成のローカル実行で 186 件）は各サービス・コントロール・ローカライズ・設定ストア等の契約を検証します。利用側アプリの起動処理、DI 構成、XAML・リソース解決、実データ連携、および実機 GUI の確認は利用側アプリの責務です。詳細は [TestingGuide](https://github.com/MinMax25/libQBAvalonia/blob/main/docs/TestingGuide.md) を参照してください。

## ソースからのビルド・テスト

.NET 10 SDK以降が必要です。

```sh
dotnet restore libQBAvalonia.sln
dotnet build libQBAvalonia.sln -c Release
dotnet test --solution libQBAvalonia.sln -c Release
```

テストは、xUnit v3とMicrosoft.Testing.Platformを使用します（`global.json` で `dotnet test` のランナーを指定しています）。

## ライセンス

MITライセンスです。詳細は [LICENSE.txt](https://github.com/MinMax25/libQBAvalonia/blob/main/LICENSE.txt) を参照してください。

Copyright (c) 2025 Min Max
