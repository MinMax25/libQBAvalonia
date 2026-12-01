using System.ComponentModel;
using libQBAvalonia.DialogServices;

namespace libQBAvalonia.Localization;

// DialogTextProvider.ClearButtonTooltipをAXAMLへ中継する。
// 提供元は単なるFuncで変更を通知しないため、言語切替の通知で読み直す
internal sealed class ClearButtonText
    : INotifyPropertyChanged
{
    public static ClearButtonText Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Value => DialogTextProvider.ClearButtonTooltip();

    private ClearButtonText()
    {
        LocalizationManager.Instance.PropertyChanged += (_, _) =>
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        };
    }
}
