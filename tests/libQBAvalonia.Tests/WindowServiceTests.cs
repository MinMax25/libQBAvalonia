using Avalonia.Controls;
using libQBAvalonia.WindowServices;
using Xunit;

namespace libQBAvalonia.Tests;

public class WindowServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private sealed class TestWindow : Window
    {
    }

    private sealed class TestViewModel : IParameterReceiver, IResultProvider<string>
    {
        public object? ReceivedParameter { get; private set; }

        public bool ParameterReceived { get; private set; }

        public string? Result { get; set; } = "result";

        public void ReceiveParameter(object? parameter)
        {
            ParameterReceived = true;
            ReceivedParameter = parameter;
        }

        public string? GetResult() => Result;
    }

    private sealed class PlainViewModel
    {
    }

    private sealed class NumberViewModel : IResultProvider<int>
    {
        public int GetResult() => 7;
    }

    private sealed class DictionaryServiceProvider(params object[] services) : IServiceProvider
    {
        public object? GetService(Type serviceType) => services.FirstOrDefault(serviceType.IsInstanceOfType);
    }

    private static Task RunInSession(Func<Task> body)
        // Func<Task>をそのまま渡すと内側のTaskが待たれないため、値を返す形にして完了まで待つ
        => HeadlessTestSession.Instance.Value.Dispatch(async () => { await body(); return true; }, TestContext.Current.CancellationToken);

    [Fact]
    public void Constructor_RejectsANullServiceProvider()
    {
        Assert.Throws<ArgumentNullException>(() => new WindowService(null!));
    }

    [Fact]
    public async Task ShowWindowAsync_ThrowsWhenTheViewModelCannotBeResolved()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();
            owner.Show();
            var service = new WindowService(new DictionaryServiceProvider());

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ShowWindowAsync<TestWindow, TestViewModel>(owner: owner));
            Assert.Empty(owner.OwnedWindows);
            owner.Close();
        });
    }

    [Fact]
    public async Task ShowWindowWithCallbackAsync_SetsTheViewModel_PassesTheParameter_AndReturnsTheResultAfterClosing()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();
            owner.Show();
            var viewModel = new TestViewModel { Result = "chosen" };
            var service = new WindowService(new DictionaryServiceProvider(viewModel));
            string? received = null;

            var operation = service.ShowWindowWithCallbackAsync<TestWindow, TestViewModel, string>(
                parameter: "param",
                owner: owner,
                resultCallback: result => received = result);

            var window = Assert.IsType<TestWindow>(Assert.Single(owner.OwnedWindows));
            Assert.Same(viewModel, window.DataContext);
            Assert.True(viewModel.ParameterReceived);
            Assert.Equal("param", viewModel.ReceivedParameter);
            Assert.Null(received);

            window.Close();
            await operation.WaitAsync(Timeout, TestContext.Current.CancellationToken);

            Assert.Equal("chosen", received);
            owner.Close();
        });
    }

    [Fact]
    public async Task ShowWindowWithCallbackAsync_WithoutCallback_CompletesAfterClosing()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();
            owner.Show();
            var service = new WindowService(new DictionaryServiceProvider(new PlainViewModel()));

            var operation = service.ShowWindowWithCallbackAsync<TestWindow, PlainViewModel, string>(owner: owner);
            var window = Assert.Single(owner.OwnedWindows);
            Assert.False(operation.IsCompleted);

            window.Close();
            await operation.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            owner.Close();
        });
    }

    [Fact]
    public async Task ViewModelWithoutResultProvider_PassesTheDefaultResultToTheCallback()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();
            owner.Show();
            var service = new WindowService(new DictionaryServiceProvider(new PlainViewModel()));
            string? received = "unset";

            var operation = service.ShowWindowWithCallbackAsync<TestWindow, PlainViewModel, string>(
                owner: owner,
                resultCallback: result => received = result);
            Assert.Single(owner.OwnedWindows).Close();
            await operation.WaitAsync(Timeout, TestContext.Current.CancellationToken);

            Assert.Null(received);
            owner.Close();
        });
    }

    [Fact]
    public async Task ProviderReturningNull_PassesNullToTheCallback()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();
            owner.Show();
            var viewModel = new TestViewModel { Result = null };
            var service = new WindowService(new DictionaryServiceProvider(viewModel));
            string? received = "unset";

            var operation = service.ShowWindowWithCallbackAsync<TestWindow, TestViewModel, string>(
                owner: owner,
                resultCallback: result => received = result);
            Assert.Single(owner.OwnedWindows).Close();
            await operation.WaitAsync(Timeout, TestContext.Current.CancellationToken);

            Assert.Null(received);
            owner.Close();
        });
    }

    [Fact]
    public async Task ValueTypeResult_IsPassedAsIs_AndDefaultWhenTheViewModelProvidesNone()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();
            owner.Show();
            var received = -1;

            var provided = new WindowService(new DictionaryServiceProvider(new NumberViewModel()))
                .ShowWindowWithCallbackAsync<TestWindow, NumberViewModel, int>(owner: owner, resultCallback: r => received = r);
            Assert.Single(owner.OwnedWindows).Close();
            await provided.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            Assert.Equal(7, received);

            // 結果を提供しないVMでは、値型のdefault(0)が渡る。提供された0と区別できない
            var none = new WindowService(new DictionaryServiceProvider(new PlainViewModel()))
                .ShowWindowWithCallbackAsync<TestWindow, PlainViewModel, int>(owner: owner, resultCallback: r => received = r);
            Assert.Single(owner.OwnedWindows).Close();
            await none.WaitAsync(Timeout, TestContext.Current.CancellationToken);
            Assert.Equal(0, received);
            owner.Close();
        });
    }

    [Fact]
    public async Task ParameterIsNullByDefault_AndStillReachesTheReceiver()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();
            owner.Show();
            var viewModel = new TestViewModel();
            var service = new WindowService(new DictionaryServiceProvider(viewModel));

            var operation = service.ShowWindowAsync<TestWindow, TestViewModel>(owner: owner);
            Assert.Single(owner.OwnedWindows).Close();
            await operation.WaitAsync(Timeout, TestContext.Current.CancellationToken);

            Assert.True(viewModel.ParameterReceived);
            Assert.Null(viewModel.ReceivedParameter);
            owner.Close();
        });
    }

    [Fact]
    public async Task WithoutAnOwnerAndWithoutAMainWindow_ThrowsInvalidOperationException()
    {
        await RunInSession(async () =>
        {
            Assert.Null((Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow);
            var service = new WindowService(new DictionaryServiceProvider(new PlainViewModel()));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ShowWindowAsync<TestWindow, PlainViewModel>());
        });
    }

    [Fact]
    public async Task CloseWindow_ClosesTheGivenWindow()
    {
        await RunInSession(() =>
        {
            var window = new Window();
            window.Show();

            new WindowService(new DictionaryServiceProvider()).CloseWindow(window);

            Assert.False(window.IsVisible);
            return Task.CompletedTask;
        });
    }
}
