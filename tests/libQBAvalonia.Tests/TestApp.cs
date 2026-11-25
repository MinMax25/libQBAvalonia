using Avalonia;
using Avalonia.Themes.Fluent;

namespace libQBAvalonia.Tests;

// Headlessテスト用の最小Application。ライブラリのAXAMLが参照する外部リソース(SystemAccentColor等)を
// FluentThemeから得るためだけに使い、利用アプリのApp型には依存しない
public sealed class TestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }
}
