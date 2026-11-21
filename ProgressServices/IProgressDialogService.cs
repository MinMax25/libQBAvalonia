using Avalonia.Controls;

namespace libQBAvalonia.ProgressServices;

public enum ProgressPresentation { Overlay, Modal }

public sealed class ProgressOptions
{
    public ProgressPresentation Presentation { get; set; }
    public string Title { get; set; } = "Progress";
    public string Message { get; set; } = "";
    public string? SubMessage { get; set; }
    public bool IsIndeterminate { get; set; }
    public bool CanCancel { get; set; }
    public string? CancelButtonText { get; set; }
    public string? CancellingText { get; set; }
}

/// <summary>Null properties leave the corresponding value unchanged. Values are clamped to 0..100.</summary>
public sealed record ProgressUpdate(double? Percent = null, string? Message = null, string? SubMessage = null);

public interface IProgressDialogService
{
    /// <summary>Runs work off the UI thread. Cancellation and failures propagate after the UI is closed.
    /// At most one operation may run for an owner; a second call throws InvalidOperationException.</summary>
    Task RunAsync(Window owner, ProgressOptions options, Func<IProgress<ProgressUpdate>, CancellationToken, Task> operation, CancellationToken cancellationToken = default);
}
