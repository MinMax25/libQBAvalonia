using Xunit.Sdk;
using Xunit.v3;

// LocalizationManager.Instance、DialogTextProvider、LocalizedStringのキャッシュなど、
// プロセス全体で共有される状態を扱うため、テストを並列実行しない
[assembly: Parallelization(Mode = ParallelMode.None)]
