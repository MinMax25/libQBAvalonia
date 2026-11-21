namespace libQBAvalonia.Settings;

// 設定ファイルの読み込み結果の分類。
// 読み取り不能(アクセス拒否・I/Oエラー)やバックアップ失敗は結果ではなく例外(SettingStoreException)で通知する
public enum SettingLoadStatus
{
    // 設定ファイルを正常に読み込めた
    Loaded,

    // 設定ファイルが存在しない(初回起動など)。既定値を返す
    FileNotFound,

    // 内容が不正(TOML構文エラー、型・enum値の不一致など)。原本をバックアップして既定値を返す
    Invalid,
}

public sealed class SettingLoadResult<T>
    where T : class
{
    public SettingLoadResult(SettingLoadStatus status, T settings, string? backupPath = null, string? invalidReason = null)
    {
        Status = status;
        Settings = settings;
        BackupPath = backupPath;
        InvalidReason = invalidReason;
    }

    public SettingLoadStatus Status { get; }

    // 読み込んだ設定。Loadedのときだけファイルの内容で、それ以外は既定値
    public T Settings { get; }

    // Invalidのとき、原本を退避したバックアップファイルのパス
    public string? BackupPath { get; }

    // Invalidのとき、内容が不正と判断した理由(パーサーのメッセージ)
    public string? InvalidReason { get; }
}
