using System.Globalization;
using System.Resources;

namespace libQBAvalonia.Tests;

// LocalizationManagerの検証用リソース。利用アプリのResourcesクラスの代わりに使う。
// LocalizationManager.Require<T>はグループ名に型の完全名を使うため、この型をマーカーとして登録する
public sealed class TestResources
{
    public static readonly string Group = typeof(TestResources).FullName!;

    public static readonly ResourceManager ResourceManager = new FakeResourceManager();

    public static string PackFile => Group + ".resx";

    // 利用アプリのsatelliteと同様に、日本語以外は既定(英語)へフォールバックする
    private sealed class FakeResourceManager : ResourceManager
    {
        public override string? GetString(string name, CultureInfo? culture)
        {
            var isJapanese = culture?.Name.StartsWith("ja", StringComparison.OrdinalIgnoreCase) == true;
            return (name, isJapanese) switch
            {
                ("Title_TextInput", false) => "Text Input",
                ("Title_TextInput", true) => "テキスト入力",
                ("Title_Collections", false) => "Collections",
                ("Title_Collections", true) => "コレクション",
                _ => null,
            };
        }
    }
}
