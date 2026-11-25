using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using libQBAvalonia.DialogServices;

namespace libQBAvalonia.ProgressServices;

internal partial class ProgressState : ObservableObject
{
    private readonly CancellationTokenSource cancellation;
    private readonly string cancellingText;
    [ObservableProperty] private string title;
    [ObservableProperty] private string message;
    [ObservableProperty] private string? subMessage;
    [ObservableProperty] private double percent;
    [ObservableProperty] private bool isIndeterminate;
    [ObservableProperty] private bool canCancel;
    [ObservableProperty] private bool isCancelling;
    public string CancelText { get; }
    public bool IsDeterminate => !IsIndeterminate;
    public bool ShowSubMessage => !string.IsNullOrEmpty(SubMessage);
    public bool CanRequestCancel => CanCancel && !IsCancelling;
    partial void OnIsIndeterminateChanged(bool value) => OnPropertyChanged(nameof(IsDeterminate));
    partial void OnCanCancelChanged(bool value) => OnPropertyChanged(nameof(CanRequestCancel));
    partial void OnSubMessageChanged(string? value) => OnPropertyChanged(nameof(ShowSubMessage));
    partial void OnIsCancellingChanged(bool value) => OnPropertyChanged(nameof(CanRequestCancel));
    internal ProgressState(ProgressOptions options, CancellationTokenSource cancellation)
    {
        this.cancellation = cancellation;
        title = options.Title; message = options.Message; subMessage = options.SubMessage;
        isIndeterminate = options.IsIndeterminate; canCancel = options.CanCancel;
        CancelText = options.CancelButtonText ?? DialogTextProvider.CancelButtonText();
        cancellingText = options.CancellingText ?? CancelText + "…";
    }
    [RelayCommand] private void Cancel() => RequestCancel();
    internal void RequestCancel()
    {
        if (!CanRequestCancel) return;
        MarkCancelling();
        cancellation.Cancel();
    }
    internal void MarkCancelling()
    {
        if (IsCancelling) return;
        IsCancelling = true;
        SubMessage = cancellingText;
    }
    internal void Apply(ProgressUpdate update)
    {
        if (update.Percent is double value && double.IsFinite(value)) Percent = Math.Clamp(value, 0, 100);
        if (update.Message != null) Message = update.Message;
        if (update.SubMessage != null && !IsCancelling) SubMessage = update.SubMessage;
    }
}
