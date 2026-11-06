using System.ComponentModel;

namespace libQBAvalonia.Localization;

// Avaloniaのバインディングパスはドットを含むインデクサキー（例: "App.Resources.Title"）を解析できないため、
// キーごとに専用のソースオブジェクトを用意し、言語切替の通知をValueへ中継する。
internal sealed class LocalizedString
    : INotifyPropertyChanged
{
    private readonly string _key;

    private readonly string _fallback;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Value => LocalizationManager.Instance[_key] ?? _fallback;

    public LocalizedString(string key, string fallback)
    {
        _key = key;
        _fallback = fallback;

        // 画面破棄後もLocalizationManager(シングルトン)が購読を保持し続けないよう、弱参照で中継する
        var weakSelf = new WeakReference<LocalizedString>(this);
        PropertyChangedEventHandler? handler = null;
        handler = (_, _) =>
        {
            if (weakSelf.TryGetTarget(out var self))
            {
                self.PropertyChanged?.Invoke(self, new PropertyChangedEventArgs(nameof(Value)));
            }
            else
            {
                LocalizationManager.Instance.PropertyChanged -= handler;
            }
        };
        LocalizationManager.Instance.PropertyChanged += handler;
    }
}
