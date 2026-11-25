using System.IO;

namespace libQBAvalonia.Localization;

internal sealed class LanguagePack
{
    public string Code { get; }

    public Dictionary<string, Dictionary<string, string>> Groups { get; } = new();

    private LanguagePack(string code)
    {
        Code = code;
    }

    public static bool TryLoadFromFolder(string code, string folderPath, out LanguagePack? pack, out LanguagePackError? error)
    {
        pack = null;
        error = null;

        var loaded = new LanguagePack(code);
        var current = folderPath;

        try
        {
            var files = Directory.GetFiles(folderPath, "*.resx");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (var file in files)
            {
                current = file;
                var table = ResxReader.Load(file);

                if (table.Count > 0)
                {
                    loaded.Groups[Path.GetFileNameWithoutExtension(file)] = table;
                }
            }

            if (files.Length > 0 && loaded.Groups.Count == 0)
            {
                error = new LanguagePackError(code, folderPath, "The language pack contains no translation data.");
                return false;
            }
        }
        catch (Exception ex) when (ex is ResxFormatException or IOException or UnauthorizedAccessException)
        {
            error = new LanguagePackError(code, current, ex.Message);
            return false;
        }

        pack = loaded;
        return true;
    }
}
