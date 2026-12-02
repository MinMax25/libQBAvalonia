using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using libQBAvalonia.DialogServices;
using Xunit;

namespace libQBAvalonia.Tests;

public class ThreeButtonDialogTests
{
    [Theory]
    [InlineData(ThreeButtonDialogResult.First)]
    [InlineData(ThreeButtonDialogResult.Second)]
    [InlineData(ThreeButtonDialogResult.Third)]
    public async Task EachButtonReturnsItsOwnChoice(ThreeButtonDialogResult choice)
    {
        var vm = new GenericDialogViewModel();
        vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
        switch (choice)
        {
            case ThreeButtonDialogResult.First: vm.OkCommand.Execute(null); break;
            case ThreeButtonDialogResult.Second: vm.CancelCommand.Execute(null); break;
            case ThreeButtonDialogResult.Third: vm.ThirdCommand.Execute(null); break;
        }
        vm.Dismiss();
        Assert.Equal(choice, await vm.ThreeButtonCompletionSource.Task);
    }

    [Fact]
    public async Task DismissalReturnsThirdChoiceAndDoesNotOverwriteAResult()
    {
        var vm = new GenericDialogViewModel();
        vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
        vm.Dismiss();
        vm.OkCommand.Execute(null);
        Assert.Equal(ThreeButtonDialogResult.Third, await vm.ThreeButtonCompletionSource.Task);
    }

    [Fact]
    public void InvalidOrderOrHiddenDefaultIsRejected()
    {
        var vm = new GenericDialogViewModel();
        Assert.Throws<ArgumentException>(() => vm.ConfigureThreeButtons(new ThreeButtonDialogOptions
        {
            ButtonOrder = [ThreeButtonDialogResult.First, ThreeButtonDialogResult.First, ThreeButtonDialogResult.Third]
        }));
        Assert.Throws<ArgumentException>(() => vm.ConfigureThreeButtons(new ThreeButtonDialogOptions
        {
            ShowThirdButton = false, DefaultButton = ThreeButtonDialogResult.Third
        }));
    }

    [Fact]
    public async Task DialogUsesRequestedOrderDefaultAndText()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var vm = new GenericDialogViewModel { OkButtonText = "One", CancelButtonText = "Two" };
            vm.ConfigureThreeButtons(new ThreeButtonDialogOptions
            {
                ThirdButtonText = "Three",
                ButtonOrder = [ThreeButtonDialogResult.Third, ThreeButtonDialogResult.First, ThreeButtonDialogResult.Second],
                DefaultButton = ThreeButtonDialogResult.Second
            });
            var dialog = new GenericDialog { DataContext = vm };
            dialog.Show(); Dispatcher.UIThread.RunJobs(); dialog.UpdateLayout();
            var first = dialog.FindControl<Button>("FirstChoiceButton")!;
            var second = dialog.FindControl<Button>("SecondChoiceButton")!;
            var third = dialog.FindControl<Button>("ThirdChoiceButton")!;
            Assert.True(first.IsVisible && second.IsVisible && third.IsVisible);
            Assert.Equal("One", first.Content); Assert.Equal("Two", second.Content); Assert.Equal("Three", third.Content);
            Assert.True(third.Bounds.X < first.Bounds.X && first.Bounds.X < second.Bounds.X);
            Assert.False(first.IsDefault); Assert.True(second.IsDefault); Assert.False(third.IsDefault);
            dialog.Close();
        }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task HiddenThirdButtonAndEscapeDismissSafely()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var vm = new GenericDialogViewModel();
            vm.ConfigureThreeButtons(new ThreeButtonDialogOptions { ShowThirdButton = false });
            var dialog = new GenericDialog { DataContext = vm };
            dialog.Closed += (_, _) => vm.Dismiss();
            dialog.Show(); Dispatcher.UIThread.RunJobs();
            Assert.False(dialog.FindControl<Button>("ThirdChoiceButton")!.IsVisible);
            dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null); Dispatcher.UIThread.RunJobs();
            Assert.Equal(ThreeButtonDialogResult.Third, vm.ThreeButtonCompletionSource.Task.GetAwaiter().GetResult());
            dialog.Close();
        }, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("FirstChoiceButton", ThreeButtonDialogResult.First)]
    [InlineData("SecondChoiceButton", ThreeButtonDialogResult.Second)]
    [InlineData("ThirdChoiceButton", ThreeButtonDialogResult.Third)]
    public async Task ModalButtonClickClosesAndReturnsChoice(string buttonName, ThreeButtonDialogResult expected)
    {
        var result = await HeadlessTestSession.Instance.Value.Dispatch(async () =>
        {
            var owner = new Window { Width = 800, Height = 600 };
            owner.Show();
            var vm = new GenericDialogViewModel();
            vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
            var operation = DialogService.ShowDialogAsync(owner, vm);
            Dispatcher.UIThread.RunJobs();
            var dialog = Assert.IsType<GenericDialog>(Assert.Single(owner.OwnedWindows));
            dialog.UpdateLayout();
            var button = dialog.FindControl<Button>(buttonName)!;
            var location = button.TranslatePoint(new Avalonia.Point(button.Bounds.Width / 2, button.Bounds.Height / 2), dialog)!.Value;
            dialog.MouseDown(location, MouseButton.Left, RawInputModifiers.None);
            dialog.MouseUp(location, MouseButton.Left, RawInputModifiers.None);
            await operation.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(dialog.IsVisible);
            owner.Close();
            return await vm.ThreeButtonCompletionSource.Task;
        }, TestContext.Current.CancellationToken);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(ThreeButtonDialogResult.First)]
    [InlineData(ThreeButtonDialogResult.Second)]
    [InlineData(ThreeButtonDialogResult.Third)]
    public async Task EnterActivatesConfiguredDefault(ThreeButtonDialogResult expected)
    {
        var result = await HeadlessTestSession.Instance.Value.Dispatch(async () =>
        {
            var owner = new Window { Width = 800, Height = 600 }; owner.Show();
            var vm = new GenericDialogViewModel(); vm.ConfigureThreeButtons(new ThreeButtonDialogOptions { DefaultButton = expected });
            var operation = DialogService.ShowDialogAsync(owner, vm); Dispatcher.UIThread.RunJobs();
            var dialog = Assert.IsType<GenericDialog>(Assert.Single(owner.OwnedWindows));
            dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await operation.WaitAsync(TimeSpan.FromSeconds(3)); owner.Close();
            return await vm.ThreeButtonCompletionSource.Task;
        }, TestContext.Current.CancellationToken);
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(true, "#ff292d33")]
    [InlineData(false, "#ffffffff")]
    public async Task DialogUsesExistingThemeBackground(bool dark, string expected)
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var vm = new GenericDialogViewModel(); vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
            var dialog = new GenericDialog { DataContext = vm, RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light };
            dialog.Show(); Dispatcher.UIThread.RunJobs();
            Assert.Equal(Color.Parse(expected), Assert.IsAssignableFrom<ISolidColorBrush>(dialog.Background).Color);
            Assert.True(dialog.FindControl<Button>("ThirdChoiceButton")!.IsEffectivelyVisible);
            dialog.Close();
        }, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExistingOneAndTwoButtonDialogsKeepTheirVisibility(bool showCancel)
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var vm = new GenericDialogViewModel { ShowCancel = showCancel };
            var dialog = new GenericDialog { DataContext = vm }; dialog.Show(); Dispatcher.UIThread.RunJobs();
            var buttons = dialog.GetVisualDescendants().OfType<Button>().Where(x => x.IsEffectivelyVisible).ToArray();
            Assert.Equal(showCancel ? 2 : 1, buttons.Length);
            Assert.Single(buttons, x => x.IsDefault);
            dialog.Close();
        }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ModalEscapeClosesAndReturnsThirdChoice()
    {
        var result = await HeadlessTestSession.Instance.Value.Dispatch(async () =>
        {
            var owner = new Window { Width = 800, Height = 600 }; owner.Show();
            var vm = new GenericDialogViewModel(); vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
            var operation = DialogService.ShowDialogAsync(owner, vm); Dispatcher.UIThread.RunJobs();
            var dialog = Assert.IsType<GenericDialog>(Assert.Single(owner.OwnedWindows));
            dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            await operation.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.False(dialog.IsVisible); owner.Close();
            return await vm.ThreeButtonCompletionSource.Task;
        }, TestContext.Current.CancellationToken);
        Assert.Equal(ThreeButtonDialogResult.Third, result);
    }

    [Fact]
    public async Task ModalWindowCloseReturnsThirdChoice()
    {
        var result = await HeadlessTestSession.Instance.Value.Dispatch(async () =>
        {
            var owner = new Window { Width = 800, Height = 600 }; owner.Show();
            var vm = new GenericDialogViewModel(); vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
            var operation = DialogService.ShowDialogAsync(owner, vm); Dispatcher.UIThread.RunJobs();
            var dialog = Assert.IsType<GenericDialog>(Assert.Single(owner.OwnedWindows)); dialog.Close();
            await operation.WaitAsync(TimeSpan.FromSeconds(3)); owner.Close();
            return await vm.ThreeButtonCompletionSource.Task;
        }, TestContext.Current.CancellationToken);
        Assert.Equal(ThreeButtonDialogResult.Third, result);
    }

    [Fact]
    public async Task WindowCloseDismissesAsThirdChoice()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var vm = new GenericDialogViewModel();
            vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
            var dialog = new GenericDialog { DataContext = vm };
            dialog.Closed += (_, _) => vm.Dismiss();
            dialog.Show(); dialog.Close();
            Assert.Equal(ThreeButtonDialogResult.Third, vm.ThreeButtonCompletionSource.Task.GetAwaiter().GetResult());
        }, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(ThreeButtonDialogResult.First)]
    [InlineData(ThreeButtonDialogResult.Second)]
    [InlineData(ThreeButtonDialogResult.Third)]
    [InlineData(null)]
    public async Task ThreeButtonDialogPreservesChoiceAndTreatsDismissalAsThird(ThreeButtonDialogResult? choice)
    {
        var vm = new GenericDialogViewModel();
        vm.ConfigureThreeButtons(new ThreeButtonDialogOptions
        {
            ButtonOrder = [ThreeButtonDialogResult.Second, ThreeButtonDialogResult.First, ThreeButtonDialogResult.Third],
            DefaultButton = ThreeButtonDialogResult.First
        });

        Assert.Equal(1, vm.FirstButtonColumn);
        Assert.True(vm.FirstButtonIsDefault);
        switch (choice)
        {
            case ThreeButtonDialogResult.First:
                vm.OkCommand.Execute(null);
                break;
            case ThreeButtonDialogResult.Second:
                vm.CancelCommand.Execute(null);
                break;
            case ThreeButtonDialogResult.Third:
                vm.ThirdCommand.Execute(null);
                break;
            default:
                vm.Dismiss();
                break;
        }

        Assert.Equal(choice ?? ThreeButtonDialogResult.Third, await vm.ThreeButtonCompletionSource.Task);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EscapeAndWindowCloseDismissTheHostedDialog(bool pressEscape)
    {
        var result = await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var owner = new Window();
            owner.Show();
            try
            {
                var vm = new GenericDialogViewModel();
                vm.ConfigureThreeButtons(new ThreeButtonDialogOptions());
                _ = DialogService.ShowDialogAsync(owner, vm);
                var dialog = Assert.IsType<GenericDialog>(Assert.Single(owner.OwnedWindows));

                if (pressEscape)
                {
                    dialog.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                }
                else
                {
                    dialog.Close();
                }

                Assert.True(vm.ThreeButtonCompletionSource.Task.IsCompletedSuccessfully);
                if (dialog.IsVisible)
                {
                    dialog.Close();
                }

                return vm.ThreeButtonCompletionSource.Task;
            }
            finally
            {
                owner.Close();
            }
        }, TestContext.Current.CancellationToken);
        Assert.Equal(ThreeButtonDialogResult.Third, result);
    }
}
