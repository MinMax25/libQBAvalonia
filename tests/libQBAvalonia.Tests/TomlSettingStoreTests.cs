using libQBAvalonia.Enums;
using libQBAvalonia.Settings;
using Xunit;

namespace libQBAvalonia.Tests;

public class TomlSettingStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "QBSettingTests", Guid.NewGuid().ToString("N"));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static readonly DateTimeOffset FixedNow = new(2026, 11, 21, 15, 30, 12, TimeSpan.Zero);

    private const string BackupStamp = "20261121-153012";

    public TomlSettingStoreTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private string SettingPath => Path.Combine(_directory, "Setting.toml");

    private TomlSettingStore<TestSettings> CreateStore(string? path = null)
        => new(path ?? SettingPath, new FixedTimeProvider(FixedNow));

    private string[] BackupFiles() => Directory.GetFiles(_directory, "*.bak");

    [Fact]
    public void Load_FileMissing_ReturnsDefaultsWithoutError()
    {
        var result = CreateStore().Load();

        Assert.Equal(SettingLoadStatus.FileNotFound, result.Status);
        Assert.Null(result.BackupPath);
        Assert.Equal("Steel", result.Settings.ThemeColor);
        Assert.Equal(TestPage.First, result.Settings.StartUpPage);
        Assert.False(File.Exists(SettingPath));
    }

    [Fact]
    public void Load_ValidFile_ReturnsItsValues()
    {
        File.WriteAllText(SettingPath, "BaseTheme = \"Light\"\nThemeColor = \"Red\"\nLanguage = \"ja-JP\"\nStartUpPage = \"Second\"\n");

        var result = CreateStore().Load();

        Assert.Equal(SettingLoadStatus.Loaded, result.Status);
        Assert.Equal(BaseTheme.Light, result.Settings.BaseTheme);
        Assert.Equal("Red", result.Settings.ThemeColor);
        Assert.Equal("ja-JP", result.Settings.Language);
        Assert.Equal(TestPage.Second, result.Settings.StartUpPage);
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void Load_ValidFileWithBom_IsAccepted()
    {
        File.WriteAllBytes(SettingPath, [0xEF, 0xBB, 0xBF, .. "ThemeColor = \"Blue\"\n"u8.ToArray()]);

        var result = CreateStore().Load();

        Assert.Equal(SettingLoadStatus.Loaded, result.Status);
        Assert.Equal("Blue", result.Settings.ThemeColor);
    }

    [Fact]
    public void SaveThenLoad_RestoresValues_AtAnyCallerSpecifiedPath()
    {
        foreach (var path in new[] { SettingPath, Path.Combine(_directory, "nested", "deeper", "Portable.toml") })
        {
            var store = CreateStore(path);
            store.Save(new TestSettings
            {
                BaseTheme = BaseTheme.Light,
                ThemeColor = "Green",
                Language = "ja-JP",
                StartUpPage = TestPage.Third,
            });

            Assert.True(File.Exists(path));

            var loaded = CreateStore(path).Load();
            Assert.Equal(SettingLoadStatus.Loaded, loaded.Status);
            Assert.Equal(BaseTheme.Light, loaded.Settings.BaseTheme);
            Assert.Equal("Green", loaded.Settings.ThemeColor);
            Assert.Equal("ja-JP", loaded.Settings.Language);
            Assert.Equal(TestPage.Third, loaded.Settings.StartUpPage);
        }

        Assert.Empty(Directory.GetFiles(_directory, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void Load_TomlSyntaxError_IsInvalidAndOriginalContentIsBackedUp()
    {
        var original = "BaseTheme = [unclosed\nThemeColor = \"Red\"\n"u8.ToArray();
        File.WriteAllBytes(SettingPath, original);

        var result = CreateStore().Load();

        Assert.Equal(SettingLoadStatus.Invalid, result.Status);
        Assert.False(string.IsNullOrEmpty(result.InvalidReason));

        Assert.Equal("Steel", result.Settings.ThemeColor);
        Assert.Equal($"{SettingPath}.{BackupStamp}.bak", result.BackupPath);
        Assert.Equal(original, File.ReadAllBytes(result.BackupPath!));
        Assert.Equal(original, File.ReadAllBytes(SettingPath));
    }

    [Theory]
    [InlineData("BaseTheme = \"Purple\"")]
    [InlineData("StartUpPage = \"Page99\"")]
    [InlineData("StartUpPage = \"1\"")]
    [InlineData("StartUpPage = 1")]
    [InlineData("Language = 5")]
    public void Load_UndefinedEnumOrWrongType_IsInvalid(string line)
    {
        File.WriteAllText(SettingPath, line + "\n");

        var result = CreateStore().Load();

        Assert.Equal(SettingLoadStatus.Invalid, result.Status);
        Assert.Single(BackupFiles());
    }

    [Fact]
    public void Load_InvalidUtf8_IsInvalid()
    {
        File.WriteAllBytes(SettingPath, [0xFF, 0xFE, 0xFD, 0x00, 0x80]);

        var result = CreateStore().Load();

        Assert.Equal(SettingLoadStatus.Invalid, result.Status);
        Assert.Single(BackupFiles());
    }

    public sealed class ExplodingSettings
    {
        public static bool Armed { get; set; }

        public ExplodingSettings()
        {
            if (Armed)
            {
                throw new InvalidOperationException("bug in the settings type");
            }
        }
    }

    [Fact]
    public void Load_UnexpectedException_IsNotClassifiedAsInvalidAndNothingIsBackedUp()
    {
        var original = "Value = 1\n";
        File.WriteAllText(SettingPath, original);
        var store = new TomlSettingStore<ExplodingSettings>(SettingPath, new FixedTimeProvider(FixedNow));

        ExplodingSettings.Armed = true;
        try
        {
            var ex = Assert.Throws<System.Reflection.TargetInvocationException>(() => store.Load());
            Assert.IsType<InvalidOperationException>(ex.InnerException);
        }
        finally
        {
            ExplodingSettings.Armed = false;
        }

        Assert.Equal(original, File.ReadAllText(SettingPath));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void Backup_NeverOverwritesExistingBackups()
    {
        File.WriteAllText(SettingPath, "broken = [");

        var occupied = $"{SettingPath}.{BackupStamp}.bak";
        File.WriteAllText(occupied, "existing backup");

        var first = CreateStore().Load();
        var second = CreateStore().Load();

        Assert.Equal("existing backup", File.ReadAllText(occupied));
        Assert.NotEqual(occupied, first.BackupPath);
        Assert.NotEqual(first.BackupPath, second.BackupPath);
        Assert.Equal("broken = [", File.ReadAllText(first.BackupPath!));
        Assert.Equal("broken = [", File.ReadAllText(second.BackupPath!));
        Assert.Equal(3, BackupFiles().Length);
    }

    [Fact]
    public void Backup_Failure_ThrowsAndLeavesTheOriginalUntouched()
    {
        File.WriteAllText(SettingPath, "broken = [");

        Directory.CreateDirectory($"{SettingPath}.{BackupStamp}.bak");

        var ex = Assert.Throws<SettingBackupException>(() => CreateStore().Load());

        Assert.Equal(SettingPath, ex.FilePath);
        Assert.Equal("broken = [", File.ReadAllText(SettingPath));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void Load_AccessDenied_IsReadErrorNotCorruption()
    {
        Directory.CreateDirectory(SettingPath);

        var ex = Assert.Throws<SettingReadException>(() => CreateStore().Load());

        Assert.Equal(SettingPath, ex.FilePath);
        Assert.IsType<UnauthorizedAccessException>(ex.InnerException);
        Assert.True(Directory.Exists(SettingPath));
        Assert.Empty(BackupFiles());
    }

    [Fact]
    public void Load_IoError_IsReadErrorAndDoesNotTouchTheFile()
    {
        var original = "ThemeColor = \"Red\"\n";
        File.WriteAllText(SettingPath, original);

        using (new FileStream(SettingPath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var ex = Assert.Throws<SettingReadException>(() => CreateStore().Load());

            Assert.IsAssignableFrom<IOException>(ex.InnerException);
        }

        Assert.Equal(original, File.ReadAllText(SettingPath));
        Assert.Empty(BackupFiles());
        Assert.Equal([SettingPath], Directory.GetFileSystemEntries(_directory));
    }

    [Fact]
    public void Save_Failure_ThrowsAndKeepsTheExistingFile()
    {
        var store = CreateStore();
        store.Save(new TestSettings { ThemeColor = "Red" });
        var before = File.ReadAllBytes(SettingPath);

        void AssertSaveFails()
        {
            var ex = Assert.Throws<SettingSaveException>(() => store.Save(new TestSettings { ThemeColor = "Blue" }));

            Assert.Equal(SettingPath, ex.FilePath);
        }

        if (OperatingSystem.IsWindows())
        {
            // Windowsでは、開いているファイルは置き換えられないため保存が失敗する
            using (new FileStream(SettingPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                AssertSaveFails();
            }
        }
        else
        {
            // Unix系では開いているファイルも置き換えられるため、保存先フォルダの書込み権限を外して失敗させる
            var originalMode = File.GetUnixFileMode(_directory);
            try
            {
                File.SetUnixFileMode(_directory, originalMode & ~(UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite));
                AssertSaveFails();
            }
            finally
            {
                File.SetUnixFileMode(_directory, originalMode);
            }
        }

        Assert.Equal(before, File.ReadAllBytes(SettingPath));
        Assert.Empty(Directory.GetFiles(_directory, "*.tmp"));
    }

    [Fact]
    public void Save_DirectoryCannotBeCreated_Throws()
    {
        var blocker = Path.Combine(_directory, "blocker");
        File.WriteAllText(blocker, "file");

        var store = CreateStore(Path.Combine(blocker, "Setting.toml"));

        Assert.Throws<SettingSaveException>(() => store.Save(new TestSettings()));
        Assert.Equal("file", File.ReadAllText(blocker));
    }
}
