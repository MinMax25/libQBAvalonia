using Avalonia;
using Avalonia.Themes.Fluent;
using Avalonia.Markup.Xaml.Styling;

namespace libQBAvalonia.Tests;

// Headlessテスト用の最小Application。ライブラリのAXAMLが参照する外部リソース(SystemAccentColor等)を
// FluentThemeから得るためだけに使い、利用アプリのApp型には依存しない
public sealed class TestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude((Uri?)null) { Source = new Uri("avares://libQBAvalonia/Themes/ClearableComboBox.axaml") });
        Styles.Add(new StyleInclude((Uri?)null) { Source = new Uri("avares://libQBAvalonia/Themes/ClearableTextBox.axaml") });
        Styles.Add(new StyleInclude((Uri?)null) { Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml") });
        Styles.Add(new StyleInclude((Uri?)null) { Source = new Uri("avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml") });
    }
}
