using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using libQBAvalonia.DialogServices;
using Xunit;

namespace libQBAvalonia.Tests;

public class DialogServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static Task RunInSession(Func<Task> body)
        // Func<Task>をそのまま渡すと内側のTaskが待たれないため、値を返す形にして完了まで待つ
        => HeadlessTestSession.Instance.Value.Dispatch(async () => { await body(); return true; }, TestContext.Current.CancellationToken);

    // DialogServiceはIClassicDesktopStyleApplicationLifetimeのMainWindowをownerにする。
    // Headlessにはlifetimeがないため、テスト中だけデスクトップ型のlifetimeを設定する。
    // 公開のsetterは初期化後に使えないので、テストに限り内部フィールドを差し替えて元に戻す
    private static Task WithMainWindow(Func<Window, Task> body)
        => RunInSession(async () =>
        {
            var owner = new Window { Width = 800, Height = 600 };
            owner.Show();
            var application = Application.Current!;
            var previous = application.ApplicationLifetime;
            SetLifetime(application, new ClassicDesktopStyleApplicationLifetime { MainWindow = owner });
            try
            {
                await body(owner);
            }
            finally
            {
                SetLifetime(application, previous);
                owner.Close();
            }
        });

    private static void SetLifetime(Application application, IApplicationLifetime? lifetime)
    {
        // Avaloniaの更新でフィールドがなくなった場合は、ここで失敗して分かるようにする
        var field = typeof(Application).GetField("_applicationLifetime", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(application, lifetime);
        Assert.Same(lifetime, application.ApplicationLifetime);
    }

    private static GenericDialog ShownDialog(Window owner)
    {
        Dispatcher.UIThread.RunJobs();
        return Assert.IsType<GenericDialog>(Assert.Single(owner.OwnedWindows));
    }

    private static void PressEscape(Window dialog)
        => dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);

    [Theory]
    [InlineData(DialogType.Information, "DialogInformationIcon")]
    [InlineData(DialogType.Alert, "DialogAlertIcon")]
    [InlineData(DialogType.Warning, "DialogWarningIcon")]
    [InlineData(DialogType.Error, "DialogErrorIcon")]
    [InlineData(DialogType.Confirm, "DialogConfirmIcon")]
    public async Task StandardDialogDisplaysTheExpectedGeometry(DialogType type, string expectedKey)
    {
        await WithMainWindow(async owner =>
        {
            var service = new DialogService();
            Task task = type switch
            {
                DialogType.Information => service.ShowInformationAsync("m"),
                DialogType.Alert => service.ShowAlertAsync("m"),
                DialogType.Warning => service.ShowWarningAsync("m"),
                DialogType.Error => service.ShowErrorAsync("m"),
                DialogType.Confirm => service.ShowConfirmAsync("m"),
                _ => throw new ArgumentOutOfRangeException(nameof(type))
            };
            var dialog = ShownDialog(owner);
            var icon = dialog.FindControl<PathIcon>("DialogIcon")!;
            var dictionary = (ResourceDictionary)AvaloniaXamlLoader.Load(
                new Uri("avares://libQBAvalonia/DialogServices/DialogIcons.axaml"));
            var geometry = Assert.IsType<StreamGeometry>(icon.Data);
            var expected = Assert.IsType<StreamGeometry>(dictionary[expectedKey]);
            Assert.True(icon.IsVisible);
            Assert.Equal(expected.Bounds, geometry.Bounds);
            Assert.True(geometry.Bounds.Width > 0 && geometry.Bounds.Height > 0);
            var actualPattern = FillPattern(geometry);
            Assert.Equal(FillPattern(expected), actualPattern);
            foreach (var otherKey in dictionary.Keys.Where(key => !Equals(key, expectedKey)))
            {
                var otherGeometry = Assert.IsType<StreamGeometry>(dictionary[otherKey]);
                Assert.NotEqual(FillPattern(otherGeometry), actualPattern);
            }

            PressEscape(dialog);
            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    private static string FillPattern(Geometry geometry)
    {
        var samples = from y in Enumerable.Range(0, 24)
                      from x in Enumerable.Range(0, 24)
                      select geometry.FillContains(new Point(x + 0.5, y + 0.5)) ? '#' : '.';
        return new string(samples.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CustomDialogUsesTheSuppliedGeometryAndColor(bool threeButtons)
    {
        await WithMainWindow(async owner =>
        {
            var geometry = new RectangleGeometry(new Rect(0, 0, 8, 12));
            var service = new DialogService();
            Task task = threeButtons
                ? service.ShowThreeButtonDialogAsync(new ThreeButtonDialogOptions { Icon = geometry, IconColor = Brushes.Purple })
                : service.ShowGenericDialogAsync(new GenericDialogOptions { Icon = geometry, IconColor = Brushes.Purple });
            var dialog = ShownDialog(owner);
            var icon = dialog.FindControl<PathIcon>("DialogIcon")!;
            Assert.True(icon.IsVisible);
            Assert.Same(geometry, icon.Data);
            Assert.Same(Brushes.Purple, icon.Foreground);

            PressEscape(dialog);
            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NullIconHidesTheIconAndDoesNotReserveTitleSpace(bool explicitlyCleared)
    {
        await WithMainWindow(async owner =>
        {
            var options = explicitlyCleared
                ? GenericDialogOptions.Create(DialogType.Warning, "m")
                : new GenericDialogOptions { Title = "title" };
            if (explicitlyCleared)
            {
                Assert.NotNull(options.Icon);
                options.Icon = null;
            }

            var task = new DialogService().ShowGenericDialogAsync(options);
            var dialog = ShownDialog(owner);
            dialog.UpdateLayout();
            var icon = dialog.FindControl<PathIcon>("DialogIcon")!;
            var title = dialog.FindControl<TextBlock>("DialogTitle")!;
            Assert.Null(icon.Data);
            Assert.False(icon.IsVisible);
            Assert.Equal(0, title.Bounds.X);

            PressEscape(dialog);
            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    #region パス一覧

    private const string LongWindowsPath =
        @"C:\Users\sample\AppData\Roaming\SampleApplication\very-long-folder-name\another-very-long-folder-name\Setting.toml";

    private const string LongUnixPath =
        "/home/sample/.config/SampleApplication/very-long-folder-name/another-very-long-folder-name/Setting.toml";

    [Fact]
    public async Task WithoutPathItems_ThePathListIsHidden()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowErrorAsync("m");
            var dialog = ShownDialog(owner);

            Assert.False(dialog.FindControl<ItemsControl>("PathList")!.IsVisible);
            Assert.Empty(PathBlocks(dialog));

            PressEscape(dialog);
            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PathItems_AreListedSeparatelyWithTrimmingAndTheFullPathAsToolTip(bool threeButtons)
    {
        await WithMainWindow(async owner =>
        {
            DialogPathItem[] items = [new("Settings", LongWindowsPath), new("Backup", LongUnixPath)];
            var service = new DialogService();
            Task task = threeButtons
                ? service.ShowThreeButtonDialogAsync(new ThreeButtonDialogOptions { Message = "m", PathItems = items })
                : service.ShowGenericDialogAsync(new GenericDialogOptions { Message = "m", PathItems = items });
            var dialog = ShownDialog(owner);
            dialog.UpdateLayout();

            Assert.True(dialog.FindControl<ItemsControl>("PathList")!.IsVisible);
            var texts = dialog.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();
            Assert.Contains("m", texts);
            Assert.Contains("Settings", texts);
            Assert.Contains("Backup", texts);

            var blocks = PathBlocks(dialog);
            Assert.Equal([LongWindowsPath, LongUnixPath], blocks.Select(block => block.Text));
            foreach (var block in blocks)
            {
                Assert.Equal(TextWrapping.NoWrap, block.TextWrapping);
                Assert.Same(TextTrimming.PathSegmentEllipsis, block.TextTrimming);
                Assert.Equal(block.Text, ToolTip.GetTip(block));
                Assert.True(Assert.Single(block.TextLayout.TextLines).HasCollapsed);
                // パスが長くてもダイアログの内容幅は変わらない
                Assert.True(block.Bounds.Width <= 440);
            }

            PressEscape(dialog);
            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    private static List<TextBlock> PathBlocks(Window dialog)
        => dialog.GetVisualDescendants().OfType<TextBlock>().Where(block => block.Classes.Contains("qb-dialog-path")).ToList();

    #endregion

    #region MainWindowがない場合（表示不能）

    [Fact]
    public async Task WithoutAMainWindow_FileAndFolderDialogsReturnNull()
    {
        await RunInSession(async () =>
        {
            Assert.Null((Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow);
            var service = new DialogService();

            Assert.Null(await service.ShowOpenFileDialog("t"));
            Assert.Null(await service.ShowSaveFileDialog("t"));
            Assert.Null(await service.ShowSelectFolderDialog("t"));
        });
    }

    [Fact]
    public async Task WithoutAMainWindow_ChoiceDialogsReturnNull_AndThreeButtonDialogReturnsThird()
    {
        await RunInSession(async () =>
        {
            var service = new DialogService();

            Assert.Null(await service.ShowGenericDialogAsync(new GenericDialogOptions()));
            Assert.Null(await service.ShowWarningAsync("m"));
            Assert.Null(await service.ShowConfirmAsync("m"));
            Assert.Equal(ThreeButtonDialogResult.Third, await service.ShowThreeButtonDialogAsync(new ThreeButtonDialogOptions()));
        });
    }

    [Fact]
    public async Task WithoutAMainWindow_NotificationDialogsCompleteWithoutShowingAnything()
    {
        await RunInSession(async () =>
        {
            var service = new DialogService();

            await service.ShowInformationAsync("m").WaitAsync(Timeout, TestContext.Current.CancellationToken);
            await service.ShowAlertAsync("m").WaitAsync(Timeout, TestContext.Current.CancellationToken);
            await service.ShowErrorAsync("m").WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    #endregion

    #region Warningの結果（OK=true、取消・Esc・閉じる=false）

    [Fact]
    public async Task Warning_OkButtonReturnsTrue()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowWarningAsync("m");
            var dialog = ShownDialog(owner);

            ((GenericDialogViewModel)dialog.DataContext!).OkCommand.Execute(null);

            Assert.True(await task.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task Warning_CancelButtonReturnsFalse()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowWarningAsync("m");
            var dialog = ShownDialog(owner);

            ((GenericDialogViewModel)dialog.DataContext!).CancelCommand.Execute(null);

            Assert.False(await task.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task Warning_EscapeReturnsFalse()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowWarningAsync("m");
            var dialog = ShownDialog(owner);

            PressEscape(dialog);

            Assert.False(await task.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task Warning_ClosingTheWindowReturnsFalse()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowWarningAsync("m");
            var dialog = ShownDialog(owner);

            dialog.Close();

            Assert.False(await task.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task Confirm_EscapeReturnsFalse()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowConfirmAsync("m");
            var dialog = ShownDialog(owner);

            PressEscape(dialog);

            Assert.False(await task.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task Information_EscapeClosesTheDialog()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowInformationAsync("m");
            var dialog = ShownDialog(owner);

            PressEscape(dialog);

            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            Assert.False(dialog.IsVisible);
        });
    }

    #endregion

    #region タイトル

    [Fact]
    public async Task OmittedTitle_UsesTheDefaultTitleOfTheDialogType()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowErrorAsync("m");
            var dialog = ShownDialog(owner);

            Assert.Equal(DialogTextProvider.ErrorTitle(), ((GenericDialogViewModel)dialog.DataContext!).Title);

            PressEscape(dialog);
            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    [Fact]
    public async Task GivenTitle_IsShown()
    {
        await WithMainWindow(async owner =>
        {
            var task = new DialogService().ShowErrorAsync("m", "custom");
            var dialog = ShownDialog(owner);

            Assert.Equal("custom", ((GenericDialogViewModel)dialog.DataContext!).Title);

            PressEscape(dialog);
            await task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        });
    }

    #endregion
}
