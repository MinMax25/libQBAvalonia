namespace libQBAvalonia.Settings;

// 設定ストアの入出力失敗を表す例外の基底。呼び出し側が失敗の種類ごとに起動継続・中止を判断できるよう、
// 失敗の種類ごとに派生型を分ける。元の例外はInnerExceptionに保持する
public abstract class SettingStoreException : Exception
{
    protected SettingStoreException(string message, string filePath, Exception innerException)
        : base(message, innerException)
    {
        FilePath = filePath;
    }

    // 対象の設定ファイルのパス
    public string FilePath { get; }
}

// 設定ファイルが存在するにもかかわらず、アクセス拒否やI/Oエラーで読み込めなかった。
// 内容の破損とは区別され、原本は移動・削除・上書きされない
public sealed class SettingReadException : SettingStoreException
{
    public SettingReadException(string filePath, Exception innerException)
        : base($"Failed to read the setting file: {filePath}", filePath, innerException)
    {
    }
}

// 内容が不正な設定ファイルのバックアップを作成できなかった。原本は変更されない
public sealed class SettingBackupException : SettingStoreException
{
    public SettingBackupException(string filePath, Exception innerException)
        : base($"Failed to back up the invalid setting file: {filePath}", filePath, innerException)
    {
    }
}

// 設定を保存できなかった。既存の設定ファイルは保存前の内容のまま残る
public sealed class SettingSaveException : SettingStoreException
{
    public SettingSaveException(string filePath, Exception innerException)
        : base($"Failed to save the setting file: {filePath}", filePath, innerException)
    {
    }
}
