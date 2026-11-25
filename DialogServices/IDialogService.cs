namespace libQBAvalonia.DialogServices;

public interface IDialogService
{
    #region CommonDialog

    Task<string?> ShowOpenFileDialog(string? title, string? filter = "", string? path = "");

    Task<string?> ShowSaveFileDialog(string? title, string? filter = "", string? path = "", string? suggestedFileName = "");

    Task<string?> ShowSelectFolderDialog(string? title, string? path = "");

    #endregion

    #region Generic Dialog

    Task<bool?> ShowGenericDialogAsync(GenericDialogOptions options);

    Task<ThreeButtonDialogResult> ShowThreeButtonDialogAsync(ThreeButtonDialogOptions options)
        => throw new NotSupportedException("This dialog service does not support three-button dialogs.");

    Task ShowInformationAsync(string message, string? title = null);

    Task ShowAlertAsync(string message, string? title = null);

    Task ShowErrorAsync(string message, string? title = null);

    Task<bool?> ShowWarningAsync(string message, string? title = null);

    Task<bool?> ShowConfirmAsync(string message, string? title = null);

    #endregion
}
