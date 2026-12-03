# libQBAvalonia 主要公開型リファレンス

更新者：Codex
最終更新日時：2026-12-03 12:00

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
| `ShowThreeButtonDialogAsync(options)` | 3ボタン選択、結果は`ThreeButtonDialogResult`（既定インターフェースメソッド、後述） |
| `ShowInformationAsync` / `ShowAlertAsync` / `ShowErrorAsync` | 情報・注意・エラー通知 |
| `ShowWarningAsync` / `ShowConfirmAsync` | 警告・確認。結果は`bool?` |

`DialogService`（sealed）が実装しています。`GenericDialogOptions`はタイトル、本文、アイコン、ボタン表示などを保持し、`Create(DialogType, message, title)`で内蔵アイコンを持つオプションを生成できます。`Icon`（`Geometry?`）で形状を置換し、`null`で省略できます。`IconColor`（`IBrush`）は前景色です。詳細は[移行ガイド](DialogIconMigration.md)を参照してください。`DialogTextProvider`は表示用テキストの供給元です。

### DialogServicesの契約

- **対象環境**：デスクトップ専用です。ownerは`Application.Current`が`IClassicDesktopStyleApplicationLifetime`のときのMainWindowで、引数では指定できません。
- **表示できない場合**：MainWindowがないときは、何も表示せず、例外も投げません。ファイル・フォルダ選択は`null`、`ShowGenericDialogAsync`／`ShowWarningAsync`／`ShowConfirmAsync`は`null`、`ShowThreeButtonDialogAsync`は`Third`（取消相当）、情報・注意・エラーは何もせず完了します。確認ダイアログでは、表示できないことが「実行しない」側に倒れます。ユーザーのキャンセルと表示不能は、`bool?`では`false`と`null`で、ファイル選択と3ボタンでは区別できません。
- **ファイル・フォルダ選択**：戻り値は`Task<string?>`です。`null`はユーザーがキャンセルした、または表示できなかったことを表します。空文字は返しません。`title`、`filter`、`path`、`suggestedFileName`は`null`を許容します。
- **タイトル**：`title`が`null`（省略）のときは、種別ごとの既定タイトル（`DialogTextProvider`）を使います。
- **閉じる操作とEsc**：OKボタンだけの種別（情報・注意・エラー）は`true`、選択を求める種別（`ShowWarningAsync`、`ShowConfirmAsync`）は`false`として完了します。`ShowWarningAsync`は、OKが`true`、取消・Esc・ウィンドウを閉じるが`false`、表示不能が`null`です。`ShowGenericDialogAsync`で閉じた場合は`false`です。3ボタンでは、Escまたはウィンドウを閉じると`Third`です。
- **`ShowThreeButtonDialogAsync`（既定インターフェースメソッド）**：`IDialogService`の既定実装は`NotSupportedException`を投げます。3ボタンに対応する実装（`DialogService`）だけがオーバーライドします。独自実装でこのメソッドを使う場合は、実装側で対応してください。
- **`DialogTextProvider`**：アプリ起動時に1回設定します。各プロパティは`Func<string>`で、ダイアログを生成するたびに呼び出されます（言語切替に追従できます）。`null`は設定しないでください（検証はしません）。スレッド安全ではなく、設定は起動時のUIスレッドで行います。
- **パス一覧**：`GenericDialogOptions.PathItems`に`DialogPathItem(Label, Path)`を渡すと、本文の下に見出しとパスを一覧表示します。パスは1行で表示し、収まらない場合は途中を省略します（`PathSegmentEllipsis`）。ツールチップで全体を確認できます。`Label`は表示言語に合わせた文言を呼び出し側が渡します。既定は空で、本文だけを表示します。ダイアログの幅は変わりません。
- **`GenericDialogViewModel`**：アプリが共通ダイアログを直接生成する場合に使います。`CompletionSource`はダイアログの完了結果（`bool?`）を表します。列番号・既定ボタンなど、レイアウト用のプロパティは安定した契約ではありません。

## WindowServices（`libQBAvalonia.WindowServices`）

| API・型 | 用途 |
|---|---|
| `IWindowService.ShowWindowAsync<TWindow,TViewModel>(parameter, owner)` | モーダル表示 |
| `IWindowService.ShowWindowWithCallbackAsync<TWindow,TViewModel,TResult>(parameter, owner, resultCallback)` | 結果コールバック付き表示 |
| `IWindowService.CloseWindow(window)` | ウィンドウを閉じる |
| `IParameterReceiver` | 入力パラメータ受領 |
| `IResultProvider<TResult>` | 結果の提供 |
| `IWindowClosingAware` | 閉じる際の判断に利用できる契約 |

`TWindow`は`Window, new()`、`TViewModel`は`class`を要求します。`WindowService`はViewModelをDIから取得し、Windowは生成します。`IWindowClosingAware`を呼び出すかどうかは利用側Windowの責務です。ライブラリ自身は呼び出しません。閉じる前に確認が必要なWindowが、この契約を実装して利用します。

### WindowServicesの契約

- **対象環境とowner**：デスクトップ専用です。`owner`を省略（`null`）した場合は、デスクトップ型lifetimeのMainWindowを使います。`owner`もMainWindowもない場合は`InvalidOperationException`を投げます（呼び出し側の誤りとして扱い、`DialogService`のように黙って取消にはしません）。ViewModelを解決できない場合も`InvalidOperationException`で、ウィンドウは表示しません。
- **null許容引数**：`parameter`、`owner`、`resultCallback`は`null`を許容し、`null`は「指定なし」を意味します。
- **`IParameterReceiver`**：`ReceiveParameter(object? parameter)`は、ViewModelが実装していれば、`parameter`が`null`でも必ず1回呼ばれます。型の判定は受け取る側で行います。
- **結果コールバック**：`Action<TResult?>?`です。ウィンドウが閉じた後に1回呼ばれます。`IResultProvider<TResult>`を実装するViewModelでは`GetResult()`の値、実装しないViewModelでは`default`が渡ります。参照型の`TResult`では`null`（結果なし、またはキャンセル）があり得ます。値型の`TResult`では`default`（例：`0`）が渡り、提供された値と区別できません。区別が必要な場合は、`TResult`を`Nullable<T>`や専用の型にしてください。
- **`IResultProvider<TResult>`**：`TResult? GetResult()`です。`null`（参照型）または`default`（値型）を返してよい契約です。

## ProgressServices（`libQBAvalonia.ProgressServices`）

| API・型 | 用途 |
|---|---|
| `IProgressDialogService.RunAsync(owner, options, operation, cancellationToken)` | 進捗付きの非同期操作 |
| `ProgressOptions` | Overlay / Modal、メッセージ、キャンセル可否など |
| `ProgressPresentation` | `Overlay` / `Modal` |
| `ProgressUpdate` | 進捗率とメッセージ |
| `ProgressOverlayHost` | Overlay表示のホスト |

`operation`は`Func<IProgress<ProgressUpdate>,CancellationToken,Task>`型です。表示オーナーが必要で、同じオーナーの同時実行はできません。`owner`が`null`なら`ArgumentNullException`、表示されていない`owner`や、Overlayで`ProgressOverlayHost`がない場合は`InvalidOperationException`です（`DialogService`と異なり、`owner`は引数で明示します）。進捗の状態を保持する内部型（`ProgressState`、`ProgressView`、`ProgressSpinner`）は公開しません。UI操作にはUIスレッドへの切替が必要です。[進捗表示の実例](../ProgressServices/README.md)を参照してください。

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

`UndoManager`（sealed）は`INotifyPropertyChanged`に対応します。履歴の永続化は別途利用側で扱います。

### UndoManagerの例外時の契約

- アクションの`Undo`／`Redo`が投げた例外は、呼び出し元へ伝播します。
- 失敗した`Undo`／`Redo`では、履歴は移動しません（失敗したアクションは元のスタックに残り、再試行できます）。
- `IsExecutingUndoRedo`は元の値（`false`）に戻ります。
- 操作対象のデータについては、原子性もロールバックも保証しません。`CompoundUndoableAction`の途中で例外が起きた場合、それまでの操作は適用されたままで、データが部分的に変更された状態になり得ます。復旧は呼び出し側の責務です。
- 履歴の状態と操作対象データの状態は別です。履歴が移動しなかったことは、データが変更されていないことを意味しません。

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
| `LanguagePackError` | 無効にしたパックの失敗情報（`LanguagePackErrors` の要素） |

`LanguagePack`、`ResxReader`、`ResxFormatException`は内部型で、公開APIではありません。`TryGetOverride`は公開されています。

翻訳の逆引きは行いません。詳細なキー解決、形式検証、カルチャの扱いは[Localization](Localization.md)を参照してください。

## Settings（`libQBAvalonia.Settings`）

| API・型 | 用途 |
|---|---|
| `ISettingStore<T>.Load / Save` | 汎用設定ストアの契約 |
| `TomlSettingStore<T>` | TOMLファイルの読み書き |
| `SettingLoadResult<T>` / `SettingLoadStatus` | 読み込み結果の分類 |
| `SettingReadException` / `SettingBackupException` / `SettingSaveException` | I/O・退避・保存の失敗 |

設定のデータ破損と読み取り不能は区別します。詳細は[Settings](Settings.md)を参照してください。

## 共通UI

| 型 | 契約 |
| --- | --- |
| `libQBAvalonia.Controls.ComboBoxHelper` | 添付プロパティで標準ComboBoxにクリアを追加 |
| `libQBAvalonia.Controls.FlyoutColorPicker` | 色のTwoWay BindingとFlyoutの開閉イベント |
| `libQBAvalonia.Behaviors.DataGridExtendBehavior` | 行数・選択数・フィルター状態の通知、選択連携、編集確定、Delete、ソート解除 |
| `libQBAvalonia.Controls.DataGridStatusBar` | DataGrid下部の行数・選択数表示とラベルのローカライズ |

グループ開閉時の行選択挙動はAvalonia標準に従い、`libQBAvalonia` では選択維持を保証しません。`CountsOnly="True"` 時は選択管理に介入しません。公開プロパティとAXAML使用例は[共通UI拡張](Controls.md)を参照してください。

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
