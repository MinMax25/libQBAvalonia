namespace libQBAvalonia.DialogServices;

// 共通ダイアログで本文と分けて表示するパス。Labelは用途を示す表示済みの文言、Pathは省略前の全体を渡す
public sealed record DialogPathItem(string Label, string Path);
