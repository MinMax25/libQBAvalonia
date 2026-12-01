using Avalonia.Media;
using Material.Icons;

namespace libQBAvalonia.DialogServices;

public class GenericDialogOptions
{
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public MaterialIconKind IconKind { get; set; }
    public IBrush IconColor { get; set; } = Brushes.Gray;
    public string OkButtonText { get; set; } = DialogTextProvider.OkButtonText();
    public string CancelButtonText { get; set; } = DialogTextProvider.CancelButtonText();
    public bool ShowCancelButton { get; set; } = false;
    // 本文の下に一覧表示するパス。空なら本文だけを表示する
    public IReadOnlyList<DialogPathItem> PathItems { get; set; } = [];

    public static GenericDialogOptions Create(DialogType type, string message, string? title = null)
    {
        return type switch
        {
            DialogType.Information => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.InformationTitle(),
                Message = message,
                IconKind = MaterialIconKind.InformationOutline,
                IconColor = Brushes.SkyBlue
            },
            DialogType.Alert => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.WarningTitle(),
                Message = message,
                IconKind = MaterialIconKind.BellAlertOutline,
                IconColor = Brushes.Orange,
            },
            DialogType.Warning => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.WarningTitle(),
                Message = message,
                IconKind = MaterialIconKind.ShieldAlertOutline,
                IconColor = Brushes.Orange,
                ShowCancelButton = true
            },
            DialogType.Error => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.ErrorTitle(),
                Message = message,
                IconKind = MaterialIconKind.CloseCircleOutline,
                IconColor = Brushes.Red
            },
            DialogType.Confirm => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.ConfirmTitle(),
                Message = message,
                IconKind = MaterialIconKind.HelpCircleOutline,
                IconColor = Brushes.DodgerBlue,
                OkButtonText = DialogTextProvider.YesButtonText(),
                CancelButtonText = DialogTextProvider.NoButtonText(),
                ShowCancelButton = true
            },
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }
}
