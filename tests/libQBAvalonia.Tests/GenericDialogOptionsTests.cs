using libQBAvalonia.DialogServices;
using Xunit;

namespace libQBAvalonia.Tests;

public class GenericDialogOptionsTests
{
    [Theory]
    [InlineData(DialogType.Information, false)]
    [InlineData(DialogType.Alert, false)]
    [InlineData(DialogType.Error, false)]
    [InlineData(DialogType.Warning, true)]
    [InlineData(DialogType.Confirm, true)]
    public void Create_ShowsTheCancelButtonOnlyForTypesThatAskForAChoice(DialogType type, bool expected)
    {
        var options = GenericDialogOptions.Create(type, "message");

        Assert.Equal(expected, options.ShowCancelButton);
        Assert.Equal("message", options.Message);
    }

    [Fact]
    public void Create_UsesTheGivenTitle_AndOtherwiseTheDialogTextProvider()
    {
        Assert.Equal("custom", GenericDialogOptions.Create(DialogType.Error, "m", "custom").Title);

        var original = DialogTextProvider.ErrorTitle;
        try
        {
            DialogTextProvider.ErrorTitle = () => "provided";
            Assert.Equal("provided", GenericDialogOptions.Create(DialogType.Error, "m").Title);
        }
        finally
        {
            DialogTextProvider.ErrorTitle = original;
        }
    }

    [Fact]
    public void Create_Confirm_UsesYesAndNoButtonTexts()
    {
        var originalYes = DialogTextProvider.YesButtonText;
        var originalNo = DialogTextProvider.NoButtonText;
        try
        {
            DialogTextProvider.YesButtonText = () => "はい";
            DialogTextProvider.NoButtonText = () => "いいえ";

            var options = GenericDialogOptions.Create(DialogType.Confirm, "m");

            Assert.Equal("はい", options.OkButtonText);
            Assert.Equal("いいえ", options.CancelButtonText);
        }
        finally
        {
            DialogTextProvider.YesButtonText = originalYes;
            DialogTextProvider.NoButtonText = originalNo;
        }
    }

    [Fact]
    public void Create_NonConfirmTypes_UseTheOkAndCancelButtonTexts()
    {
        var options = GenericDialogOptions.Create(DialogType.Warning, "m");

        Assert.Equal(DialogTextProvider.OkButtonText(), options.OkButtonText);
        Assert.Equal(DialogTextProvider.CancelButtonText(), options.CancelButtonText);
    }

    [Fact]
    public void Create_UndefinedType_IsRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GenericDialogOptions.Create((DialogType)999, "m"));
    }
}
