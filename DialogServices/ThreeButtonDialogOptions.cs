namespace libQBAvalonia.DialogServices;

public sealed class ThreeButtonDialogOptions : GenericDialogOptions
{
    public string FirstButtonText { get => OkButtonText; set => OkButtonText = value; }
    public string SecondButtonText { get => CancelButtonText; set => CancelButtonText = value; }
    public string ThirdButtonText { get; set; } = DialogTextProvider.CancelButtonText();
    public bool ShowThirdButton { get; set; } = true;
    // The list must contain each result exactly once, in display order.
    public IReadOnlyList<ThreeButtonDialogResult> ButtonOrder { get; set; } =
        [ThreeButtonDialogResult.First, ThreeButtonDialogResult.Second, ThreeButtonDialogResult.Third];
    public ThreeButtonDialogResult DefaultButton { get; set; } = ThreeButtonDialogResult.First;
}
