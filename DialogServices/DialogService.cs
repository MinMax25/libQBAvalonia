namespace libQBAvalonia.DialogServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using libQBAvalonia.Attributes;

[DISingleton<IDialogService>]
public sealed class DialogService
    : IDialogService
{
    private static Window? MainWindow
        => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    #region CommonDialog

    public async Task<string?> ShowOpenFileDialog(string? title, string? filter = "", string? path = "")
    {
        var storage = MainWindow?.StorageProvider;
        if (storage == null)
            return null;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = ParseFilter(filter),
            SuggestedStartLocation = await GetStartFolderAsync(storage, path)
        });

        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task<string?> ShowSaveFileDialog(string? title, string? filter = "", string? path = "", string? suggestedFileName = "")
    {
        var storage = MainWindow?.StorageProvider;
        if (storage == null)
            return null;

        var fileName = string.IsNullOrEmpty(suggestedFileName) ? FixFileName(path ?? string.Empty) : suggestedFileName;
        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = fileName,
            FileTypeChoices = ParseFilter(filter),
            SuggestedStartLocation = await GetStartFolderAsync(storage, path)
        });

        return file?.TryGetLocalPath();
    }

    public async Task<string?> ShowSelectFolderDialog(string? title, string? path = "")
    {
        var storage = MainWindow?.StorageProvider;
        if (storage == null)
            return null;

        var folders = await storage.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = await GetStartFolderAsync(storage, path)
        });

        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    private static IReadOnlyList<FilePickerFileType>? ParseFilter(string? filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return null;

        var parts = filter.Split('|');
        var result = new List<FilePickerFileType>();
        for (var i = 0; i + 1 < parts.Length; i += 2)
        {
            var patterns = parts[i + 1]
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            result.Add(new FilePickerFileType(parts[i]) { Patterns = patterns });
        }

        return result;
    }

    private static async Task<IStorageFolder?> GetStartFolderAsync(IStorageProvider storage, string? path)
    {
        var directory = File.Exists(path) ? Path.GetDirectoryName(path) : path;
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            return null;

        return await storage.TryGetFolderFromPathAsync(directory);
    }

    private static string FixFileName(string path)
    {
        return File.Exists(path) ? Path.GetFileName(path) : string.Empty;
    }

    #endregion

    #region Generic Dialog

    public Task<bool?> ShowGenericDialogAsync(GenericDialogOptions options)
        => ShowGenericDialogCoreAsync(options, false);

    public async Task<ThreeButtonDialogResult> ShowThreeButtonDialogAsync(ThreeButtonDialogOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var vm = CreateViewModel(options, false);
        vm.ConfigureThreeButtons(options);
        var owner = MainWindow;
        if (owner == null)
        {
            return ThreeButtonDialogResult.Third;
        }

        await ShowDialogAsync(owner, vm);
        return await vm.ThreeButtonCompletionSource.Task;
    }

    // 閉じる操作・Escの結果。情報・注意・エラーは唯一のOKボタンと同じtrue、選択を求めるConfirmとWarningは取消と同じfalse
    internal static bool StandardCloseResult(DialogType type) => type is not (DialogType.Confirm or DialogType.Warning);

    private async Task<bool?> ShowGenericDialogCoreAsync(GenericDialogOptions options, bool closeResult)
    {
        var owner = MainWindow;
        if (owner == null)
            return null;

        var vm = CreateViewModel(options, closeResult);
        await ShowDialogAsync(owner, vm);
        return await vm.CompletionSource.Task;
    }

    private static GenericDialogViewModel CreateViewModel(GenericDialogOptions options, bool closeResult)
    {
        return new GenericDialogViewModel
        {
            Title = options.Title,
            Message = options.Message,
            IconKind = options.IconKind,
            IconColor = options.IconColor,
            OkButtonText = options.OkButtonText,
            CancelButtonText = options.CancelButtonText,
            ShowCancel = options.ShowCancelButton,
            PathItems = options.PathItems,
            CloseResult = closeResult
        };
    }

    internal static async Task ShowDialogAsync(Window owner, GenericDialogViewModel vm)
    {
        var dialog = new GenericDialog { DataContext = vm };

        _ = vm.CompletionSource.Task.ContinueWith(_ => Dispatcher.UIThread.Post(() =>
        {
            if (dialog.IsVisible) dialog.Close();
        }), TaskScheduler.Default);
        dialog.Closed += (_, _) => vm.Dismiss();

        await dialog.ShowDialog(owner);
    }

    public Task ShowInformationAsync(string message, string? title = null)
        => ShowGenericDialogCoreAsync(GenericDialogOptions.Create(DialogType.Information, message, title), StandardCloseResult(DialogType.Information));

    public Task ShowAlertAsync(string message, string? title = null)
        => ShowGenericDialogCoreAsync(GenericDialogOptions.Create(DialogType.Alert, message, title), StandardCloseResult(DialogType.Alert));

    public Task ShowErrorAsync(string message, string? title = null)
        => ShowGenericDialogCoreAsync(GenericDialogOptions.Create(DialogType.Error, message, title), StandardCloseResult(DialogType.Error));

    public Task<bool?> ShowWarningAsync(string message, string? title = null)
        => ShowGenericDialogCoreAsync(GenericDialogOptions.Create(DialogType.Warning, message, title), StandardCloseResult(DialogType.Warning));

    public Task<bool?> ShowConfirmAsync(string message, string? title = null)
        => ShowGenericDialogCoreAsync(GenericDialogOptions.Create(DialogType.Confirm, message, title), StandardCloseResult(DialogType.Confirm));

    #endregion
}
