using System.ComponentModel;

namespace libQBAvalonia.Localization;

// Avaloniaのバインディングパスはドットを含むインデクサキー（例: "App.Resources.Title"）を解析できないため、
// キーごとに専用のソースオブジェクトを用意し、言語切替の通知をValueへ中継する。
// バインディングはソースを弱参照でしか保持しないため、このオブジェクトはキーごとに1つだけ作り、
// 静的な辞書で強参照を保持する（回収されると、長く表示されるメニューなどが言語切替に追従しなくなる）。
// キーの数は有限なので、画面を開くたびにオブジェクトが増え続けることはない。
internal sealed class LocalizedString
    : INotifyPropertyChanged
{
    private static readonly Dictionary<string, LocalizedString> Cache = new();

    private readonly string _key;

    private readonly string _fallback;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Value => LocalizationManager.Instance[_key] ?? _fallback;

    private LocalizedString(string key, string fallback)
    {
        _key = key;
        _fallback = fallback;

        LocalizationManager.Instance.PropertyChanged += (_, _) =>
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        };
    }

    public static LocalizedString GetOrCreate(string key, string fallback)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue(key, out var value))
            {
                value = new LocalizedString(key, fallback);
                Cache[key] = value;
            }

            return value;
        }
    }
}
