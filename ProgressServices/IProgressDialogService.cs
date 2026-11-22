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

public sealed record ProgressUpdate(double? Percent = null, string? Message = null, string? SubMessage = null);

public interface IProgressDialogService
{
    Task RunAsync(Window owner, ProgressOptions options, Func<IProgress<ProgressUpdate>, CancellationToken, Task> operation, CancellationToken cancellationToken = default);
}
