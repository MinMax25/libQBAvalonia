using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using libQBAvalonia.ProgressServices;
using Xunit;

namespace libQBAvalonia.Tests;

public class ProgressDialogServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private sealed class OwnerParts
    {
        public required Window Window { get; init; }

        public required Button Sibling { get; init; }

        public required ProgressOverlayHost Host { get; init; }
    }

    // ProgressOverlayHostは、READMEのとおり根のPanelの最後の子として置く
    private static OwnerParts CreateOwner(bool withHost = true)
    {
        var sibling = new Button { Content = "sibling" };
        var host = new ProgressOverlayHost();
        var root = new Grid { Children = { sibling } };
        if (withHost)
        {
            root.Children.Add(host);
        }

        var window = new Window { Width = 800, Height = 600, Content = root };
        window.Show();
        return new OwnerParts { Window = window, Sibling = sibling, Host = host };
    }

    private static ProgressState FindState(Control container)
    {
        var view = container.GetVisualDescendants().OfType<ProgressView>().Single();
        return Assert.IsType<ProgressState>(view.DataContext);
    }

    private static Task RunInSession(Func<Task> body)
        => HeadlessTestSession.Instance.Value.Dispatch(body, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Overlay_DisablesSiblingsWhileRunning_AndRestoresThemAfterwards()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner();
            owner.Sibling.IsEnabled = true;
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var service = new ProgressDialogService();

            var run = service.RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Overlay, Title = "t", Message = "m" },
                async (_, _) =>
                {
                    started.SetResult();
                    await gate.Task;
                },
                TestContext.Current.CancellationToken);
            await started.Task.WaitAsync(Timeout);

            Assert.True(owner.Host.IsVisible);
            Assert.False(owner.Sibling.IsEnabled);
            Assert.Equal("m", FindState(owner.Host).Message);

            gate.SetResult();
            await run.WaitAsync(Timeout);

            Assert.False(owner.Host.IsVisible);
            Assert.Null(owner.Host.Content);
            Assert.True(owner.Sibling.IsEnabled);
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task Overlay_DoesNotEnableASiblingThatWasDisabledBefore()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner();
            owner.Sibling.IsEnabled = false;

            await new ProgressDialogService().RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Overlay },
                (_, _) => Task.CompletedTask, TestContext.Current.CancellationToken).WaitAsync(Timeout);

            Assert.False(owner.Sibling.IsEnabled);
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task Overlay_ReportedProgressIsReflectedInTheState()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner();
            var reported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var run = new ProgressDialogService().RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Overlay, Message = "start" },
                async (progress, _) =>
                {
                    progress.Report(new ProgressUpdate(40, "working", "2/5"));
                    reported.SetResult();
                    await gate.Task;
                },
                TestContext.Current.CancellationToken);
            await reported.Task.WaitAsync(Timeout);
            Dispatcher.UIThread.RunJobs();

            var state = FindState(owner.Host);
            Assert.Equal(40, state.Percent);
            Assert.Equal("working", state.Message);
            Assert.Equal("2/5", state.SubMessage);

            gate.SetResult();
            await run.WaitAsync(Timeout);
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task ExternalCancellation_ReachesTheOperation_AndTheOwnerIsReleased()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner();
            using var external = new CancellationTokenSource();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var service = new ProgressDialogService();

            var run = service.RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Overlay, CanCancel = true },
                async (_, token) =>
                {
                    started.SetResult();
                    await Task.Delay(System.Threading.Timeout.Infinite, token);
                },
                external.Token);
            await started.Task.WaitAsync(Timeout);

            external.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Timeout, TestContext.Current.CancellationToken));
            Assert.True(owner.Sibling.IsEnabled);
            Assert.False(owner.Host.IsVisible);

            // キャンセル後も同じownerで再実行できる
            await service.RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Overlay },
                (_, _) => Task.CompletedTask, TestContext.Current.CancellationToken).WaitAsync(Timeout);
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task OperationException_Propagates_AndTheOwnerIsRestored()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner();

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new ProgressDialogService().RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Overlay },
                (_, _) => throw new InvalidOperationException("boom"), TestContext.Current.CancellationToken).WaitAsync(Timeout, TestContext.Current.CancellationToken));

            Assert.Equal("boom", ex.Message);
            Assert.True(owner.Sibling.IsEnabled);
            Assert.False(owner.Host.IsVisible);
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task SecondRunOnTheSameOwner_IsRejectedWhileTheFirstIsActive_AndAllowedAfterwards()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner();
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var service = new ProgressDialogService();
            var options = new ProgressOptions { Presentation = ProgressPresentation.Overlay };

            var first = service.RunAsync(owner.Window, options, async (_, _) =>
            {
                started.SetResult();
                await gate.Task;
            }, TestContext.Current.CancellationToken);
            await started.Task.WaitAsync(Timeout);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RunAsync(owner.Window, options, (_, _) => Task.CompletedTask, TestContext.Current.CancellationToken));

            gate.SetResult();
            await first.WaitAsync(Timeout);
            await service.RunAsync(owner.Window, options, (_, _) => Task.CompletedTask, TestContext.Current.CancellationToken).WaitAsync(Timeout);
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task NullOwner_IsRejected()
    {
        await RunInSession(async () =>
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() => new ProgressDialogService().RunAsync(
                null!,
                new ProgressOptions(),
                (_, _) => Task.CompletedTask,
                TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task OwnerThatIsNotVisible_IsRejected()
    {
        await RunInSession(async () =>
        {
            var owner = new Window();

            await Assert.ThrowsAsync<InvalidOperationException>(() => new ProgressDialogService().RunAsync(
                owner,
                new ProgressOptions { Presentation = ProgressPresentation.Modal },
                (_, _) => Task.CompletedTask, TestContext.Current.CancellationToken));
        });
    }

    [Fact]
    public async Task Overlay_WithoutAHost_IsRejected_AndDoesNotLeaveTheOwnerLocked()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner(withHost: false);
            var service = new ProgressDialogService();

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Overlay },
                (_, _) => Task.CompletedTask, TestContext.Current.CancellationToken));

            // 失敗後も同じownerでModal表示を実行できる
            await service.RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Modal },
                (_, _) => Task.CompletedTask, TestContext.Current.CancellationToken).WaitAsync(Timeout);
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task Modal_ShowsAnOwnedWindowWhileRunning_AndClosesItAfterwards()
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner(withHost: false);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            var run = new ProgressDialogService().RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Modal, Message = "modal" },
                async (_, _) =>
                {
                    started.SetResult();
                    await gate.Task;
                },
                TestContext.Current.CancellationToken);
            await started.Task.WaitAsync(Timeout);

            var dialog = Assert.Single(owner.Window.OwnedWindows);
            Assert.True(dialog.IsVisible);
            Assert.Equal("modal", FindState(dialog).Message);

            gate.SetResult();
            await run.WaitAsync(Timeout);

            Assert.False(dialog.IsVisible);
            Assert.Empty(owner.Window.OwnedWindows);
            owner.Window.Close();
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Modal_EscapeRequestsCancellationOnlyWhenCancellable(bool canCancel)
    {
        await RunInSession(async () =>
        {
            var owner = CreateOwner(withHost: false);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var cancelled = false;

            var run = new ProgressDialogService().RunAsync(
                owner.Window,
                new ProgressOptions { Presentation = ProgressPresentation.Modal, CanCancel = canCancel },
                async (_, token) =>
                {
                    started.SetResult();
                    await gate.Task;
                    cancelled = token.IsCancellationRequested;
                },
                TestContext.Current.CancellationToken);
            await started.Task.WaitAsync(Timeout);
            var dialog = Assert.Single(owner.Window.OwnedWindows);

            dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(canCancel, FindState(dialog).IsCancelling);
            gate.SetResult();
            await run.WaitAsync(Timeout);
            Assert.Equal(canCancel, cancelled);
            owner.Window.Close();
        });
    }
}
