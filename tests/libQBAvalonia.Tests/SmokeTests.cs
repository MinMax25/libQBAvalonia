using Avalonia;
using Avalonia.Controls;
using libQBAvalonia.DialogServices;
using Xunit;

namespace libQBAvalonia.Tests;

public class SmokeTests
{
    [Fact]
    public void ProductAssembly_IsReachableFromTheTestProject()
    {
        Assert.Equal("OK", DialogTextProvider.OkButtonText());
    }

    [Fact]
    public async Task HeadlessSession_CanShowTheLibraryDialog()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            Assert.IsType<TestApp>(Application.Current);
            var dialog = new GenericDialog { DataContext = new GenericDialogViewModel() };
            dialog.Show();
            Assert.True(dialog.IsVisible);
            dialog.Close();
        }, TestContext.Current.CancellationToken);
    }
}
