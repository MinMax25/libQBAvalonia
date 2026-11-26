using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.VisualTree;
using libQBAvalonia.Behaviors;

namespace libQBAvalonia.Controls;

public sealed partial class DataGridStatusBar : UserControl
{
    private IDisposable? _gridBinding;

    public static readonly StyledProperty<DataGrid?> GridProperty =
        AvaloniaProperty.Register<DataGridStatusBar, DataGrid?>(nameof(Grid));

    public static readonly StyledProperty<DataGridExtendBehavior?> CountsProperty =
        AvaloniaProperty.Register<DataGridStatusBar, DataGridExtendBehavior?>(nameof(Counts));

    public static readonly StyledProperty<string> RowsLabelProperty =
        AvaloniaProperty.Register<DataGridStatusBar, string>(nameof(RowsLabel), "Rows");

    public static readonly StyledProperty<string> SelectedLabelProperty =
        AvaloniaProperty.Register<DataGridStatusBar, string>(nameof(SelectedLabel), "Selected");

    public DataGrid? Grid
    {
        get => GetValue(GridProperty);
        set => SetValue(GridProperty, value);
    }

    public DataGridExtendBehavior? Counts
    {
        get => GetValue(CountsProperty);
        set => SetValue(CountsProperty, value);
    }

    public string RowsLabel
    {
        get => GetValue(RowsLabelProperty);
        set => SetValue(RowsLabelProperty, value);
    }

    public string SelectedLabel
    {
        get => GetValue(SelectedLabelProperty);
        set => SetValue(SelectedLabelProperty, value);
    }

    public DataGridStatusBar()
    {
        InitializeComponent();
        RowsText.Bind(TextBlock.TextProperty, new MultiBinding
        {
            Converter = new RowsConverter(),
            Bindings =
            {
                new Binding(nameof(RowsLabel)) { Source = this },
                new Binding("Counts.TotalCount") { Source = this },
                new Binding("Counts.VisibleCount") { Source = this },
                new Binding("Counts.IsFiltered") { Source = this }
            }
        });
        SelectedText.Bind(TextBlock.TextProperty, new MultiBinding
        {
            StringFormat = "{0}: {1}",
            Bindings =
            {
                new Binding(nameof(SelectedLabel)) { Source = this },
                new Binding("Counts.SelectedCount") { Source = this, FallbackValue = 0 }
            }
        });
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ConnectGrid();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _gridBinding?.Dispose();
        _gridBinding = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GridProperty && this.IsAttachedToVisualTree())
        {
            ConnectGrid();
        }
    }

    private void ConnectGrid()
    {
        _gridBinding?.Dispose();
        _gridBinding = Grid == null
            ? null
            : Bind(CountsProperty, Grid.GetObservable(DataGridExtendBehavior.CountsOnGridProperty));
    }

    private sealed class RowsConverter : IMultiValueConverter
    {
        public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            string? label = values[0] as string;
            int total = values[1] is int totalCount ? totalCount : 0;
            int visible = values[2] is int visibleCount ? visibleCount : 0;
            return values[3] is true && total > 0
                ? string.Format(culture, "{0}: {1} / {2}", label, visible, total)
                : string.Format(culture, "{0}: {1}", label, visible);
        }
    }
}
