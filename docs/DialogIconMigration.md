# ダイアログアイコンの移行ガイド

更新者：Codex
最終更新日時：2026-12-03 13:52

対象はlibQBAvalonia 2.0.0です。正式版は `2.0.0` です。

## 標準ダイアログ

`IDialogService` の `ShowInformationAsync`、`ShowAlertAsync`、`ShowWarningAsync`、`ShowErrorAsync`、`ShowConfirmAsync` は、種類に対応する内蔵アイコンを表示します。既存の呼び出しはそのまま使えます。標準の文言やボタンでカスタムダイアログを始める場合は `GenericDialogOptions.Create(DialogType, message, title)` を使えます。生成した標準アイコンを取得する場合はAvaloniaの初期化後に `Icon` を読み取ってください。

## アプリで形状や色を指定する

```csharp
using Avalonia;
using Avalonia.Media;
using libQBAvalonia.DialogServices;

var options = GenericDialogOptions.Create(DialogType.Information, message);
options.Icon = new EllipseGeometry(new Rect(2, 2, 20, 20));
options.IconColor = Brushes.DodgerBlue;
await dialogs.ShowGenericDialogAsync(options);
```

アプリのリソース辞書から取得した `StreamGeometry` も渡せます。`ThreeButtonDialogOptions` および、ウィンドウを直接組み立てる場合の `GenericDialogViewModel` でも `Icon` と `IconColor` を使います。オプションからViewModelに表示内容を転記するコードは `Icon = options.Icon` とします。

`new GenericDialogOptions()` や `new ThreeButtonDialogOptions()` で直接作った場合、既定ではアイコンを表示しません。標準オプションのアイコンを消す場合は、生成後に `options.Icon = null` を指定します。タイトルの横に空欄は残りません。

## IconKind を使っていた場合

1.x の `MaterialIconKind`、および `2.0.0-preview.4` の `DialogType?` を受け取る `IconKind` は、いずれも `Geometry?` を受け取る `Icon` に移行します。標準の情報・注意・警告・エラー・確認アイコンが必要なら、対応する `DialogType` で標準オプションを生成し、その `Icon` を再利用できます。アプリ固有の形状は、アプリが所有するGeometryを直接渡してください。パッケージの差し替え後は呼び出し元を再ビルドしてください。
