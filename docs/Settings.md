# Settings（設定ストア）

`libQBAvalonia.Settings` の仕様を説明します。保存先や設定項目の決定、異常時に起動を継続するか中止するかの判断、通知は、利用するアプリの責務であり、QBTemplateの [Settings](https://github.com/MinMax25/QBTemplate/blob/main/docs/Settings.md) に説明があります。概要は [README](../README.md) を参照してください。

## 構成

| 型 | 役割 |
|---|---|
| `ISettingStore<T>` | 設定の読み込み（`Load`）と保存（`Save`）のインターフェース。`T` は `class, new()` |
| `TomlSettingStore<T>` | 指定したパスのTOMLファイルへ読み書きする実装（Tomlynを使用） |
| `SettingLoadResult<T>` / `SettingLoadStatus` | 読み込み結果とその分類 |
| `SettingStoreException` と派生 | 入出力の失敗を表す例外 |

保存先はライブラリでは決めず、`TomlSettingStore<T>` のコンストラクタで呼び出し側が指定します。通常インストールとポータブルの両方で使えるようにするためです。

## 読み込み

`Load()` は、結果の分類で返すものと、例外で伝えるものを分けます。

| 状況 | 結果 |
|---|---|
| ファイルが存在しない | `FileNotFound`。既定値（`new T()`）を返す |
| 正常に読み込めた | `Loaded`。ファイルの内容を返す |
| 内容が不正 | `Invalid`。既定値を返し、`BackupPath`（原本の退避先）と `InvalidReason`（パーサーのメッセージ）を設定する |
| 存在するが読み取れない（アクセス拒否・I/Oエラー） | `SettingReadException`。原本は移動・削除・上書きしない |
| 内容が不正で、バックアップに失敗した | `SettingBackupException`。既定値は返さない |

「内容が不正」とするのは、設定の内容に起因する失敗だけです。

- TOMLの構文エラー、型の不一致、コンバーターが投げた例外（未定義のenum値など）（Tomlynの `TomlException`）
- 不正なUTF-8（BOM付きUTF-8は先頭のBOMを除いて読む）
- 設定テーブルが得られない場合

それ以外の例外（プログラムの不具合など）は、設定の破損として扱わず、バックアップも既定値での継続もせず、そのまま呼び出し側へ伝えます。

## バックアップ

内容が不正な場合は、原本のバイト列をそのまま同じフォルダへバックアップします。

- ファイル名：`{設定ファイル名}.{yyyyMMdd-HHmmss}.bak`（ローカル時刻）です。
- `FileMode.CreateNew` で作成し、同名のファイルがあれば `-2`、`-3` ... と連番を付けて再試行する（最大100回です）。既存のバックアップは上書きしません。
- 作成に失敗（アクセス拒否・I/Oエラー、または空き名なし）した場合は `SettingBackupException` を投げます。

## 保存

`Save(settings)` は、一時ファイル（`{設定ファイル名}.{GUID}.tmp`）へUTF-8（BOMなし）で書き切ってから、設定ファイルへ置き換えます。保存先のフォルダがなければ作成します。

失敗（`IOException`、`UnauthorizedAccessException`、`TomlException`）した場合は、一時ファイルを削除したうえで `SettingSaveException` を投げます。既存の設定ファイルは保存前の内容のまま残ります。一時ファイルの削除に失敗した場合は、保存失敗の通知を妨げないよう、トレースへ警告を記録するだけにします。

## 例外の種類

| 例外 | 意味 |
|---|---|
| `SettingReadException` | 設定ファイルが存在するが、アクセス拒否やI/Oエラーで読み込めなかった |
| `SettingBackupException` | 内容が不正な原本をバックアップできなかった |
| `SettingSaveException` | 設定を保存できなかった |

いずれも `SettingStoreException` を継承し、対象のパスを `FilePath` に、元の例外を `InnerException` に持ちます。
