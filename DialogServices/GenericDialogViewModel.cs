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
    [ObservableProperty] private bool isThreeChoice;
    [ObservableProperty] private bool showThirdButton = true;
    [ObservableProperty] private string thirdButtonText = DialogTextProvider.CancelButtonText();
    [ObservableProperty] private int firstButtonColumn;
    [ObservableProperty] private int secondButtonColumn = 1;
    [ObservableProperty] private int thirdButtonColumn = 2;
    [ObservableProperty] private bool firstButtonIsDefault = true;
    [ObservableProperty] private bool secondButtonIsDefault;
    [ObservableProperty] private bool thirdButtonIsDefault;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPathItems))]
    private IReadOnlyList<DialogPathItem> pathItems = [];

    public bool HasPathItems => PathItems.Count > 0;

    public TaskCompletionSource<bool?> CompletionSource { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal bool CloseResult { get; set; }

    internal TaskCompletionSource<ThreeButtonDialogResult> ThreeButtonCompletionSource { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal void Dismiss() => Complete(CloseResult, ThreeButtonDialogResult.Third);

    [RelayCommand]
    private void Ok() => Complete(true, ThreeButtonDialogResult.First);

    [RelayCommand]
    private void Cancel() => Complete(false, ThreeButtonDialogResult.Second);

    [RelayCommand]
    private void Third() => Complete(null, ThreeButtonDialogResult.Third);

    private void Complete(bool? legacyResult, ThreeButtonDialogResult result)
    {
        if (CompletionSource.TrySetResult(legacyResult))
        {
            ThreeButtonCompletionSource.TrySetResult(result);
        }
    }

    internal void ConfigureThreeButtons(ThreeButtonDialogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var order = options.ButtonOrder?.ToArray() ?? throw new ArgumentException("Button order is required.", nameof(options));
        if (order.Length != 3 || order.Distinct().Count() != 3 ||
            order.Any(button => !Enum.IsDefined(button)) || !Enum.IsDefined(options.DefaultButton) ||
            (!options.ShowThirdButton && options.DefaultButton == ThreeButtonDialogResult.Third))
        {
            throw new ArgumentException("Button order must contain each choice once and the default button must be visible.", nameof(options));
        }

        IsThreeChoice = true;
        ShowThirdButton = options.ShowThirdButton;
        ThirdButtonText = options.ThirdButtonText;
        FirstButtonColumn = Array.IndexOf(order, ThreeButtonDialogResult.First);
        SecondButtonColumn = Array.IndexOf(order, ThreeButtonDialogResult.Second);
        ThirdButtonColumn = Array.IndexOf(order, ThreeButtonDialogResult.Third);
        FirstButtonIsDefault = options.DefaultButton == ThreeButtonDialogResult.First;
        SecondButtonIsDefault = options.DefaultButton == ThreeButtonDialogResult.Second;
        ThirdButtonIsDefault = options.DefaultButton == ThreeButtonDialogResult.Third;
    }
}
