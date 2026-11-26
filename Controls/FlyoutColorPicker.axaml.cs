using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace libQBAvalonia.Controls;

public sealed partial class FlyoutColorPicker : UserControl
{
    public static readonly StyledProperty<Color> ColorProperty =
        AvaloniaProperty.Register<FlyoutColorPicker, Color>(
            nameof(Color), Colors.Transparent, defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<bool> IsAlphaEnabledProperty =
        AvaloniaProperty.Register<FlyoutColorPicker, bool>(nameof(IsAlphaEnabled), true);

    public static readonly StyledProperty<bool> IsAlphaVisibleProperty =
        AvaloniaProperty.Register<FlyoutColorPicker, bool>(nameof(IsAlphaVisible), true);

    public Color Color
    {
        get => GetValue(ColorProperty);
        set => SetValue(ColorProperty, value);
    }

    public bool IsAlphaEnabled
    {
        get => GetValue(IsAlphaEnabledProperty);
        set => SetValue(IsAlphaEnabledProperty, value);
    }

    public bool IsAlphaVisible
    {
        get => GetValue(IsAlphaVisibleProperty);
        set => SetValue(IsAlphaVisibleProperty, value);
    }

    private FlyoutBase? _editorFlyout;

    public event EventHandler? FlyoutOpened;
    public event EventHandler? FlyoutClosed;

    public FlyoutColorPicker()
    {
        InitializeComponent();
        _editorFlyout = Trigger.Flyout;
        Editor.Bind(ColorView.ColorProperty, this.GetObservable(ColorProperty));
        Editor.PropertyChanged += OnEditorPropertyChanged;
        Editor.Bind(ColorView.IsAlphaEnabledProperty, this.GetObservable(IsAlphaEnabledProperty));
        Editor.Bind(ColorView.IsAlphaVisibleProperty, this.GetObservable(IsAlphaVisibleProperty));
        Swatch.Bind(Border.BackgroundProperty, new Binding(nameof(Color))
        {
            Source = this,
            Converter = new Avalonia.Data.Converters.FuncValueConverter<Color, IBrush>(value => new SolidColorBrush(value))
        });
        Trigger.Bind(AutomationProperties.NameProperty, this.GetObservable(AutomationProperties.NameProperty));
        Editor.AddHandler(KeyDownEvent, OnFlyoutKeyDown, RoutingStrategies.Tunnel);
        Trigger.AddHandler(KeyDownEvent, OnFlyoutKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        _editorFlyout?.Hide();
        base.OnDataContextChanged(e);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _editorFlyout?.Hide();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnEditorPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ColorView.ColorProperty && _editorFlyout?.IsOpen == true)
        {
            SetCurrentValue(ColorProperty, e.GetNewValue<Color>());
        }
    }

    private void OnFlyoutKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _editorFlyout?.IsOpen == true)
        {
            e.Handled = true;
            _editorFlyout?.Hide();
            Trigger.Focus();
        }
    }

    private void OnOpened(object? sender, EventArgs e) => FlyoutOpened?.Invoke(this, e);
    private void OnClosed(object? sender, EventArgs e) => FlyoutClosed?.Invoke(this, e);
}
