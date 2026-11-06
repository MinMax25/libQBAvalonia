using Avalonia.Data;
using Avalonia.Markup.Xaml;

namespace libQBAvalonia.Localization;

public class LocExtension : MarkupExtension
{
    public object? Key { get; set; }

    public LocExtension()
    {
    }

    public LocExtension(object key)
    {
        Key = key;
    }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var keyStr = Key?.ToString();
        if (string.IsNullOrEmpty(keyStr))
        {
            return string.Empty;
        }

        var fallback = GetDefaultFallback(keyStr);

        return new Binding(nameof(LocalizedString.Value))
        {
            Source = LocalizedString.GetOrCreate(keyStr, fallback),
            Mode = BindingMode.OneWay,
        };
    }

    private static string GetDefaultFallback(string fullKey)
    {
        var resolved = LocalizationManager.Instance[fullKey];
        if (resolved != null)
        {
            return resolved;
        }

        int idx = fullKey.LastIndexOf('.');
        if (idx > 0 && idx < fullKey.Length - 1)
        {
            var group = fullKey[..idx];
            var key = fullKey[(idx + 1)..];

            return TryResolveFromLoadedAssemblies(group, key) ?? key;
        }

        return fullKey;
    }

    private static string? TryResolveFromLoadedAssemblies(string group, string key)
    {
        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = asm.GetType(group);
                if (type == null)
                {
                    continue;
                }

                var prop = type.GetProperty("ResourceManager", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                if (prop?.GetValue(null) is System.Resources.ResourceManager rm)
                {
                    var str = rm.GetString(key);
                    if (str != null)
                    {
                        return str;
                    }
                }
            }
        }
        catch (Exception)
        {
            // フォールバック解決の失敗は表示用の代替値に影響しないため、キー文字列を使う
        }

        return null;
    }
}
