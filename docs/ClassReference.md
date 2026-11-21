# libQBAvalonia 主要公開型リファレンス

現行`libQBAvalonia`ソースの主要な公開型・利用上の契約を、モジュール別に示します。完全なAPI一覧ではありません。使い方は[概要](Overview.md)、設計上の関係は[アーキテクチャ](Architecture.md)を参照してください。

## DI属性（`libQBAvalonia.Attributes`）

| 型 | 用途 |
|---|---|
| `DIAttribute` | 登録対象の型メタデータを持つ基底属性 |
| `DIPageAttribute<T>` | ナビゲーション対象Viewの指定。`CacheMode`を保持 |
| `PageCacheMode` | `Disabled`（既定） / `Enabled` |
| `DIUserControlAttribute<T>` | 通常のUserControlのDI登録意図 |
| `DIWindowAttribute<TWindow>` / `DIWindowAttribute<TInterface,TWindow>` | ウィンドウのDI登録意図 |
| `DISingletonAttribute` / `DISingletonAttribute<T>` | SingletonのDI登録意図 |

属性は登録ロジックそのものではありません。利用側がスキャン・登録します。

## DialogServices（`libQBAvalonia.DialogServices`）

### `IDialogService`

| API | 用途 |
|---|---|
| `ShowOpenFileDialog(title, filter, path)` | ファイル選択 |
| `ShowSaveFileDialog(title, filter, path, suggestedFileName)` | 保存先選択 |
| `ShowSelectFolderDialog(title, path)` | フォルダ選択 |
| `ShowGenericDialogAsync(options)` | 汎用ダイアログ、結果は`bool?` |
| `ShowInformationAsync` / `ShowAlertAsync` / `ShowErrorAsync` | 情報・注意・エラー通知 |
| `ShowWarningAsync` / `ShowConfirmAsync` | 警告・確認。結果は`bool?` |

`DialogService`が実装しています。`GenericDialogOptions`はタイトル、本文、アイコン、ボタン表示などを保持し、`Create(DialogType, message, title)`で生成できます。`DialogTextProvider`は表示用テキストの供給元です。

## WindowServices（`libQBAvalonia.WindowServices`）

| API・型 | 用途 |
|---|---|
| `IWindowService.ShowWindowAsync<TWindow,TViewModel>(parameter, owner)` | モーダル表示 |
| `IWindowService.ShowWindowWithCallbackAsync<TWindow,TViewModel,TResult>(parameter, owner, resultCallback)` | 結果コールバック付き表示 |
| `IWindowService.CloseWindow(window)` | ウィンドウを閉じる |
| `IParameterReceiver` | 入力パラメータ受領 |
| `IResultProvider<TResult>` | 結果の提供 |
| `IWindowClosingAware` | 閉じる際の判断に利用できる契約 |

`TWindow`は`Window, new()`、`TViewModel`は`class`を要求します。`WindowService`はViewModelをDIから取得し、Windowは生成します。`IWindowClosingAware`を呼び出すかどうかは利用側Windowの責務です。

## ProgressServices（`libQBAvalonia.ProgressServices`）

| API・型 | 用途 |
|---|---|
| `IProgressDialogService.RunAsync(owner, options, operation, cancellationToken)` | 進捗付きの非同期操作 |
| `ProgressOptions` | Overlay / Modal、メッセージ、キャンセル可否など |
| `ProgressPresentation` | `Overlay` / `Modal` |
| `ProgressUpdate` | 進捗率とメッセージ |
| `ProgressOverlayHost` | Overlay表示のホスト |

`operation`は`Func<IProgress<ProgressUpdate>,CancellationToken,Task>`型です。表示オーナーが必要で、同じオーナーの同時実行はできません。UI操作にはUIスレッドへの切替が必要です。[進捗表示の実例](../ProgressServices/README.md)を参照してください。

## UndoRedo（`libQBAvalonia.UndoRedo`）

| API・型 | 用途 |
|---|---|
| `IUndoManager.CanUndo` / `CanRedo` | 実行可否 |
| `IUndoManager.IsExecutingUndoRedo` | 履歴実行中の判定 |
| `PushAction(action)` | アクションを履歴へ追加 |
| `RegisterPropertyChange<T>(expr, oldValue, newValue)` | プロパティ変更を履歴へ登録 |
| `Undo()` / `Redo()` / `Clear()` | 操作履歴を制御 |
| `IUndoableAction` | Undo/Redoできるアクション |
| `PropertyChangeAction<T>` / `CompoundUndoableAction` | 単一プロパティ変更 / 複合アクション |

`UndoManager`は`INotifyPropertyChanged`に対応します。履歴の永続化は別途利用側で扱います。

## Localization（`libQBAvalonia.Localization`）

| API・型 | 用途 |
|---|---|
| `LocalizationManager.Instance` | シングルトン |
| `AvailableLanguages` | 内蔵・検証済み外部言語の一覧 |
| `LanguagePackErrors` | 読み込めなかったパックと原因 |
| `RegisterResourceManager(group, manager)` | リソース登録 |
| `Initialize(languagesFolderPath)` | 外部パック検証・登録 |
| `SetCulture(cultureCode)` | 使用言語の切替 |
| `TryGetOverride(fullKey, out value)` | 外部パックの値だけを検索 |
| `Require<T>(...)` / `Require<TResource>(key)` | 必須キーの取得 |
| `LocExtension` | AXAMLからのBinding |
| `ResxReader` / `ResxFormatException` | RESX読み込みと形式エラー |

翻訳の逆引きは廃止済みです。詳細なキー解決、形式検証、カルチャの扱いは[Localization](Localization.md)を参照してください。

## Settings（`libQBAvalonia.Settings`）

| API・型 | 用途 |
|---|---|
| `ISettingStore<T>.Load / Save` | 汎用設定ストアの契約 |
| `TomlSettingStore<T>` | TOMLファイルの読み書き |
| `SettingLoadResult<T>` / `SettingLoadStatus` | 読み込み結果の分類 |
| `SettingReadException` / `SettingBackupException` / `SettingSaveException` | I/O・退避・保存の失敗 |

設定のデータ破損と読み取り不能は区別します。詳細は[Settings](Settings.md)を参照してください。

## Behavior・Converter・Enum

| 型・フォルダ | 用途 |
|---|---|
| `ContextMenuBehavior` | `IsContextMenuEnabled`でコンテキストメニュー要求を制御 |
| `BaseThemeConverter` | Light/Darkテーマの値変換 |
| `InverseBoolConverter` | 真偽値反転 |
| `IncrementConverter` | 数値への加算 |
| `TrimConverter` | 文字列のtrim |
| `BaseTheme` | 共通のLight/Dark列挙型 |

これらはAvalonia向けの実装です。WPF用libQBの全機能が移植されていることを意味しません。
