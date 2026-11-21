using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;

namespace libQBAvalonia.DialogServices;

public partial class GenericDialogViewModel
    : ObservableObject
{
    [ObservableProperty] private string title = "";
    [ObservableProperty] private string message = "";
    [ObservableProperty] private MaterialIconKind iconKind;
    [ObservableProperty] private IBrush iconColor = Brushes.Gray;
    [ObservableProperty] private string okButtonText = DialogTextProvider.OkButtonText();
    [ObservableProperty] private string cancelButtonText = DialogTextProvider.CancelButtonText();
    [ObservableProperty] private bool showCancel = true;

    public TaskCompletionSource<bool?> CompletionSource { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal bool CloseResult { get; set; }

    internal void Dismiss() => CompletionSource.TrySetResult(CloseResult);

    [RelayCommand]
    private void Ok() => CompletionSource.TrySetResult(true);

    [RelayCommand]
    private void Cancel() => CompletionSource.TrySetResult(false);
}
