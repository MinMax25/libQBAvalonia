using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace libQBAvalonia.Behaviors;

public partial class DataGridExtendBehavior
{
    private IDataGridCollectionView? _countView;
    private INotifyCollectionChanged? _observedSource;
    private bool _trackCounts;
    private int _totalCount;
    private int _visibleCount;
    private int _selectedCount;
    private bool _isFiltered;

    internal static readonly AttachedProperty<DataGridExtendBehavior?> CountsOnGridProperty =
        AvaloniaProperty.RegisterAttached<DataGridExtendBehavior, DataGrid, DataGridExtendBehavior?>("CountsOnGrid");

    public static readonly DirectProperty<DataGridExtendBehavior, int> TotalCountProperty =
        AvaloniaProperty.RegisterDirect<DataGridExtendBehavior, int>(nameof(TotalCount), behavior => behavior.TotalCount);

    public static readonly DirectProperty<DataGridExtendBehavior, int> VisibleCountProperty =
        AvaloniaProperty.RegisterDirect<DataGridExtendBehavior, int>(nameof(VisibleCount), behavior => behavior.VisibleCount);

    public static readonly DirectProperty<DataGridExtendBehavior, int> SelectedCountProperty =
        AvaloniaProperty.RegisterDirect<DataGridExtendBehavior, int>(nameof(SelectedCount), behavior => behavior.SelectedCount);

    public static readonly DirectProperty<DataGridExtendBehavior, bool> IsFilteredProperty =
        AvaloniaProperty.RegisterDirect<DataGridExtendBehavior, bool>(nameof(IsFiltered), behavior => behavior.IsFiltered);

    public static readonly StyledProperty<int?> TotalCountOverrideProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, int?>(nameof(TotalCountOverride));

    public static readonly StyledProperty<bool?> IsFilteredOverrideProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, bool?>(nameof(IsFilteredOverride));

    public int TotalCount => _totalCount;
    public int VisibleCount => _visibleCount;
    public int SelectedCount => _selectedCount;
    public bool IsFiltered => _isFiltered;

    public int? TotalCountOverride
    {
        get => GetValue(TotalCountOverrideProperty);
        set => SetValue(TotalCountOverrideProperty, value);
    }

    public bool? IsFilteredOverride
    {
        get => GetValue(IsFilteredOverrideProperty);
        set => SetValue(IsFilteredOverrideProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_trackCounts && (change.Property == TotalCountOverrideProperty || change.Property == IsFilteredOverrideProperty))
        {
            UpdateRowCounts();
        }
    }

    private void AttachCounts(DataGrid grid)
    {
        grid.PropertyChanged += OnCountGridPropertyChanged;
        grid.AttachedToVisualTree += OnCountGridAttached;
        grid.DetachedFromVisualTree += OnCountGridDetached;
        StartCounting(grid);
        grid.SetValue(CountsOnGridProperty, this);
    }

    private void DetachCounts(DataGrid grid)
    {
        grid.PropertyChanged -= OnCountGridPropertyChanged;
        grid.AttachedToVisualTree -= OnCountGridAttached;
        grid.DetachedFromVisualTree -= OnCountGridDetached;
        StopCounting();
        if (ReferenceEquals(grid.GetValue(CountsOnGridProperty), this))
        {
            grid.ClearValue(CountsOnGridProperty);
        }

        SetAndRaise(TotalCountProperty, ref _totalCount, 0);
        SetAndRaise(VisibleCountProperty, ref _visibleCount, 0);
        SetAndRaise(SelectedCountProperty, ref _selectedCount, 0);
        SetAndRaise(IsFilteredProperty, ref _isFiltered, false);
    }

    private void OnCountGridAttached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        if (sender is DataGrid grid)
        {
            StartCounting(grid);
        }
    }

    private void OnCountGridDetached(object? sender, VisualTreeAttachmentEventArgs e) => StopCounting();

    private void StartCounting(DataGrid grid)
    {
        _trackCounts = true;
        ObserveCountView(grid.CollectionView);
        UpdateSelectedCount(grid);
    }

    private void StopCounting()
    {
        _trackCounts = false;
        ObserveCountView(null);
    }

    private void OnCountGridPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (!_trackCounts || sender is not DataGrid grid)
        {
            return;
        }

        if (e.Property == DataGrid.CollectionViewProperty)
        {
            ObserveCountView(grid.CollectionView);
        }
        else if (e.Property == StyledElement.DataContextProperty)
        {
            UpdateRowCounts();
            UpdateSelectedCount(grid);
        }
    }

    private void ObserveCountView(IDataGridCollectionView? view)
    {
        if (!ReferenceEquals(_countView, view))
        {
            if (_countView is INotifyCollectionChanged oldView)
            {
                oldView.CollectionChanged -= OnCountCollectionChanged;
            }

            if (_countView is INotifyPropertyChanged oldProperties)
            {
                oldProperties.PropertyChanged -= OnCountViewPropertyChanged;
            }

            if (_observedSource != null)
            {
                _observedSource.CollectionChanged -= OnCountCollectionChanged;
            }

            _countView = view;
            _observedSource = view?.SourceCollection as INotifyCollectionChanged;
            if (ReferenceEquals(view, _observedSource))
            {
                _observedSource = null;
            }

            if (view is INotifyCollectionChanged newView)
            {
                newView.CollectionChanged += OnCountCollectionChanged;
            }

            if (view is INotifyPropertyChanged newProperties)
            {
                newProperties.PropertyChanged += OnCountViewPropertyChanged;
            }

            if (_observedSource != null)
            {
                _observedSource.CollectionChanged += OnCountCollectionChanged;
            }
        }

        if (_trackCounts)
        {
            UpdateRowCounts();
        }
    }

    private void OnCountCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdateRowCounts();

    private void OnCountViewPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is null or "" or nameof(IDataGridCollectionView.Filter) or nameof(DataGridCollectionView.Count))
        {
            UpdateRowCounts();
        }
    }

    private void UpdateRowCounts()
    {
        if (_countView == null)
        {
            SetAndRaise(TotalCountProperty, ref _totalCount, 0);
            SetAndRaise(VisibleCountProperty, ref _visibleCount, 0);
            SetAndRaise(IsFilteredProperty, ref _isFiltered, false);
            return;
        }

        int visible = _countView is DataGridCollectionView dataView
            ? dataView.TotalItemCount
            : CountItems(_countView);
        int total = TotalCountOverride ?? (_countView.SourceCollection is { } source ? CountItems(source) : visible);
        SetAndRaise(TotalCountProperty, ref _totalCount, total);
        SetAndRaise(VisibleCountProperty, ref _visibleCount, visible);
        SetAndRaise(IsFilteredProperty, ref _isFiltered, IsFilteredOverride ?? (_countView.CanFilter && _countView.Filter != null));
    }

    private void UpdateSelectedCount(DataGrid grid)
    {
        if (_trackCounts)
        {
            SetAndRaise(SelectedCountProperty, ref _selectedCount, grid.SelectedItems.Count);
        }
    }

    private static int CountItems(IEnumerable items) =>
        items is ICollection collection ? collection.Count : items.Cast<object?>().Count();
}
