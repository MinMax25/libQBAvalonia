namespace libQBAvalonia.Settings;

public enum SettingLoadStatus
{
    Loaded,

    FileNotFound,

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

    public T Settings { get; }

    public string? BackupPath { get; }

    public string? InvalidReason { get; }
}
