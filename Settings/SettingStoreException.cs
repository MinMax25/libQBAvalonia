namespace libQBAvalonia.Settings;

public abstract class SettingStoreException : Exception
{
    protected SettingStoreException(string message, string filePath, Exception innerException)
        : base(message, innerException)
    {
        FilePath = filePath;
    }

    public string FilePath { get; }
}

public sealed class SettingReadException : SettingStoreException
{
    public SettingReadException(string filePath, Exception innerException)
        : base($"Failed to read the setting file: {filePath}", filePath, innerException)
    {
    }
}

public sealed class SettingBackupException : SettingStoreException
{
    public SettingBackupException(string filePath, Exception innerException)
        : base($"Failed to back up the invalid setting file: {filePath}", filePath, innerException)
    {
    }
}

public sealed class SettingSaveException : SettingStoreException
{
    public SettingSaveException(string filePath, Exception innerException)
        : base($"Failed to save the setting file: {filePath}", filePath, innerException)
    {
    }
}
