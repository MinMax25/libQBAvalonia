using Avalonia.Controls;

namespace libQBAvalonia.WindowServices;

public interface IWindowService
{
    Task ShowWindowAsync<TWindow, TViewModel>(object? parameter = null, Window? owner = null)
        where TWindow : Window, new()
        where TViewModel : class;

    Task ShowWindowWithCallbackAsync<TWindow, TViewModel, TResult>
    (
        object? parameter = null,
        Window? owner = null,
        Action<TResult?>? resultCallback = null
    )
        where TWindow : Window, new()
        where TViewModel : class;

    void CloseWindow(Window window);
}
