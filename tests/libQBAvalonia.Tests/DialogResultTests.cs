using libQBAvalonia.DialogServices;
using Xunit;

namespace libQBAvalonia.Tests;

// 3ボタン関連の観点はThreeButtonDialogTestsに一本化している
public class DialogResultTests
{
    [Theory]
    [InlineData(DialogType.Information, true)]
    [InlineData(DialogType.Alert, true)]
    [InlineData(DialogType.Error, true)]
    [InlineData(DialogType.Warning, false)]
    [InlineData(DialogType.Confirm, false)]
    public async Task StandardDismissalUsesTheSpecifiedResult(DialogType type, bool expected)
    {
        var vm = new GenericDialogViewModel { CloseResult = DialogService.StandardCloseResult(type) };
        vm.Dismiss();
        Assert.Equal(expected, await vm.CompletionSource.Task);
    }

    [Fact]
    public async Task CustomOptionsDismissSafelyAndCannotOverrideAnExistingResult()
    {
        var vm = new GenericDialogViewModel();
        vm.Dismiss();
        vm.OkCommand.Execute(null);
        Assert.False(await vm.CompletionSource.Task);
    }

    [Fact]
    public async Task ExplicitCancelRemainsFalseForWarning()
    {
        var vm = new GenericDialogViewModel { CloseResult = DialogService.StandardCloseResult(DialogType.Warning) };
        vm.CancelCommand.Execute(null);
        vm.Dismiss();
        Assert.False(await vm.CompletionSource.Task);
    }
}
