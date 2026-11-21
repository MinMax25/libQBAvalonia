using System.Diagnostics;
using System.IO;
using System.Text;
using Tomlyn;

namespace libQBAvalonia.Settings;

// 呼び出し側が指定したパスのTOMLファイルへ設定を読み書きする。
// 保存先はライブラリでは決めない(通常インストール・ポータブルのどちらでも使えるようにするため)
public sealed class TomlSettingStore<T>
    : ISettingStore<T>
    where T : class, new()
{
    // バックアップ名が衝突し続けた場合に諦める試行回数
    private const int MaxBackupAttempts = 100;

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    // 不正なUTF-8バイト列も「内容不正」として検出するため、例外を投げる設定にする
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    private readonly string filePath;

    private readonly TimeProvider timeProvider;

    public TomlSettingStore(string filePath)
        : this(filePath, TimeProvider.System)
    {
    }

    // バックアップ名の時刻を固定してテストできるように、時刻の供給元を差し替え可能にする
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

        // 原本のバイト列をそのままバックアップする。失敗した場合は既定値で起動させず、例外で通知する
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

            // 一時ファイルへ書き切ってから置き換えることで、保存に失敗しても既存の設定ファイルを壊さない
            File.WriteAllText(tempPath, tomlString, Utf8NoBom);
            File.Move(tempPath, filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TomlException)
        {
            DeleteTempFile(tempPath);
            throw new SettingSaveException(filePath, ex);
        }
    }

    // ファイルが存在しなければnull。存在するのに読めない場合は内容の破損と区別して例外にする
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

    // 設定内容に起因する失敗だけを「内容が不正」として扱う。Tomlynは構文エラー・型不一致・
    // コンバーターが投げた例外(未定義のenum値など)をすべてTomlExceptionに包んで投げる。
    // 不正なUTF-8はDecoderFallbackExceptionになる。それ以外の例外はプログラムの不具合などであり、
    // 設定破損としてバックアップ・既定値での起動をせず、そのまま呼び出し側へ伝える
    private static bool TryParse(byte[] bytes, out T settings, out string? invalidReason)
    {
        try
        {
            // BOM付きUTF-8の先頭は設定内容に含めない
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

    // 既存のバックアップを上書きしないよう、CreateNewで作成し、名前が衝突したら連番を付けて再試行する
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
                // 同名のファイルが既にある。上書きせず、次の名前を試す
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

    // 一時ファイルの後始末の失敗は、本来の保存失敗の通知を妨げないようにトレースだけ残す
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
