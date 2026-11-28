# libQBAvalonia アーキテクチャ

更新者：Antigravity
最終更新日時：2026-11-28 12:46

## 全体構成

libQBAvaloniaはAvaloniaデスクトップアプリケーションに組み込む共通ライブラリです。モバイル・ブラウザ向けの対応は含みません。起動処理、DIスキャン、ナビゲーション、設定ファイルの保存先は利用側が決定します。

```mermaid
flowchart TB
    App[利用側 Avalonia アプリ]
    Attributes[DI 属性・PageCacheMode]
    UI[Dialog / Window / Progress]
    Helpers[Behavior / Converter / UndoRedo]
    Loc[Localization]
    Store[Settings]
    Avalonia[Avalonia UI]
    Files[RESX / TOML / File System]
    App --> Attributes
    App --> UI
    App --> Helpers
    App --> Loc
    App --> Store
    UI --> Avalonia
    Helpers --> Avalonia
    Loc --> Files
    Store --> Files
```

## モジュール

```text
libQBAvalonia/
  Attributes/       DI属性・PageCacheMode
  Behaviors/        AvaloniaのBehavior
  Controls/         添付プロパティと共通コントロール
  Themes/           選択して読み込むFluent向けStyle
  DialogServices/   共通ダイアログ、ファイル選択
  Enums/            共通Enum
  Localization/     ローカライズ、RESX検証
  ProgressServices/ Overlay / Modal進捗表示
  Settings/         設定ストアとTOML実装
  UndoRedo/         操作履歴
  ValueConverters/  Binding用Converter
  WindowServices/   モーダルウィンドウ
```

## DI属性とページ管理の境界

`DIPage<TView>`、`DIUserControl<TView>`、`DIWindow<...>`、`DISingleton<...>`は登録意図を表すメタデータです。`DIPage`の`CacheMode`は`Disabled`が既定です。ライブラリはアプリ固有のナビゲーション実装を含みません。属性のスキャン、DIスコープとVisual Treeのキャッシュの管理は、利用側アプリが実装します。

## UIサービス

### DialogServices

`IDialogService`がファイル/フォルダ選択と共通メッセージダイアログをまとめます。ownerは常にデスクトップ型lifetimeのMainWindowで、表示できない場合の扱いは[公開型リファレンス](ClassReference.md)の契約に従います。`DialogTextProvider`は表示文言の差し込み口、`GenericDialogOptions`は共通ダイアログの表示内容を保持します。アプリ側で表示文言やDI登録を構成します。

### WindowServices

`WindowService`はViewModelを`IServiceProvider`から解決し、`TWindow`を生成してオーナー付きのモーダルウィンドウとして表示します。Callback版は`IParameterReceiver`、`IResultProvider<TResult>`を使います。WindowとViewModelの生成方式を混同しないようにしてください。

### ProgressServices

`IProgressDialogService.RunAsync`はOverlay / Modalの2方式です。Overlayは表示中のオーナーWindowに`ProgressOverlayHost`を配置する必要があり、Modalは所有ウィンドウとして表示します。処理はスレッドプールで実行され、キャンセルは協調的です。ウィンドウ閉鎖によるキャンセルも操作自体の終了を保証しません。詳細と使用例は[ProgressServices/README.md](../ProgressServices/README.md)を参照してください。

## UndoRedoと表示補助

`UndoManager`はUndo/Redoの2スタックと`IUndoableAction`を管理し、`CanUndo` / `CanRedo`を変更通知します。`PropertyChangeAction<T>`と`CompoundUndoableAction`を利用できます。永続化や履歴件数の上限はこの公開契約に含まれません。アクションが例外を投げた場合の契約は[公開型リファレンス](ClassReference.md)を参照してください。

`ContextMenuBehavior`はコンテキストメニュー要求を制御するBehaviorです。`ValueConverters`にはテーマ選択、真偽値反転、加算、文字列trimのコンバーターがあります。WPF向け`libQB`のBehavior群とは実装・対応範囲が異なります。

ComboBoxHelperはFluentの非編集ComboBoxへクリア操作を追加します。FlyoutColorPickerはライブ色編集と開閉を通知します。DataGridExtendBehaviorは選択・編集・ソート操作を提供します。導入と契約は[共通UI拡張](Controls.md)を参照してください。

## LocalizationとSettings

`LocalizationManager`は言語パックと登録済みResourceManagerを解決します。パックごとの検証失敗は`LanguagePackErrors`へ記録し、通知は利用側で作ります。[Localization](Localization.md)に形式とエラー規則を記載しています。

`TomlSettingStore<T>`は指定されたパスを読み書きし、破損内容とI/O失敗を区別します。バックアップ失敗や保存失敗は例外で通知します。起動継続の判断と画面通知は利用側の責務です。[Settings](Settings.md)を参照してください。

## テスト境界とライブラリ設計

`libQBAvalonia` 本体には、テスト用 Fake 実装や `Avalonia.Headless` への依存を含めません。本番配布パッケージの依存を最小限に保ち、テスト基盤の選定を利用側へ委ねるためです。

`IDialogService`、`IWindowService`、`IProgressDialogService`、`ISettingStore<T>`、`IUndoManager` などの主要サービスはインターフェースで抽象化しており、利用側アプリのテストプロジェクトから DI 経由で Fake 実装へ差し替えられます。テスト 4 層モデルにおける責務分離、3 OS CI 検証実績と保証範囲、および利用側アプリでの Headless テスト実装指針は[テストガイド](TestingGuide.md)を参照してください。

## 関連文書

- [概要](Overview.md)
- [公開型リファレンス](ClassReference.md)
- [Localization](Localization.md)
- [Settings](Settings.md)
- [テストガイド](TestingGuide.md)
