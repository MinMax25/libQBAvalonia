using Avalonia.Headless;

namespace libQBAvalonia.Tests;

internal static class HeadlessTestSession
{
    public static readonly Lazy<HeadlessUnitTestSession> Instance =
        new(() => HeadlessUnitTestSession.StartNew(typeof(TestApp)));
}
