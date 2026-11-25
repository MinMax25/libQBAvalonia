using libQBAvalonia.ProgressServices;
using Xunit;

namespace libQBAvalonia.Tests;

public class ProgressStateTests
{
    [Fact]
    public void UpdatesClampValuesAndPreserveUnspecifiedText()
    {
        using var cts = new CancellationTokenSource();
        var state = new ProgressState(new ProgressOptions { Message = "first", SubMessage = "detail" }, cts);
        state.Apply(new ProgressUpdate(150, "next"));
        Assert.Equal(100, state.Percent);
        Assert.Equal("next", state.Message);
        Assert.Equal("detail", state.SubMessage);
        state.Apply(new ProgressUpdate(-1));
        Assert.Equal(0, state.Percent);
        state.Apply(new ProgressUpdate(double.NaN));
        Assert.Equal(0, state.Percent);
    }

    [Fact]
    public void CancellationIsRequestedOnlyOnceAndProgressCannotOverwriteStatus()
    {
        using var cts = new CancellationTokenSource();
        var count = 0;
        using var registration = cts.Token.Register(() => count++);
        var state = new ProgressState(new ProgressOptions { CanCancel = true, CancellingText = "Stopping" }, cts);
        state.RequestCancel();
        state.RequestCancel();
        state.Apply(new ProgressUpdate(SubMessage: "working"));
        Assert.True(cts.IsCancellationRequested);
        Assert.True(state.IsCancelling);
        Assert.False(state.CanRequestCancel);
        Assert.Equal("Stopping", state.SubMessage);
        Assert.Equal(1, count);
    }

    [Fact]
    public void NonCancellableOperationDoesNotRequestCancellation()
    {
        using var cts = new CancellationTokenSource();
        var state = new ProgressState(new ProgressOptions { CanCancel = false }, cts);
        state.RequestCancel();
        Assert.False(cts.IsCancellationRequested);
        Assert.False(state.IsCancelling);
    }

    [Fact]
    public void ChangingModesRaisesDependentNotifications()
    {
        using var cts = new CancellationTokenSource();
        var state = new ProgressState(new ProgressOptions(), cts);
        var changes = new List<string?>();
        state.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        state.IsIndeterminate = true;
        state.CanCancel = true;
        Assert.False(state.IsDeterminate);
        Assert.True(state.CanRequestCancel);
        Assert.Contains(nameof(state.IsDeterminate), changes);
        Assert.Contains(nameof(state.CanRequestCancel), changes);
    }
    [Fact]
    public void ExternalCancellationStatusDoesNotRequestCancellationAgain()
    {
        using var cts = new CancellationTokenSource();
        var state = new ProgressState(new ProgressOptions { CanCancel = false, CancellingText = "Stopping" }, cts);
        state.MarkCancelling();
        state.Apply(new ProgressUpdate(SubMessage: "Working"));
        Assert.False(cts.IsCancellationRequested);
        Assert.True(state.IsCancelling);
        Assert.Equal("Stopping", state.SubMessage);
    }
}
