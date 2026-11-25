using libQBAvalonia.Enums;
using Tomlyn.Serialization;

namespace libQBAvalonia.Tests;

public enum TestPage
{
    First,
    Second,
    Third,
}

// TomlSettingStore<T>の検証用の設定型。利用アプリのAppSettingsと同じ形で、
// 未定義のenum値をコンバーターの例外として「内容が不正」へ分類させる
public sealed class TestSettings
{
    [TomlConverter(typeof(StrictEnumTomlConverter<BaseTheme>))]
    public BaseTheme BaseTheme { get; set; } = BaseTheme.Dark;

    public string ThemeColor { get; set; } = "Steel";

    public string Language { get; set; } = "en-US";

    [TomlConverter(typeof(StrictEnumTomlConverter<TestPage>))]
    public TestPage StartUpPage { get; set; } = TestPage.First;
}

internal sealed class StrictEnumTomlConverter<TEnum> : TomlConverter<TEnum>
    where TEnum : struct, System.Enum
{
    public override TEnum Read(TomlReader reader)
    {
        var text = reader.GetString();

        if (!System.Enum.IsDefined(typeof(TEnum), text))
        {
            throw new FormatException($"'{text}' is not a defined value of {typeof(TEnum).Name}.");
        }

        return System.Enum.Parse<TEnum>(text);
    }

    public override void Write(TomlWriter writer, TEnum value) => writer.WriteStringValue(value.ToString());
}
