using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Xaml.Interactivity;

namespace libQBAvalonia.Behaviors;

public partial class DataGridExtendBehavior : Behavior<DataGrid>
{
    private IDataGridCollectionView? _sortedView;
    private DataGridSortDescription[]? _defaultSortDescriptions;

    public static readonly StyledProperty<bool> IsEditingProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, bool>(
            nameof(IsEditing),
            defaultBindingMode: BindingMode.TwoWay);

    public bool IsEditing
    {
        get => GetValue(IsEditingProperty);
        set => SetValue(IsEditingProperty, value);
    }

    public static readonly StyledProperty<bool> IsSortedProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, bool>(
            nameof(IsSorted),
            defaultBindingMode: BindingMode.TwoWay);

    public bool IsSorted
    {
        get => GetValue(IsSortedProperty);
        set => SetValue(IsSortedProperty, value);
    }

    public static readonly StyledProperty<IList?> SelectedRowsProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, IList?>(
            nameof(SelectedRows),
            defaultBindingMode: BindingMode.TwoWay);

    public IList? SelectedRows
    {
        get => GetValue(SelectedRowsProperty);
        set => SetValue(SelectedRowsProperty, value);
    }

    public static readonly StyledProperty<object?> SelectedRowProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, object?>(
            nameof(SelectedRow),
            defaultBindingMode: BindingMode.TwoWay);

    public object? SelectedRow
    {
        get => GetValue(SelectedRowProperty);
        set => SetValue(SelectedRowProperty, value);
    }

    public static readonly StyledProperty<ICommand?> DeleteCommandProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, ICommand?>(nameof(DeleteCommand));

    public ICommand? DeleteCommand
    {
        get => GetValue(DeleteCommandProperty);
        set => SetValue(DeleteCommandProperty, value);
    }

    public static readonly StyledProperty<ICommand?> SelectionChangedCommandProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, ICommand?>(nameof(SelectionChangedCommand));

    public ICommand? SelectionChangedCommand
    {
        get => GetValue(SelectionChangedCommandProperty);
        set => SetValue(SelectionChangedCommandProperty, value);
    }

    public static readonly StyledProperty<bool> CountsOnlyProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, bool>(nameof(CountsOnly));

    public bool CountsOnly
    {
        get => GetValue(CountsOnlyProperty);
        set => SetValue(CountsOnlyProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();
        if (AssociatedObject == null)
        {
            return;
        }

        AssociatedObject.SelectionChanged += OnSelectionChanged;
        AssociatedObject.BeginningEdit += OnBeginningEdit;
        AssociatedObject.CellEditEnded += OnCellEditEnded;
        AssociatedObject.Sorting += OnSorting;
        AssociatedObject.AddHandler(InputElement.KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);

        if (!CountsOnly)
        {
            ClearSelectedRows();
        }
        AttachCounts(AssociatedObject);
        AttachGroupSelection(AssociatedObject);
    }

    protected override void OnDetaching()
    {
        if (AssociatedObject != null)
        {
            DetachGroupSelection(AssociatedObject);
            DetachCounts(AssociatedObject);
            AssociatedObject.SelectionChanged -= OnSelectionChanged;
            AssociatedObject.BeginningEdit -= OnBeginningEdit;
            AssociatedObject.CellEditEnded -= OnCellEditEnded;
            AssociatedObject.Sorting -= OnSorting;
            AssociatedObject.RemoveHandler(InputElement.KeyDownEvent, OnPreviewKeyDown);
        }

        if (!CountsOnly)
        {
            ClearSelectedRows();
        }
        _sortedView = null;
        _defaultSortDescriptions = null;
        SetCurrentValue(IsEditingProperty, false);
        base.OnDetaching();
    }

    private void ClearSelectedRows()
    {
        if (SelectedRows is { IsReadOnly: false, IsFixedSize: false } rows &&
            !ReferenceEquals(rows, AssociatedObject?.SelectedItems))
        {
            rows.Clear();
        }
    }

    private void OnSorting(object? sender, DataGridColumnEventArgs e)
    {
        if (CountsOnly || AssociatedObject?.CollectionView == null)
        {
            return;
        }

        var view = AssociatedObject.CollectionView;
        if (_sortedView != view)
        {
            _sortedView = view;
            _defaultSortDescriptions = null;
        }

        string? sortMemberPath = e.Column.SortMemberPath;
        if (string.IsNullOrEmpty(sortMemberPath) && e.Column is DataGridBoundColumn boundColumn)
        {
            sortMemberPath = boundColumn.Binding switch
            {
                Binding binding => binding.Path,
                ReflectionBinding binding => binding.Path,
                CompiledBinding binding => binding.Path?.ToString(),
                _ => null
            };
        }

        var existing = e.Column.CustomSortComparer != null
            ? view.SortDescriptions.OfType<DataGridComparerSortDescription>()
                .FirstOrDefault(s => s.SourceComparer == e.Column.CustomSortComparer)
            : view.SortDescriptions.FirstOrDefault(s => s.HasPropertyPath && s.PropertyPath == sortMemberPath);

        if (IsSorted && _defaultSortDescriptions != null && existing is { Direction: System.ComponentModel.ListSortDirection.Descending })
        {
            e.Handled = true;
            using (view.DeferRefresh())
            {
                view.SortDescriptions.Clear();
                foreach (var description in _defaultSortDescriptions)
                {
                    view.SortDescriptions.Add(description);
                }
            }
            _defaultSortDescriptions = null;
            SetCurrentValue(IsSortedProperty, false);
        }
        else
        {
            _defaultSortDescriptions ??= view.SortDescriptions.ToArray();
            SetCurrentValue(IsSortedProperty, true);
        }
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (AssociatedObject == null || IsSuppressingSelectionSync)
        {
            return;
        }

        UpdateSelectedCount(AssociatedObject);

        if (CountsOnly || (e.AddedItems.Count == 0 && e.RemovedItems.Count == 0))
        {
            return;
        }

        SyncSelectionToTargets(AssociatedObject);
    }

    private void SyncSelectionToTargets(DataGrid grid)
    {
        UpdateSelectedCount(grid);

        if (CountsOnly)
        {
            return;
        }

        var selectedRows = SelectedRows;
        if (selectedRows is { IsReadOnly: false, IsFixedSize: false } && !ReferenceEquals(selectedRows, grid.SelectedItems))
        {
            selectedRows.Clear();
            if (grid.SelectedItems != null)
            {
                foreach (var item in grid.SelectedItems)
                {
                    selectedRows.Add(item);
                }
            }
        }

        int count = grid.SelectedItems?.Count ?? (grid.SelectedItem != null ? 1 : 0);
        if (count == 1)
        {
            SetCurrentValue(SelectedRowProperty, grid.SelectedItems is { Count: 1 } list ? list[0] : grid.SelectedItem);
        }
        else
        {
            SetCurrentValue(SelectedRowProperty, null);
        }

        if (SelectionChangedCommand != null && SelectionChangedCommand.CanExecute(count))
        {
            SelectionChangedCommand.Execute(count);
        }
    }

    private void OnBeginningEdit(object? sender, DataGridBeginningEditEventArgs e)
    {
        if (!CountsOnly)
        {
            SetCurrentValue(IsEditingProperty, true);
        }
    }

    private void OnCellEditEnded(object? sender, DataGridCellEditEndedEventArgs e)
    {
        if (CountsOnly || !IsEditing)
        {
            return;
        }

        SetCurrentValue(IsEditingProperty, false);
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (CountsOnly || AssociatedObject == null)
        {
            return;
        }

        if (IsEditing && e.Key == Key.Enter)
        {
            AssociatedObject.CommitEdit(DataGridEditingUnit.Cell, true);
            AssociatedObject.CommitEdit(DataGridEditingUnit.Row, true);
            SetCurrentValue(IsEditingProperty, false);
            e.Handled = true;
            return;
        }

        if (IsEditing)
        {
            return;
        }

        if (e.Key != Key.Delete)
        {
            return;
        }

        if (AssociatedObject.SelectedItems is { Count: > 0 } &&
            DeleteCommand != null &&
            DeleteCommand.CanExecute(AssociatedObject.SelectedItems))
        {
            DeleteCommand.Execute(AssociatedObject.SelectedItems);
            e.Handled = true;
        }
        else
        {
            e.Handled = true;
        }
    }
}
