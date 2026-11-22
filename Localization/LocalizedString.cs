using System.ComponentModel;

namespace libQBAvalonia.Localization;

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
