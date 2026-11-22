using System.Diagnostics;
using System.IO;
using System.Text;
using Tomlyn;

namespace libQBAvalonia.Settings;

public sealed class TomlSettingStore<T>
    : ISettingStore<T>
    where T : class, new()
{
    private const int MaxBackupAttempts = 100;

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private readonly string filePath;

    private readonly TimeProvider timeProvider;

    public TomlSettingStore(string filePath)
        : this(filePath, TimeProvider.System)
    {
    }

    internal TomlSettingStore(string filePath, TimeProvider timeProvider)
    {
        this.filePath = filePath;
        this.timeProvider = timeProvider;
    }

    public SettingLoadResult<T> Load()
    {
        var bytes = ReadAllBytesOrNull();
        if (bytes is null)
        {
            return new SettingLoadResult<T>(SettingLoadStatus.FileNotFound, new T());
        }

        if (TryParse(bytes, out var settings, out var invalidReason))
        {
            return new SettingLoadResult<T>(SettingLoadStatus.Loaded, settings);
        }

        var backupPath = CreateBackup(bytes);
        return new SettingLoadResult<T>(SettingLoadStatus.Invalid, new T(), backupPath, invalidReason);
    }

    public void Save(T settings)
    {
        var tempPath = $"{filePath}.{Guid.NewGuid():N}.tmp";

        try
        {
            var tomlString = TomlSerializer.Serialize(settings);

            var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, tomlString, Utf8NoBom);
            File.Move(tempPath, filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TomlException)
        {
            DeleteTempFile(tempPath);
            throw new SettingSaveException(filePath, ex);
        }
    }

    private byte[]? ReadAllBytesOrNull()
    {
        try
        {
            return File.ReadAllBytes(filePath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SettingReadException(filePath, ex);
        }
    }

    private static bool TryParse(byte[] bytes, out T settings, out string? invalidReason)
    {
        try
        {
            var bom = Encoding.UTF8.GetPreamble();
            var offset = bytes.AsSpan().StartsWith(bom) ? bom.Length : 0;

            var tomlString = StrictUtf8.GetString(bytes, offset, bytes.Length - offset);
            var value = TomlSerializer.Deserialize<T>(tomlString);
            if (value is null)
            {
                settings = new T();
                invalidReason = "The setting file did not contain a settings table.";
                return false;
            }

            settings = value;
            invalidReason = null;
            return true;
        }
        catch (Exception ex) when (ex is TomlException or DecoderFallbackException)
        {
            settings = new T();
            invalidReason = ex.Message;
            return false;
        }
    }

    private string CreateBackup(byte[] originalBytes)
    {
        var timestamp = timeProvider.GetLocalNow().ToString("yyyyMMdd-HHmmss");

        for (var attempt = 0; attempt < MaxBackupAttempts; attempt++)
        {
            var suffix = attempt == 0 ? string.Empty : $"-{attempt + 1}";
            var backupPath = $"{filePath}.{timestamp}{suffix}.bak";

            try
            {
                using var stream = new FileStream(backupPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(originalBytes);
                return backupPath;
            }
            catch (IOException) when (File.Exists(backupPath))
            {
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new SettingBackupException(filePath, ex);
            }
        }

        throw new SettingBackupException(
            filePath,
            new IOException($"No unused backup file name was found for: {filePath}"));
    }

    private static void DeleteTempFile(string tempPath)
    {
        try
        {
            File.Delete(tempPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning($"Failed to delete the temporary setting file '{tempPath}': {ex.Message}");
        }
    }
}
