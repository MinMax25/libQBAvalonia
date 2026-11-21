using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace libQBAvalonia.DialogServices;

public partial class GenericDialog
    : Window
{
    public GenericDialog()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnDialogKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnDialogKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is GenericDialogViewModel vm)
        {
            vm.Dismiss();
            e.Handled = true;
        }
    }
}
