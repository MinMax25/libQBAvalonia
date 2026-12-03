using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace libQBAvalonia.DialogServices;

public class GenericDialogOptions
{
    private Func<Geometry>? _createStandardIcon;
    private Geometry? _icon;

    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public Geometry? Icon
    {
        get
        {
            // Options can be created before Avalonia initializes its renderer.
            if (_createStandardIcon is { } create)
            {
                Icon = create();
            }

            return _icon;
        }
        set
        {
            _icon = value;
            _createStandardIcon = null;
        }
    }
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
                _createStandardIcon = static () => LoadStandardIcon("DialogInformationIcon"),
                IconColor = Brushes.SkyBlue
            },
            DialogType.Alert => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.WarningTitle(),
                Message = message,
                _createStandardIcon = static () => LoadStandardIcon("DialogAlertIcon"),
                IconColor = Brushes.Orange,
            },
            DialogType.Warning => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.WarningTitle(),
                Message = message,
                _createStandardIcon = static () => LoadStandardIcon("DialogWarningIcon"),
                IconColor = Brushes.Orange,
                ShowCancelButton = true
            },
            DialogType.Error => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.ErrorTitle(),
                Message = message,
                _createStandardIcon = static () => LoadStandardIcon("DialogErrorIcon"),
                IconColor = Brushes.Red
            },
            DialogType.Confirm => new GenericDialogOptions
            {
                Title = title ?? DialogTextProvider.ConfirmTitle(),
                Message = message,
                _createStandardIcon = static () => LoadStandardIcon("DialogConfirmIcon"),
                IconColor = Brushes.DodgerBlue,
                OkButtonText = DialogTextProvider.YesButtonText(),
                CancelButtonText = DialogTextProvider.NoButtonText(),
                ShowCancelButton = true
            },
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
    }

    private static Geometry LoadStandardIcon(string key)
    {
        // Each options instance owns its geometry so consumers can safely customize it.
        var icons = (ResourceDictionary)AvaloniaXamlLoader.Load(
            new Uri("avares://libQBAvalonia/DialogServices/DialogIcons.axaml"));
        return (Geometry)icons[key]!;
    }
}
