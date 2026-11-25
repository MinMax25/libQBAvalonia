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

        public string Result { get; set; } = "result";

        public void ReceiveParameter(object parameter)
        {
            ParameterReceived = true;
            ReceivedParameter = parameter;
        }

        public string GetResult() => Result;
    }

    private sealed class PlainViewModel
    {
    }

    private sealed class DictionaryServiceProvider(params object[] services) : IServiceProvider
    {
        public object? GetService(Type serviceType) => services.FirstOrDefault(serviceType.IsInstanceOfType);
    }

    private static Task RunInSession(Func<Task> body)
        => HeadlessTestSession.Instance.Value.Dispatch(body, TestContext.Current.CancellationToken);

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
