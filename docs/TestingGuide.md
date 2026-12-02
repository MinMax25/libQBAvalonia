# libQBAvalonia テストガイド

更新者：ClaudeC
最終更新日時：2026-12-02 16:42

本ガイドでは、`libQBAvalonia` 自身のテストと利用側アプリケーションのテストの責務分離、3 OS CI の検証実績と保証範囲、および利用側アプリで Avalonia Headless テストを実装する際の指針をまとめます。

## 1. テスト 4 層モデルと責務分離

`libQBAvalonia` はアプリの起動処理や Composition Root を所有しないため、ライブラリ単体のテストと利用側アプリの統合テストを明確に分離します。

| 層 | 検証内容 | `libQBAvalonia` 自身のテスト | 利用側アプリのテスト |
|---|---|---|---|
| **第 1 層（単体・統合テスト）** | データモデル、ファイル I/O、パス境界、異常系、Undo/Redo、設定永続化、ローカライズ解決 | `TomlSettingStore<T>`、`LocalizationManager`、`UndoManager` 等の契約と異常系を検証 | アプリ固有モデル、DI 登録、設定モデル、実データ入出力・境界条件を検証 |
| **第 2 層（Headless UI テスト）** | 実コントロールを介した Binding、コマンド可否、状態遷移、ダイアログ入出力、Binding エラー 0 件監視 | 提供コントロール、Behavior、`DialogService`、`WindowService`、`ProgressDialogService` の単体挙動を検証 | アプリの `App` 初期化、XAML・Style・リソース解決、画面遷移、View/ViewModel 連携を統合検証 |
| **第 3 層（実機 GUI スモーク）** | ウィンドウ起動・終了、OS 標準ダイアログ、物理 D&D、単一インスタンス前面化、外部起動、再起動永続化、DPI・フォント・IME | 対象外（利用側アプリ経由で確認） | 対象 OS 実機で最小 GUI スモークを実施 |
| **第 4 層（外部連携テスト）** | 外部アプリ、実ハードウェア機器、外部サービス | 対象外 | 製品要件に応じて実施 |

## 2. 3 OS CI の検証実績と保証範囲

### 2.1 検証実績（CI #8）

`libQBAvalonia` の GitHub Actions CI（CI #8 / コミット `223e75f`、`push` トリガー、.NET SDK `10.0.404`）では、以下のデスクトップ 3 OS × 2 構成でビルドおよび単体・Headless テストを実施し、全構成で合格を確認しています。

| ランナー | OS / CPU | 構成 | 結果 | 警告 |
|---|---|---|---|---|
| `windows-2025` | Windows x64 | Debug / Release | 各 181/181 PASS（失敗 0、スキップ 0） | 0 |
| `ubuntu-24.04` | Linux x64 | Debug / Release | 各 181/181 PASS（失敗 0、スキップ 0） | 0 |
| `macos-15` | macOS ARM64 | Debug / Release | 各 181/181 PASS（失敗 0、スキップ 0） | 0 |

### 2.2 保証範囲と限界

- 上記 CI #8 の実績は、**第 1 層および第 2 層（画面表示なしのビルド・単体・Headless テスト）** の確認結果です。
- **CI では Linux および macOS の実画面デスクトップ動作を確認していません**（実画面の確認範囲はリリースノートに記載します）。Linux については、テンプレートアプリ（QBTemplate）による Ubuntu 24.04.5 LTS での限定的な確認があります（[README](../README.md) を参照）。macOS の実機は未検証です。
- CI や Headless テストの合格は、第 3 層（実機 GUI 動作）、第 4 層（外部連携）、未検証の CPU アーキテクチャ、全 Linux ディストリビューション、および各表示サーバ（X11 / Wayland 等）での動作を保証しません。

## 3. ライブラリ本体に Fake・Headless 依存を含めない設計理由

`libQBAvalonia` 本体（`libQBAvalonia.csproj`）には、テスト支援用の Fake クラスや `Avalonia.Headless` パッケージへの依存を含めていません。

- **本番パッケージの責務限定**：利用側アプリの本番配布物にテスト専用フレームワークやテスト用モックが混入するのを防ぎます。
- **DI 抽象化による差し替え**：`IDialogService`、`IWindowService`、`IProgressDialogService`、`ISettingStore<T>`、`IUndoManager` 等をインターフェースとして公開しているため、利用側アプリのテストプロジェクトで必要な Fake だけを簡潔に実装・注入できます。
- **テスト基盤の独立性**：利用側アプリが選択するテストフレームワークや DI コンテナー構成にライブラリ本体を結合させません。

## 4. 利用側アプリでの Headless テスト実装指針

### 4.1 `HeadlessUnitTestSession` の共有

Avalonia の Headless セッションはテストプロジェクト内で共有し、UI スレッド上でコントロール生成・操作をディスパッチします。

```csharp
using Avalonia.Headless;

internal static class HeadlessTestSession
{
    public static readonly Lazy<HeadlessUnitTestSession> Instance =
        new(() => HeadlessUnitTestSession.StartNew(typeof(TestApp)));
}
```

### 4.2 `IDialogService` のテスト側 Fake 差し替え

OS 標準ファイルダイアログやメッセージダイアログに依存する ViewModel テストでは、利用側テストプロジェクト内に `IDialogService` の Fake 実装を用意し、DI またはコンストラクタ経由で差し替えます。

```csharp
using libQBAvalonia.DialogServices;

internal sealed class FakeDialogService : IDialogService
{
    public bool? ConfirmResult { get; set; } = true;
    public List<string> ShownMessages { get; } = [];

    public Task<bool?> ShowConfirmAsync(string message, string? title = null)
    {
        ShownMessages.Add(message);
        return Task.FromResult(ConfirmResult);
    }

    // 他の IDialogService メンバーもテスト用途に応じて応答・記録を実装する
}
```

### 4.3 `LogArea.Binding` 監視による Binding エラー 0 件検証

Headless UI テストでは、単に View を生成するだけでなく、実コントロールを操作した際に Avalonia の Binding エラーが発生しないことを `Logger.Sink` で監視します。

```csharp
using Avalonia.Logging;

internal sealed class BindingLogCaptureSink : ILogSink
{
    public List<string> BindingErrors { get; } = [];

    public bool IsEnabled(LogEventLevel level, string area) =>
        area == LogArea.Binding && level >= LogEventLevel.Warning;

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
    {
        if (IsEnabled(level, area))
        {
            BindingErrors.Add(messageTemplate);
        }
    }

    public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
    {
        if (IsEnabled(level, area))
        {
            BindingErrors.Add(string.Format(messageTemplate, propertyValues));
        }
    }
}
```

テストの実行前後で `Logger.Sink` を差し替え・復元し、操作完了後に `BindingErrors` が空であることをアサートします。

### 4.4 OS 差異に関するテスト上の注意

- `TomlSettingStore<T>` 等の保存失敗テストでは、Windows 固有のファイルロック挙動（共有禁止オープンによる書込失敗）を Linux や macOS へそのまま持ち込まないでください。
- Unix 系 OS でディレクトリ権限変更などを用いて書込失敗を再現する場合は、`finally` ブロックで必ず権限を復元し、root 権限環境では権限による失敗が再現しない制約を考慮してください。

## 5. 関連文書

- [README](../README.md)
- [概要](Overview.md)
- [アーキテクチャ](Architecture.md)
- [公開型リファレンス](ClassReference.md)
