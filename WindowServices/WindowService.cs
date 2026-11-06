namespace libQBAvalonia.WindowServices;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using libQBAvalonia.Attributes;

[DISingleton<IWindowService>]
public class WindowService
    : IWindowService
{
    private readonly IServiceProvider _serviceProvider;

    public WindowService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    public Task ShowWindowAsync<TWindow, TViewModel>(object parameter = null!, Window owner = null!)
        where TWindow : Window, new()
        where TViewModel : class
    {
        return ShowWindowWithCallbackAsync<TWindow, TViewModel, object>(parameter, owner);
    }

    public async Task ShowWindowWithCallbackAsync<TWindow, TViewModel, TResult>
    (
        object parameter = null!,
        Window owner = null!,
        Action<TResult> resultCallback = null!
    )
        where TWindow : Window, new()
        where TViewModel : class
    {
        var viewModel = _serviceProvider.GetService(typeof(TViewModel))
            ?? throw new InvalidOperationException($"Failed to resolve {typeof(TViewModel).Name}");

        if (viewModel is IParameterReceiver parameterReceiver)
        {
            parameterReceiver.ReceiveParameter(parameter);
        }

        var window = new TWindow { DataContext = viewModel };

        // Avalonia のモーダル表示にはオーナーが必須のため、未指定ならメインウィンドウを使う
        var dialogOwner = owner ?? GetMainWindow()
            ?? throw new InvalidOperationException("Owner window is not available.");

        await window.ShowDialog(dialogOwner);

        if (resultCallback is null)
        {
            return;
        }

        resultCallback(viewModel is IResultProvider<TResult> resultProvider ? resultProvider.GetResult() : default!);
    }

    public void CloseWindow(Window window)
    {
        window.Close();
    }

    private static Window? GetMainWindow()
    {
        return (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
    }
}
