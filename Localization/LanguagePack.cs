using System.IO;

namespace libQBAvalonia.Localization;

public sealed class LanguagePack
{
    public string Code { get; }

    public Dictionary<string, Dictionary<string, string>> Groups { get; } = new();

    private LanguagePack(string code)
    {
        Code = code;
    }

    // フォルダ内のRESXをすべて検証して読み込む。1ファイルでも不正・読み取り不能なら
    // パック全体を無効とし、一部だけ読み込んだ状態は返さない。ファイルには一切書き込まない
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

                // 翻訳データが0件のRESXは登録しない(ほかのRESXに翻訳データがあれば、パックは有効)
                if (table.Count > 0)
                {
                    loaded.Groups[Path.GetFileNameWithoutExtension(file)] = table;
                }
            }

            // RESXは存在するが、パック全体で翻訳データが0件の場合は無効とする。RESXが1件もない場合は、成功扱いで空のまま返す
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
