using System.ComponentModel;
using System.Globalization;
using System.Resources;
using libQBAvalonia.Localization;
using Xunit;

namespace libQBAvalonia.Tests;

public class LocalizationKeyTests
{
    private sealed class FakeResourceManager : ResourceManager
    {
        public override string? GetString(string name, CultureInfo? culture)
        {
            var isJapanese = culture?.Name.StartsWith("ja", StringComparison.OrdinalIgnoreCase) == true;
            return (name, isJapanese) switch
            {
                ("KeyA", false) => "Same",
                ("KeyB", false) => "Same",
                ("KeyA", true) => "エー",
                ("KeyB", true) => "ビー",
                _ => null,
            };
        }
    }

    [Fact]
    public void SameValueWithDifferentKeys_ResolveToTheirOwnKeys()
    {
        var manager = LocalizationManager.Instance;
        manager.RegisterResourceManager("Test.SameValue", new FakeResourceManager());

        try
        {
            manager.SetCulture("en-US");
            Assert.Equal("Same", manager["Test.SameValue.KeyA"]);
            Assert.Equal("Same", manager["Test.SameValue.KeyB"]);

            manager.SetCulture("ja-JP");
            Assert.Equal("エー", manager["Test.SameValue.KeyA"]);
            Assert.Equal("ビー", manager["Test.SameValue.KeyB"]);
        }
        finally
        {
            manager.SetCulture("en-US");
        }
    }

    [Fact]
    public void LocalizedString_FollowsDynamicLanguageSwitch()
    {
        var manager = LocalizationManager.Instance;
        manager.RegisterResourceManager("Test.Dynamic", new FakeResourceManager());

        var a = LocalizedString.GetOrCreate("Test.Dynamic.KeyA", "fallbackA");
        var b = LocalizedString.GetOrCreate("Test.Dynamic.KeyB", "fallbackB");
        var changed = new List<string>();
        ((INotifyPropertyChanged)a).PropertyChanged += (_, e) => changed.Add(e.PropertyName ?? string.Empty);

        try
        {
            manager.SetCulture("en-US");
            Assert.Equal("Same", a.Value);
            Assert.Equal("Same", b.Value);

            changed.Clear();
            manager.SetCulture("ja-JP");

            Assert.Contains(nameof(LocalizedString.Value), changed);
            Assert.Equal("エー", a.Value);
            Assert.Equal("ビー", b.Value);

            manager.SetCulture("en-US");
            Assert.Equal("Same", a.Value);
            Assert.Equal("Same", b.Value);
        }
        finally
        {
            manager.SetCulture("en-US");
        }
    }

    [Fact]
    public void Indexer_DoesNotResolveKeyFromTranslatedValue()
    {
        var manager = LocalizationManager.Instance;
        manager.RegisterResourceManager("Test.NoReverse", new FakeResourceManager());
        manager.SetCulture("en-US");

        Assert.Null(manager["Same"]);
    }

    [Fact]
    public void Require_StillResolvesAndThrowsForUnknownKey()
    {
        var manager = LocalizationManager.Instance;
        manager.RegisterResourceManager(TestResources.Group, TestResources.ResourceManager);
        manager.SetCulture("en-US");

        Assert.False(string.IsNullOrEmpty(manager.Require<TestResources>("Title_TextInput")));
        Assert.Throws<KeyNotFoundException>(() => manager.Require<TestResources>("NoSuchKey_ForTest"));
    }

    [Fact]
    public void LocalizationManager_FollowsDynamicLanguageSwitchAndRaisesPropertyChanged()
    {
        var manager = LocalizationManager.Instance;
        manager.RegisterResourceManager("Test.Dynamic", new FakeResourceManager());

        var changed = new List<string>();
        PropertyChangedEventHandler handler = (_, e) => changed.Add(e.PropertyName ?? string.Empty);
        manager.PropertyChanged += handler;

        try
        {
            manager.SetCulture("en-US");
            Assert.Equal("Same", manager["Test.Dynamic.KeyA"]);
            Assert.Equal("Same", manager["Test.Dynamic.KeyB"]);

            changed.Clear();
            manager.SetCulture("ja-JP");

            Assert.NotEmpty(changed);
            Assert.Equal("エー", manager["Test.Dynamic.KeyA"]);
            Assert.Equal("ビー", manager["Test.Dynamic.KeyB"]);

            manager.SetCulture("en-US");
            Assert.Equal("Same", manager["Test.Dynamic.KeyA"]);
            Assert.Equal("Same", manager["Test.Dynamic.KeyB"]);
        }
        finally
        {
            manager.PropertyChanged -= handler;
            manager.SetCulture("en-US");
        }
    }
}
