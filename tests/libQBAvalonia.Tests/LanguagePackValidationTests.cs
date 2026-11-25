using System.Globalization;
using System.Security.Cryptography;
using libQBAvalonia.Localization;
using Xunit;

namespace libQBAvalonia.Tests;

public sealed class LanguagePackValidationTests : IDisposable
{
    private static readonly string Group = TestResources.Group;

    private readonly string _root = Path.Combine(Path.GetTempPath(), "QBLanguagePackTests", Guid.NewGuid().ToString("N"));

    private readonly string _languages;

    private readonly CultureInfo _originalCulture = Thread.CurrentThread.CurrentCulture;

    private readonly CultureInfo _originalUiCulture = Thread.CurrentThread.CurrentUICulture;

    public LanguagePackValidationTests()
    {
        _languages = Path.Combine(_root, "Languages");
        Directory.CreateDirectory(_languages);
        LocalizationManager.Instance.RegisterResourceManager(Group, TestResources.ResourceManager);
    }

    public void Dispose()
    {
        LocalizationManager.Instance.Initialize(Path.Combine(_root, "none"));
        LocalizationManager.Instance.SetCulture("en-US");
        Thread.CurrentThread.CurrentCulture = _originalCulture;
        Thread.CurrentThread.CurrentUICulture = _originalUiCulture;

        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static string Resx(params (string Name, string Value)[] entries)
    {
        var body = string.Concat(entries.Select(e => $"  <data name=\"{e.Name}\" xml:space=\"preserve\">\n    <value>{e.Value}</value>\n  </data>\n"));
        return $"<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<root>\n{body}</root>\n";
    }

    private string WritePack(string folder, string file, string content)
    {
        var dir = Path.Combine(_languages, folder);
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, file);
        File.WriteAllText(path, content);
        return path;
    }

    private static LocalizationManager Initialize(string languages)
    {
        var manager = LocalizationManager.Instance;
        manager.Initialize(languages);
        return manager;
    }

    private static bool IsAvailable(LocalizationManager manager, string code) =>
        manager.AvailableLanguages.Any(l => l.Code == code);

    #region 読み込み

    [Fact]
    public void ValidPack_IsRegisteredAndNoErrorIsReported()
    {
        WritePack("fr-FR", TestResources.PackFile, Resx(("Title_TextInput", "Tableau de bord")));

        var manager = Initialize(_languages);

        Assert.True(IsAvailable(manager, "fr-FR"));
        Assert.Empty(manager.LanguagePackErrors);
    }

    [Fact]
    public void NoLanguagesFolder_StartsNormally_WithOnlyBuiltInLanguages()
    {
        var manager = Initialize(Path.Combine(_root, "missing"));

        Assert.Equal(["en-US", "ja-JP"], manager.AvailableLanguages.Select(l => l.Code).ToArray());
        Assert.Empty(manager.LanguagePackErrors);
    }

    [Fact]
    public void EmptyLanguagesFolder_ReportsNothing()
    {
        var manager = Initialize(_languages);

        Assert.Equal(2, manager.AvailableLanguages.Count);
        Assert.Empty(manager.LanguagePackErrors);
    }

    #endregion

    #region 検証

    [Fact]
    public void BrokenXml_IsDetectedAndThePackIsDisabled()
    {
        var file = WritePack("fr-FR", TestResources.PackFile, "<root><data name=\"A\"><value>x</value>");

        var manager = Initialize(_languages);

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Equal("fr-FR", error.FolderName);
        Assert.Equal(file, error.Path);
        Assert.Contains("Invalid XML", error.Reason);
        Assert.False(IsAvailable(manager, "fr-FR"));
    }

    [Theory]
    [InlineData("<?xml version=\"1.0\"?><other><data name=\"A\"><value>x</value></data></other>", "root")]
    [InlineData("<root><data><value>x</value></data></root>", "name")]
    [InlineData("<root><data name=\"A\"></data></root>", "value")]
    [InlineData("<root><data name=\"A\"><value>x</value></data><data name=\"A\"><value>y</value></data></root>", "duplicated")]
    [InlineData("<root><data name=\"A\" type=\"System.Byte[]\"><value>x</value></data></root>", "type")]
    public void WellFormedXmlThatIsNotAUsableResx_IsDetected(string content, string reasonPart)
    {
        WritePack("fr-FR", TestResources.PackFile, content);

        var manager = Initialize(_languages);

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Contains(reasonPart, error.Reason);
        Assert.False(IsAvailable(manager, "fr-FR"));
    }

    [Fact]
    public void DtdIsRejected()
    {
        WritePack("fr-FR", TestResources.PackFile,
            "<?xml version=\"1.0\"?><!DOCTYPE root [<!ENTITY e \"x\">]><root><data name=\"A\"><value>&e;</value></data></root>");

        var manager = Initialize(_languages);

        Assert.Single(manager.LanguagePackErrors);
        Assert.False(IsAvailable(manager, "fr-FR"));
    }

    [Fact]
    public void InvalidCultureFolder_IsDetectedAndNotRegistered()
    {
        WritePack("not-a-culture!", TestResources.PackFile, Resx(("A", "x")));

        var manager = Initialize(_languages);

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Equal("not-a-culture!", error.FolderName);
        Assert.Contains("culture", error.Reason);
        Assert.Equal(["en-US", "ja-JP"], manager.AvailableLanguages.Select(l => l.Code).ToArray());
    }

    [Fact]
    public void LockedFile_IsReportedAsAnIoErrorWithoutStoppingStartup()
    {
        var file = WritePack("fr-FR", TestResources.PackFile, Resx(("A", "x")));
        WritePack("de-DE", TestResources.PackFile, Resx(("A", "y")));

        using var locked = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);
        var manager = Initialize(_languages);

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Equal("fr-FR", error.FolderName);
        Assert.Equal(file, error.Path);
        Assert.False(IsAvailable(manager, "fr-FR"));
        Assert.True(IsAvailable(manager, "de-DE"));
    }

    #endregion

    #region パック単位の無効化

    [Fact]
    public void OneBadFile_DisablesTheWholePack_WithoutPartialLoading()
    {
        WritePack("fr-FR", TestResources.PackFile, Resx(("Title_TextInput", "Tableau de bord")));
        var bad = WritePack("fr-FR", "Other.Resources.resx", "<root><data");

        var manager = Initialize(_languages);
        manager.SetCulture("fr-FR");

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Equal(bad, error.Path);
        Assert.False(IsAvailable(manager, "fr-FR"));

        Assert.False(manager.TryGetOverride(Group + ".Title_TextInput", out _));
    }

    [Fact]
    public void BadAndGoodPacks_Mixed_GoodPackIsStillUsable_AndBuiltInsAreUnaffected()
    {
        WritePack("fr-FR", TestResources.PackFile, "<root><data");
        WritePack("de-DE", TestResources.PackFile, Resx(("Title_TextInput", "Armaturenbrett")));

        var manager = Initialize(_languages);
        manager.SetCulture("de-DE");

        Assert.False(IsAvailable(manager, "fr-FR"));
        Assert.True(IsAvailable(manager, "de-DE"));
        Assert.True(IsAvailable(manager, "en-US"));
        Assert.True(IsAvailable(manager, "ja-JP"));
        Assert.Equal("Armaturenbrett", manager.Require<TestResources>("Title_TextInput"));
    }

    [Fact]
    public void MultipleBadPacks_AllFailuresAreCollected()
    {
        WritePack("fr-FR", TestResources.PackFile, "<root><data");
        WritePack("es-ES", TestResources.PackFile, "<other/>");
        WritePack("bad_code", TestResources.PackFile, Resx(("A", "x")));
        WritePack("de-DE", TestResources.PackFile, Resx(("A", "x")));

        var manager = Initialize(_languages);

        Assert.Equal(["bad_code", "es-ES", "fr-FR"], manager.LanguagePackErrors.Select(e => e.FolderName).Order().ToArray());
        Assert.True(IsAvailable(manager, "de-DE"));
    }

    [Fact]
    public void BadPackFiles_AreLeftUntouched()
    {
        var broken = WritePack("fr-FR", "Broken.resx", "<root><data");
        var good = WritePack("fr-FR", TestResources.PackFile, Resx(("A", "x")));
        var invalidFolder = WritePack("bad_code", TestResources.PackFile, Resx(("A", "x")));
        string[] files = [broken, good, invalidFolder];
        var before = files.Select(f => (f, Hash: Hash(f))).ToArray();
        var entriesBefore = Directory.GetFileSystemEntries(_languages, "*", SearchOption.AllDirectories).Order().ToArray();

        Initialize(_languages);

        Assert.Equal(entriesBefore, Directory.GetFileSystemEntries(_languages, "*", SearchOption.AllDirectories).Order().ToArray());
        foreach (var (file, hash) in before)
        {
            Assert.Equal(hash, Hash(file));
        }
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    [Fact]
    public void ReInitialize_ClearsPreviousFailures()
    {
        var file = WritePack("fr-FR", TestResources.PackFile, "<root><data");
        Assert.Single(Initialize(_languages).LanguagePackErrors);

        File.WriteAllText(file, Resx(("A", "x")));
        var manager = Initialize(_languages);

        Assert.Empty(manager.LanguagePackErrors);
        Assert.True(IsAvailable(manager, "fr-FR"));
    }

    #endregion

    #region 翻訳キー不足と動的切り替え

    [Fact]
    public void MissingKeysInAValidPack_FallBackToTheBuiltInResources()
    {
        WritePack("de-DE", TestResources.PackFile, Resx(("Title_TextInput", "Armaturenbrett")));
        var manager = Initialize(_languages);

        manager.SetCulture("de-DE");

        Assert.Empty(manager.LanguagePackErrors);
        Assert.True(IsAvailable(manager, "de-DE"));
        Assert.Equal("Armaturenbrett", manager.Require<TestResources>("Title_TextInput"));
        var builtIn = TestResources.ResourceManager.GetString("Title_Collections", new CultureInfo("de-DE"));
        Assert.Equal(builtIn, manager.Require<TestResources>("Title_Collections"));
    }

    [Fact]
    public void BuiltInLanguages_StillWork_AndCultureSwitchingIsDynamic()
    {
        WritePack("fr-FR", TestResources.PackFile, "<root><data");
        var manager = Initialize(_languages);
        var raised = 0;
        manager.PropertyChanged += (_, _) => raised++;

        manager.SetCulture("ja-JP");
        var ja = manager.Require<TestResources>("Title_TextInput");
        manager.SetCulture("en-US");
        var en = manager.Require<TestResources>("Title_TextInput");

        Assert.NotEqual(ja, en);
        Assert.Equal(2, raised);
    }

    #endregion

    #region 内蔵言語と同じコード・空のパック

    [Theory]
    [InlineData("en-US")]
    [InlineData("ja-JP")]
    [InlineData("EN-us")]
    [InlineData("JA-jp")]
    public void PackWithABuiltInCode_IsRejected_NotDuplicated_AndDoesNotOverrideTheBuiltInTranslation(string folder)
    {
        var file = WritePack(folder, TestResources.PackFile, Resx(("Title_TextInput", "HIJACKED")));
        var before = Hash(file);
        var manager = Initialize(_languages);

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Equal(folder, error.FolderName);
        Assert.Equal(Path.Combine(_languages, folder), error.Path);
        Assert.Contains("built in", error.Reason);

        Assert.Equal(["en-US", "ja-JP"], manager.AvailableLanguages.Select(l => l.Code).ToArray());
        Assert.All(manager.AvailableLanguages, l => Assert.True(l.IsBuiltIn));

        manager.SetCulture("en-US");
        Assert.False(manager.TryGetOverride(Group + ".Title_TextInput", out _));
        Assert.NotEqual("HIJACKED", manager.Require<TestResources>("Title_TextInput"));
        manager.SetCulture("ja-JP");
        Assert.NotEqual("HIJACKED", manager.Require<TestResources>("Title_TextInput"));

        Assert.Equal(before, Hash(file));
    }

    [Fact]
    public void BuiltInCodePack_IsRejected_WhileOtherPacksAreUnaffected()
    {
        WritePack("en-US", TestResources.PackFile, Resx(("A", "x")));
        WritePack("de-DE", TestResources.PackFile, Resx(("A", "y")));
        var manager = Initialize(_languages);

        Assert.True(IsAvailable(manager, "de-DE"));
        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Equal("en-US", error.FolderName);
        Assert.Contains("built in", error.Reason);
    }

    [Fact]
    public void FolderWithoutAnyResx_IsIgnoredSilently()
    {
        Directory.CreateDirectory(Path.Combine(_languages, "fr-FR"));
        File.WriteAllText(Path.Combine(_languages, "fr-FR", "readme.txt"), "memo");
        WritePack("de-DE", TestResources.PackFile, Resx(("A", "y")));

        var manager = Initialize(_languages);

        Assert.Empty(manager.LanguagePackErrors);
        Assert.False(IsAvailable(manager, "fr-FR"));
        Assert.True(IsAvailable(manager, "de-DE"));
    }

    [Fact]
    public void ResxWithoutAnyTranslationData_DisablesThePackWithAWarning()
    {
        var file = WritePack("fr-FR", TestResources.PackFile, Resx());
        WritePack("fr-FR", "Other.Resources.resx", Resx());
        WritePack("de-DE", TestResources.PackFile, Resx(("A", "y")));
        var before = Hash(file);

        var manager = Initialize(_languages);

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Equal("fr-FR", error.FolderName);
        Assert.Equal(Path.Combine(_languages, "fr-FR"), error.Path);
        Assert.Contains("no translation data", error.Reason);
        Assert.False(IsAvailable(manager, "fr-FR"));
        Assert.True(IsAvailable(manager, "de-DE"));
        Assert.Equal(before, Hash(file));
    }

    [Fact]
    public void SomeEmptyResx_IsStillValid_WhenAnotherResxHasTranslationData()
    {
        WritePack("fr-FR", "Empty.Resources.resx", Resx());
        WritePack("fr-FR", TestResources.PackFile, Resx(("Title_TextInput", "Tableau de bord")));

        var manager = Initialize(_languages);
        manager.SetCulture("fr-FR");

        Assert.Empty(manager.LanguagePackErrors);
        Assert.True(IsAvailable(manager, "fr-FR"));
        Assert.Equal("Tableau de bord", manager.Require<TestResources>("Title_TextInput"));
    }

    [Fact]
    public void MalformedResx_StillDisablesThePack_EvenWhenOtherFilesAreEmpty()
    {
        WritePack("fr-FR", "Empty.Resources.resx", Resx());
        WritePack("fr-FR", "Broken.Resources.resx", "<root><data");

        var manager = Initialize(_languages);

        var error = Assert.Single(manager.LanguagePackErrors);
        Assert.Contains("Invalid XML", error.Reason);
        Assert.False(IsAvailable(manager, "fr-FR"));
    }

    #endregion
}
