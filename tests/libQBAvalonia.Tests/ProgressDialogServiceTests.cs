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
        // Func<Task>をそのまま渡すと内側のTaskが待たれないため、値を返す形にして完了まで待つ
        => HeadlessTestSession.Instance.Value.Dispatch(async () => { await body(); return true; }, TestContext.Current.CancellationToken);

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

    public enum Ending { Completed, Canceled, Failed }

    // 非同期コマンドの開始ボタンと同じく、実行中は無効でRunAsyncの完了後に有効になるボタンを用意する。
    // ボタンはOverlayが直接無効化しないよう、Panelの内側に置く
    private static async Task<(OwnerParts Owner, Button Start, Button Other)> RunWithDisabledStartButton(
        ProgressPresentation presentation, Ending ending = Ending.Completed, ProgressDialogService? service = null)
    {
        var owner = CreateOwner();
        var start = new Button { Content = "start" };
        var other = new Button { Content = "other" };
        ((Grid)owner.Window.Content!).Children.Insert(0, new StackPanel { Children = { start, other } });
        Dispatcher.UIThread.RunJobs();
        Assert.True(start.Focus());

        await RunDisabling(owner, start, presentation, ending, service ?? new ProgressDialogService());
        return (owner, start, other);
    }

    private static async Task RunDisabling(OwnerParts owner, Button start, ProgressPresentation presentation, Ending ending, ProgressDialogService service)
    {
        using var external = new CancellationTokenSource();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var run = service.RunAsync(
            owner.Window,
            new ProgressOptions { Presentation = presentation, CanCancel = true },
            async (_, token) =>
            {
                started.SetResult();
                await gate.Task.WaitAsync(token);
                if (ending == Ending.Failed) throw new InvalidOperationException("boom");
            },
            external.Token);
        await started.Task.WaitAsync(Timeout);
        start.IsEnabled = false;

        if (ending == Ending.Canceled) external.Cancel();
        else gate.SetResult();

        if (ending == Ending.Completed) await run.WaitAsync(Timeout);
        else if (ending == Ending.Canceled) await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Timeout));
        else await Assert.ThrowsAsync<InvalidOperationException>(() => run.WaitAsync(Timeout));
        Dispatcher.UIThread.RunJobs();
    }

    private static object? Focused(Window window) => window.FocusManager?.GetFocusedElement();

    [Theory]
    [InlineData(ProgressPresentation.Overlay, Ending.Completed)]
    [InlineData(ProgressPresentation.Overlay, Ending.Canceled)]
    [InlineData(ProgressPresentation.Overlay, Ending.Failed)]
    [InlineData(ProgressPresentation.Modal, Ending.Completed)]
    [InlineData(ProgressPresentation.Modal, Ending.Canceled)]
    [InlineData(ProgressPresentation.Modal, Ending.Failed)]
    public async Task FocusIsRestoredOnce_WhenTheDisabledTargetBecomesEnabled(ProgressPresentation presentation, Ending ending)
    {
        await RunInSession(async () =>
        {
            var (owner, start, other) = await RunWithDisabledStartButton(presentation, ending);
            Assert.True(PendingFocusRestore.IsPending(owner.Window));
            Assert.NotSame(start, Focused(owner.Window));

            start.IsEnabled = true;

            Assert.Same(start, Focused(owner.Window));
            Assert.False(PendingFocusRestore.IsPending(owner.Window));

            // 購読は解除済みで、再び有効になってもフォーカスを奪わない
            other.Focus();
            start.IsEnabled = false;
            start.IsEnabled = true;
            Assert.Same(other, Focused(owner.Window));
            owner.Window.Close();
        });
    }

    [Theory]
    [InlineData(ProgressPresentation.Overlay)]
    [InlineData(ProgressPresentation.Modal)]
    public async Task FocusIsNotStolen_AfterTheUserMovesIt(ProgressPresentation presentation)
    {
        await RunInSession(async () =>
        {
            var (owner, start, other) = await RunWithDisabledStartButton(presentation);

            Assert.True(other.Focus());

            Assert.False(PendingFocusRestore.IsPending(owner.Window));
            start.IsEnabled = true;
            Assert.Same(other, Focused(owner.Window));
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task PendingFocusRestore_IsCanceledByAPointerPress()
    {
        await RunInSession(async () =>
        {
            var (owner, start, _) = await RunWithDisabledStartButton(ProgressPresentation.Overlay);

            owner.Window.MouseDown(new Avalonia.Point(700, 500), MouseButton.Left);

            Assert.False(PendingFocusRestore.IsPending(owner.Window));
            start.IsEnabled = true;
            Assert.NotSame(start, Focused(owner.Window));
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task PendingFocusRestore_IsCanceledWhenTheTargetIsRemoved()
    {
        await RunInSession(async () =>
        {
            var (owner, start, _) = await RunWithDisabledStartButton(ProgressPresentation.Overlay);

            ((Panel)start.Parent!).Children.Remove(start);

            Assert.False(PendingFocusRestore.IsPending(owner.Window));
            owner.Window.Close();
        });
    }

    [Fact]
    public async Task PendingFocusRestore_IsReleasedWhenTheOwnerCloses()
    {
        await RunInSession(async () =>
        {
            var (owner, _, _) = await RunWithDisabledStartButton(ProgressPresentation.Modal);

            owner.Window.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.False(PendingFocusRestore.IsPending(owner.Window));
        });
    }

    [Theory]
    [InlineData(ProgressPresentation.Overlay)]
    [InlineData(ProgressPresentation.Modal)]
    public async Task ConsecutiveRuns_KeepTheOriginalFocusTarget(ProgressPresentation presentation)
    {
        await RunInSession(async () =>
        {
            var service = new ProgressDialogService();
            var (owner, start, _) = await RunWithDisabledStartButton(presentation, service: service);

            await RunDisabling(owner, start, presentation, Ending.Completed, service);
            start.IsEnabled = true;

            Assert.Same(start, Focused(owner.Window));
            Assert.False(PendingFocusRestore.IsPending(owner.Window));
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
