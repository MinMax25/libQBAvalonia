using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq.Expressions;
using System.Resources;

namespace libQBAvalonia.Localization;

public sealed class LocalizationManager : INotifyPropertyChanged
{
    public static LocalizationManager Instance { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private readonly List<LanguageInfo> _builtIn =
    [
        new LanguageInfo { Code = "en-US", DisplayName = "English", IsBuiltIn = true },
        new LanguageInfo { Code = "ja-JP", DisplayName = "日本語", IsBuiltIn = true },
    ];

    private readonly Dictionary<string, LanguagePack> _externalPacks = new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<LanguagePackError> _languagePackErrors = [];

    private readonly Dictionary<string, ResourceManager> _resourceManagers = new();

    private LanguagePack? _activePack;

    private CultureInfo _currentCulture = CultureInfo.CurrentUICulture;

    public IReadOnlyList<LanguageInfo> AvailableLanguages { get; private set; }

    // 直近のInitializeで無効化した外部言語パックの失敗情報(無効化したパックは利用可能言語に含まれない)
    public IReadOnlyList<LanguagePackError> LanguagePackErrors => _languagePackErrors;

    public string? this[string keyOrValue]
    {
        get
        {
            if (string.IsNullOrEmpty(keyOrValue))
            {
                return null;
            }

            if (TryGetOverride(keyOrValue, out var value))
            {
                return value;
            }

            int idx = keyOrValue.LastIndexOf('.');
            if (idx > 0 && idx < keyOrValue.Length - 1)
            {
                var group = keyOrValue[..idx];
                var key = keyOrValue[(idx + 1)..];

                if (_resourceManagers.TryGetValue(group, out var manager))
                {
                    return manager.GetString(key, _currentCulture);
                }
            }

            foreach (var (grp, mgr) in _resourceManagers)
            {
                var val = mgr.GetString(keyOrValue, _currentCulture);
                if (val != null)
                {
                    return val;
                }
            }

            return null;
        }
    }

    private LocalizationManager()
    {
        AvailableLanguages = _builtIn;
    }

    public void RegisterResourceManager(string group, ResourceManager manager)
    {
        _resourceManagers[group] = manager;
    }

    // 外部言語パックを検証して登録する。不正なパックはパック単位で無効化して失敗情報へ記録し、
    // ほかのパックと内蔵言語には影響させない(例外で起動を止めない)。ファイルは読み取りのみ行う
    public void Initialize(string languagesFolderPath)
    {
        _externalPacks.Clear();
        var errors = new List<LanguagePackError>();

        if (Directory.Exists(languagesFolderPath))
        {
            string[] dirs = [];
            try
            {
                dirs = Directory.GetDirectories(languagesFolderPath);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                errors.Add(new LanguagePackError(Path.GetFileName(languagesFolderPath), languagesFolderPath, ex.Message));
            }

            foreach (var dir in dirs)
            {
                var code = Path.GetFileName(dir);

                if (!IsValidCultureCode(code))
                {
                    errors.Add(new LanguagePackError(code, dir, "The folder name is not a valid culture code."));
                    continue;
                }

                // 内蔵言語と同じコード(大文字小文字を区別しない)は、内蔵の訳を守るため登録しない
                if (_builtIn.Any(b => string.Equals(b.Code, code, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add(new LanguagePackError(code, dir, "The language code is built in and cannot be replaced by a language pack."));
                    continue;
                }

                if (LanguagePack.TryLoadFromFolder(code, dir, out var pack, out var error))
                {
                    // RESXが1件もないフォルダは、警告なしで無視する
                    if (pack!.Groups.Count > 0)
                    {
                        _externalPacks[code] = pack;
                    }
                }
                else
                {
                    errors.Add(error!);
                }
            }
        }

        _languagePackErrors = errors;

        var combined = new List<LanguageInfo>(_builtIn);

        foreach (var code in _externalPacks.Keys)
        {
            combined.Add(new LanguageInfo { Code = code, DisplayName = new CultureInfo(code).NativeName, IsBuiltIn = false });
        }

        AvailableLanguages = combined;
    }

    // 実在する文化名か(カスタムカルチャを作らず、定義済みのものだけを認める)
    private static bool IsValidCultureCode(string code)
    {
        try
        {
            CultureInfo.GetCultureInfo(code, predefinedOnly: true);
            return !string.IsNullOrEmpty(code);
        }
        catch (CultureNotFoundException)
        {
            return false;
        }
    }

    public void SetCulture(string cultureCode)
    {
        _activePack = _externalPacks.TryGetValue(cultureCode, out var pack) ? pack : null;

        try
        {
            _currentCulture = new CultureInfo(cultureCode);
        }
        catch (CultureNotFoundException)
        {
            _currentCulture = CultureInfo.CurrentUICulture;
        }

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
    }

    public bool TryGetOverride(string fullKey, out string? value)
    {
        value = null;

        if (_activePack == null || string.IsNullOrEmpty(fullKey))
        {
            return false;
        }

        int idx = fullKey.LastIndexOf('.');
        if (idx <= 0 || idx == fullKey.Length - 1)
        {
            return false;
        }

        var group = fullKey[..idx];
        var key = fullKey[(idx + 1)..];

        if (_activePack.Groups.TryGetValue(group, out var table) && table.TryGetValue(key, out var value2))
        {
            value = value2;
            return true;
        }

        return false;
    }

    private string Require(string fullKey)
    {
        if (TryGetOverride(fullKey, out var value))
        {
            return value!;
        }

        int idx = fullKey.LastIndexOf('.');
        if (idx > 0 && idx < fullKey.Length - 1)
        {
            var group = fullKey[..idx];
            var key = fullKey[(idx + 1)..];

            if (_resourceManagers.TryGetValue(group, out var manager))
            {
                var resolved = manager.GetString(key, _currentCulture);
                if (resolved is not null)
                {
                    return resolved;
                }
            }
        }

        throw new KeyNotFoundException($"Localization key not found: {fullKey}");
    }

    public string Require<T>(Expression<Func<T>> propertyExpression)
    {
        if (propertyExpression.Body is MemberExpression memberExpr && memberExpr.Member.DeclaringType is Type declaringType)
        {
            var group = declaringType.FullName ?? declaringType.Name;
            var fullKey = $"{group}.{memberExpr.Member.Name}";
            return Require(fullKey);
        }
        throw new ArgumentException("Invalid property expression", nameof(propertyExpression));
    }

    public string Require<TResource>(string key)
    {
        var group = typeof(TResource).FullName ?? typeof(TResource).Name;
        var fullKey = $"{group}.{key}";
        return Require(fullKey);
    }
}
