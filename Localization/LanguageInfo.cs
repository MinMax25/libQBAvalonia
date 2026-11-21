namespace libQBAvalonia.Localization;

public sealed class LanguageInfo
{
    public required string Code { get; init; }

    public required string DisplayName { get; init; }

    public bool IsBuiltIn { get; init; }

    // 言語選択の項目として選択できるか。グループ見出し(選択不可)とBindingを共通にするため、言語は常にtrue
    public bool IsSelectable => true;
}
