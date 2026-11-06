using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Xaml.Interactivity;

namespace libQBAvalonia.Behaviors;

public class ContextMenuBehavior : Behavior<Control>
{
    public static readonly StyledProperty<bool> IsContextMenuEnabledProperty =
        AvaloniaProperty.Register<ContextMenuBehavior, bool>(nameof(IsContextMenuEnabled), true);

    public bool IsContextMenuEnabled
    {
        get => GetValue(IsContextMenuEnabledProperty);
        set => SetValue(IsContextMenuEnabledProperty, value);
    }

    protected override void OnAttachedToVisualTree()
    {
        base.OnAttachedToVisualTree();
        AssociatedObject?.AddHandler(Control.ContextRequestedEvent, OnContextRequested, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree()
    {
        AssociatedObject?.RemoveHandler(Control.ContextRequestedEvent, OnContextRequested);
        base.OnDetachedFromVisualTree();
    }

    private void OnContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (!IsContextMenuEnabled)
        {
            e.Handled = true;
        }
    }
}
