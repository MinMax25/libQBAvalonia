namespace libQBAvalonia.Localization;

// 外部言語パックを無効化した理由。呼び出し側が通知文言を組み立てられるよう、
// 言語フォルダ名・問題のあるパス・原因だけを保持する(文言や画面処理は持たない)
public sealed record LanguagePackError(string FolderName, string Path, string Reason);
