using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using libQBAvalonia.Behaviors;

namespace libQBAvalonia.Controls;

public sealed partial class DataGridStatusBar : UserControl
{
    private IDisposable? _gridBinding;
    private DataGridExtendBehavior? _subscribedCounts;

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
        UpdateText();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ConnectGrid();
        SubscribeCounts(Counts);
        UpdateText();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        UnsubscribeCounts();
        _gridBinding?.Dispose();
        _gridBinding = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GridProperty)
        {
            if (this.IsAttachedToVisualTree())
            {
                ConnectGrid();
            }
        }
        else if (change.Property == CountsProperty)
        {
            if (this.IsAttachedToVisualTree())
            {
                SubscribeCounts(change.GetNewValue<DataGridExtendBehavior?>());
            }

            UpdateText();
        }
        else if (change.Property == RowsLabelProperty || change.Property == SelectedLabelProperty)
        {
            UpdateText();
        }
    }

    private void ConnectGrid()
    {
        _gridBinding?.Dispose();
        _gridBinding = Grid == null
            ? null
            : Bind(CountsProperty, Grid.GetObservable(DataGridExtendBehavior.CountsOnGridProperty));
    }

    private void SubscribeCounts(DataGridExtendBehavior? counts)
    {
        if (ReferenceEquals(_subscribedCounts, counts))
        {
            return;
        }

        UnsubscribeCounts();
        if (counts != null)
        {
            _subscribedCounts = counts;
            _subscribedCounts.PropertyChanged += OnCountsPropertyChanged;
        }
    }

    private void UnsubscribeCounts()
    {
        if (_subscribedCounts != null)
        {
            _subscribedCounts.PropertyChanged -= OnCountsPropertyChanged;
            _subscribedCounts = null;
        }
    }

    private void OnCountsPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == DataGridExtendBehavior.TotalCountProperty
            || e.Property == DataGridExtendBehavior.VisibleCountProperty
            || e.Property == DataGridExtendBehavior.SelectedCountProperty
            || e.Property == DataGridExtendBehavior.IsFilteredProperty)
        {
            UpdateText();
        }
    }

    private void UpdateText()
    {
        var culture = CultureInfo.CurrentCulture;
        var counts = Counts;
        int total = counts?.TotalCount ?? 0;
        int visible = counts?.VisibleCount ?? 0;
        int selected = counts?.SelectedCount ?? 0;
        bool isFiltered = counts?.IsFiltered ?? false;

        RowsText.Text = isFiltered && total > 0
            ? string.Format(culture, "{0}: {1} / {2}", RowsLabel, visible, total)
            : string.Format(culture, "{0}: {1}", RowsLabel, visible);
        SelectedText.Text = string.Format(culture, "{0}: {1}", SelectedLabel, selected);
    }
}
