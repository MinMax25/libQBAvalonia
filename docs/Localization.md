# Localization（ローカライズ）

`libQBAvalonia.Localization` の仕様を説明します。アプリでの使い方（キー指定、設定との関係、起動時の通知）は利用側アプリの責務です。概要は [README](../README.md) を参照してください。

## 構成

| 型 | 役割 |
|---|---|
| `LocalizationManager` | シングルトン。内蔵言語・外部言語パック・現在のカルチャを管理し、キーから翻訳文を返す。`INotifyPropertyChanged` を実装 |
| `LocExtension` | AXAMLのマークアップ拡張（`{loc:Loc Key}`）。言語切り替えに追従するBindingを返す |
| `LocalizedString` | キーごとの内部ソースオブジェクト（内部クラス）。切り替えの通知を `Value` へ中継する |
| `LanguagePack`（内部型） | 外部言語パック1つ分の翻訳（グループ名 → キー → 文言） |
| `LanguagePackError` | 無効にしたパックの失敗情報（フォルダ名・パス・原因） |
| `LanguageInfo` | 利用可能な言語（コード・表示名・内蔵か） |
| `ResxReader` / `ResxFormatException`（内部型） | RESXの読み込みと形式エラー |

## キーと解決順

キーは `グループ名.キー名` の完全修飾形式です。最後の `.` で、グループ（通常はResourcesクラスの完全名）とキーに分けます。

`LocalizationManager` のインデクサは次の順に解決します。

1. 現在の外部言語パックに、そのグループとキーがあれば、その訳を返します。
2. グループが登録済みのResourceManagerなら、現在のカルチャでその訳を返します。
3. グループが一致しない場合は、登録済みの各ResourceManagerへキーだけで問い合わせます。
4. 見つからなければ `null` を返します。

翻訳済みの文言からキーを探す逆引きは行いません。同じ文言を持つ別キーは、互いに取り違えられません。

`Require<T>(...)` は同じ順序で解決し、見つからなければ `KeyNotFoundException` を投げます。キーは `Require(() => Resources.Xxx)`（プロパティ式）または `Require<Resources>("Xxx")` で指定します。

`LocExtension` はキー文字列を受け取り、`LocalizedString` のBindingを返します。キーを解決できない場合は、読み込み済みアセンブリのResourcesクラスから探し、それでも見つからなければキー名を表示します。表示するのは、グループ付きのキー（`グループ名.キー名`）では最後の区切り以降のキー部分、グループのないキーではキー文字列そのものです。キーが空（`null`を含む）の場合は空文字列を返します。

## 初期化とスレッドの前提

`LocalizationManager`はスレッド安全ではありません。アプリ起動時に、UIスレッド上で`RegisterResourceManager`と`Initialize`を済ませ、以後は登録を変更しない前提です。`SetCulture`もUIスレッドで呼びます。`PropertyChanged`は呼び出したスレッドで発火します。

## 動的言語切り替え

`SetCulture(cultureCode)` が、有効な外部言語パックを選び、現在のカルチャを更新して `PropertyChanged`（`Item[]`）を通知します。`LocalizedString` が通知を受けて `Value` を再評価するため、Bindingしている全要素が再起動なしで切り替わります。

- 外部言語パックのコードなら、そのパックを有効にします。それ以外は内蔵リソースを使います。
- カルチャコードが不正な場合は、現在のUIカルチャにフォールバックします。
- `SetCulture` はスレッドのカルチャやアプリ側のResourcesクラスのカルチャを変更しません。それらはアプリ側の責務です。

## ライブラリが表示する固定文言

ライブラリは翻訳リソースを持たず、英語の既定値と、アプリが置き換える手段を提供します。

| 対象 | 置き換える手段 |
|---|---|
| 共通ダイアログのボタンと既定タイトル、TextBoxのクリアボタン | `DialogTextProvider` |
| `FlyoutColorPicker` のアクセシビリティ名 | `AutomationProperties.Name` |
| `DataGridStatusBar` の見出し | `RowsLabel`、`SelectedLabel` |
| ComboBoxのクリアボタン | `ComboBoxHelper.ClearButtonText` |
| 進捗表示のタイトルと取消ボタン | `ProgressOptions` の `Title`、`CancelButtonText` |

## 外部言語パック

`Initialize(languagesFolderPath)` が、指定フォルダ直下のサブフォルダを走査してパックを検証・登録します。フォルダ名がカルチャコードになります。フォルダは名前順に処理します。

検証規則：

- フォルダ名は、実在する定義済みカルチャである必要があります。条件を満たさないフォルダは無効にします。カスタムカルチャは作成しません。
- 内蔵言語のコード（`en-US`、`ja-JP`。大文字小文字を区別しない）は、内蔵の翻訳を守るため登録しません。
- フォルダ内の `*.resx` をすべて検証して読み込みます。1つでも不正または読み取り不能なら、パック全体を無効にし、一部だけを読み込んだ状態は返しません。
- `*.resx` が1つもないフォルダは、成功扱いで警告なしに無視します。
- `*.resx` はあるが翻訳データが全体で0件のパックは、無効にします。翻訳データが0件のRESXがあっても、ほかのRESXに翻訳データがあればパックは有効です。
- 翻訳が足りないキーは、内蔵リソースの訳で補われます。
- 言語フォルダを列挙できない（アクセス拒否・I/Oエラー）場合は、その失敗を記録し、内蔵言語だけで継続します。
- ファイルは読み取りのみです。書き込み・移動・削除はしません。

無効にしたパックは `LanguagePackErrors` に記録され、`AvailableLanguages` には含まれません。`Initialize` を再度呼ぶと、前回の失敗は消えます。例外で起動を止めることはありません。通知の文言と表示は、呼び出し側（アプリ）が `LanguagePackErrors` から組み立てます。

### RESXの形式

内部の`ResxReader.Load` が扱える形式は次のとおりです。

- ルート要素が `root`（名前空間なし）である必要があります。
- `data` 要素が `name` 属性と `value` 要素を持つ文字列リソースである必要があります。
- `type` / `mimetype` 属性を持つ `data`（埋め込みオブジェクト）、`name` の重複、DTDは拒否します。

XMLの構文エラーや上記の違反は `ResxFormatException`、ファイルへアクセスできない場合は `IOException` / `UnauthorizedAccessException` がそのまま伝わります。翻訳文の内容やキーの網羅性は検証しません。
