using System.Collections;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace libQBAvalonia.Behaviors;

public partial class DataGridExtendBehavior
{
    private const string ExpanderButtonPartName = "PART_ExpanderButton";

    private int _suppressSelectionSyncDepth;
    private bool _isSynthesizingHeaderPointer;
    private bool _isRestoringGroupSelection;
    private bool _isDeferredExpanderRelease;
    private List<object>? _pendingExpanderSelectionSnapshot;
    private ToggleButton? _pressedExpanderButton;
    private DataGridRowGroupHeader? _pressedGroupHeader;
    private InputElement? _capturedExpanderSource;

    public static readonly StyledProperty<bool> PreserveSelectionOnGroupToggleProperty =
        AvaloniaProperty.Register<DataGridExtendBehavior, bool>(
            nameof(PreserveSelectionOnGroupToggle),
            defaultValue: true);

    public bool PreserveSelectionOnGroupToggle
    {
        get => GetValue(PreserveSelectionOnGroupToggleProperty);
        set => SetValue(PreserveSelectionOnGroupToggleProperty, value);
    }

    private bool ShouldPreserveGroupToggleSelection =>
        !CountsOnly && PreserveSelectionOnGroupToggle;

    private bool IsSuppressingSelectionSync =>
        _suppressSelectionSyncDepth > 0 || _isRestoringGroupSelection || _isDeferredExpanderRelease;

    public static void SetAllRowGroupsExpanded(DataGrid grid, bool isExpanded)
    {
        ArgumentNullException.ThrowIfNull(grid);

        var behavior = grid.GetValue(CountsOnGridProperty);
        if (behavior != null)
        {
            behavior.SetAllRowGroupsExpanded(isExpanded);
            return;
        }

        SetAllRowGroupsExpandedDirect(grid, isExpanded);
    }

    public void SetAllRowGroupsExpanded(bool isExpanded)
    {
        var grid = AssociatedObject;
        if (grid == null)
        {
            return;
        }

        var groups = grid.CollectionView?.Groups;
        if (groups == null || groups.Count == 0)
        {
            return;
        }

        if (!ShouldPreserveGroupToggleSelection)
        {
            SetAllRowGroupsExpandedDirect(grid, isExpanded);
            return;
        }

        ResetPendingExpanderState(restoreIfDeferred: false);

        var snapshot = CaptureSelectedItems(grid);
        _suppressSelectionSyncDepth++;
        try
        {
            foreach (var group in groups.OfType<DataGridCollectionViewGroup>())
            {
                SetRowGroupExpandedPreservingSelection(grid, group, isExpanded);
            }

            RestoreSelectedItemsIfNeeded(grid, snapshot);
        }
        finally
        {
            _suppressSelectionSyncDepth--;
        }

        SyncSelectionIfChanged(grid, snapshot);
    }

    private void AttachGroupSelection(DataGrid grid)
    {
        grid.AddHandler(InputElement.PointerPressedEvent, OnGroupExpanderPreviewPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: false);
        grid.AddHandler(InputElement.PointerPressedEvent, OnGroupExpanderPointerPressedBubble, RoutingStrategies.Bubble, handledEventsToo: true);
        grid.AddHandler(InputElement.PointerReleasedEvent, OnGroupExpanderPreviewPointerReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        grid.AddHandler(InputElement.PointerCaptureLostEvent, OnGroupExpanderPointerCaptureLost, RoutingStrategies.Direct, handledEventsToo: true);
        grid.AddHandler(InputElement.KeyDownEvent, OnGroupExpanderPreviewKeyDown, RoutingStrategies.Tunnel, handledEventsToo: false);
    }

    private void DetachGroupSelection(DataGrid grid)
    {
        grid.RemoveHandler(InputElement.PointerPressedEvent, OnGroupExpanderPreviewPointerPressed);
        grid.RemoveHandler(InputElement.PointerPressedEvent, OnGroupExpanderPointerPressedBubble);
        grid.RemoveHandler(InputElement.PointerReleasedEvent, OnGroupExpanderPreviewPointerReleased);
        grid.RemoveHandler(InputElement.PointerCaptureLostEvent, OnGroupExpanderPointerCaptureLost);
        grid.RemoveHandler(InputElement.KeyDownEvent, OnGroupExpanderPreviewKeyDown);
        ResetPendingExpanderState(restoreIfDeferred: false);
        _suppressSelectionSyncDepth = 0;
        _isSynthesizingHeaderPointer = false;
        _isRestoringGroupSelection = false;
    }

    private void OnGroupExpanderPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var grid = AssociatedObject;
        if (grid == null || _isSynthesizingHeaderPointer)
        {
            return;
        }

        // Recover cleanly if a previous press on a collapsed expander ended outside the grid.
        if (_isDeferredExpanderRelease)
        {
            ResetPendingExpanderState(restoreIfDeferred: true);
        }

        if (!ShouldPreserveGroupToggleSelection || !e.GetCurrentPoint(grid).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (!TryGetGroupExpander(grid, e.Source as Visual, out var toggleButton, out var header)
            || toggleButton == null
            || header == null)
        {
            return;
        }

        _pendingExpanderSelectionSnapshot = CaptureSelectedItems(grid);
        _pressedExpanderButton = toggleButton;
        _pressedGroupHeader = header;
        _isDeferredExpanderRelease = toggleButton.IsChecked != true;
        AttachPendingCaptureLostHandlers(toggleButton, e.Source as InputElement);
        _suppressSelectionSyncDepth++;
        e.Handled = true;
    }

    private void OnGroupExpanderPointerPressedBubble(object? sender, PointerPressedEventArgs e)
    {
        var grid = AssociatedObject;
        if (grid == null || _isSynthesizingHeaderPointer || _pendingExpanderSelectionSnapshot == null)
        {
            return;
        }

        if (_isDeferredExpanderRelease)
        {
            // Keep suppression via _isDeferredExpanderRelease until PointerReleased completes.
            _suppressSelectionSyncDepth = Math.Max(0, _suppressSelectionSyncDepth - 1);
            return;
        }

        var snapshot = _pendingExpanderSelectionSnapshot;
        _pendingExpanderSelectionSnapshot = null;
        try
        {
            RestoreSelectedItemsIfNeeded(grid, snapshot);
        }
        finally
        {
            _suppressSelectionSyncDepth = Math.Max(0, _suppressSelectionSyncDepth - 1);
        }

        SyncSelectionIfChanged(grid, snapshot);
    }

    private void OnGroupExpanderPreviewPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var grid = AssociatedObject;
        if (grid == null || _pressedExpanderButton == null || _pressedGroupHeader == null)
        {
            return;
        }

        var toggleButton = _pressedExpanderButton;
        var header = _pressedGroupHeader;
        var deferredSnapshot = _isDeferredExpanderRelease ? _pendingExpanderSelectionSnapshot : null;
        bool wasDeferred = _isDeferredExpanderRelease;

        DetachPendingCaptureLostHandlers();
        _pressedExpanderButton = null;
        _pressedGroupHeader = null;
        _pendingExpanderSelectionSnapshot = null;
        _isDeferredExpanderRelease = false;

        try
        {
            if (e.InitialPressMouseButton != MouseButton.Left)
            {
                if (deferredSnapshot != null)
                {
                    RestoreSelectedItemsIfNeeded(grid, deferredSnapshot);
                    SyncSelectionIfChanged(grid, deferredSnapshot);
                }

                return;
            }

            var pos = e.GetPosition(toggleButton);
            bool isInside = pos.X >= 0 && pos.Y >= 0
                && pos.X <= toggleButton.Bounds.Width
                && pos.Y <= toggleButton.Bounds.Height;
            if (!isInside)
            {
                if (deferredSnapshot != null)
                {
                    RestoreSelectedItemsIfNeeded(grid, deferredSnapshot);
                    SyncSelectionIfChanged(grid, deferredSnapshot);
                }

                return;
            }

            e.Handled = true;
            var snapshot = deferredSnapshot ?? CaptureSelectedItems(grid);
            ToggleExpanderPreservingSelection(grid, toggleButton, header, snapshot);
        }
        catch
        {
            if (wasDeferred && deferredSnapshot != null)
            {
                RestoreSelectedItemsIfNeeded(grid, deferredSnapshot);
                SyncSelectionIfChanged(grid, deferredSnapshot);
            }

            throw;
        }
    }

    private void AttachPendingCaptureLostHandlers(ToggleButton toggleButton, InputElement? sourceElement)
    {
        DetachPendingCaptureLostHandlers();
        toggleButton.AddHandler(InputElement.PointerCaptureLostEvent, OnGroupExpanderPointerCaptureLost, RoutingStrategies.Direct, handledEventsToo: true);
        if (sourceElement != null && !ReferenceEquals(sourceElement, toggleButton) && !ReferenceEquals(sourceElement, AssociatedObject))
        {
            _capturedExpanderSource = sourceElement;
            _capturedExpanderSource.AddHandler(InputElement.PointerCaptureLostEvent, OnGroupExpanderPointerCaptureLost, RoutingStrategies.Direct, handledEventsToo: true);
        }
    }

    private void DetachPendingCaptureLostHandlers()
    {
        if (_pressedExpanderButton != null)
        {
            _pressedExpanderButton.RemoveHandler(InputElement.PointerCaptureLostEvent, OnGroupExpanderPointerCaptureLost);
        }

        if (_capturedExpanderSource != null)
        {
            _capturedExpanderSource.RemoveHandler(InputElement.PointerCaptureLostEvent, OnGroupExpanderPointerCaptureLost);
            _capturedExpanderSource = null;
        }
    }

    private void OnGroupExpanderPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        if (!_isDeferredExpanderRelease && _pressedExpanderButton == null)
        {
            return;
        }

        ResetPendingExpanderState(restoreIfDeferred: _isDeferredExpanderRelease);
    }

    private void OnGroupExpanderPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        var grid = AssociatedObject;
        if (grid == null || !ShouldPreserveGroupToggleSelection || (e.Key != Key.Space && e.Key != Key.Enter))
        {
            return;
        }

        if (!TryGetGroupExpander(grid, e.Source as Visual, out var toggleButton, out var header)
            || toggleButton == null
            || header == null)
        {
            return;
        }

        e.Handled = true;
        var snapshot = CaptureSelectedItems(grid);
        ToggleExpanderPreservingSelection(grid, toggleButton, header, snapshot);
    }

    private void ToggleExpanderPreservingSelection(
        DataGrid grid,
        ToggleButton toggleButton,
        DataGridRowGroupHeader header,
        List<object> snapshot)
    {
        _suppressSelectionSyncDepth++;
        try
        {
            if (grid.SelectionMode == DataGridSelectionMode.Extended)
            {
                MoveCurrentSlotToHeaderPreservingSelection(header);
            }

            toggleButton.IsChecked = !(toggleButton.IsChecked ?? false);
            RestoreSelectedItemsIfNeeded(grid, snapshot);
        }
        finally
        {
            _suppressSelectionSyncDepth = Math.Max(0, _suppressSelectionSyncDepth - 1);
        }

        SyncSelectionIfChanged(grid, snapshot);
    }

    private void SetRowGroupExpandedPreservingSelection(DataGrid grid, DataGridCollectionViewGroup group, bool isExpanded)
    {
        if (grid.SelectionMode == DataGridSelectionMode.Extended)
        {
            var header = FindVisibleGroupHeader(grid, group);
            if (header != null)
            {
                MoveCurrentSlotToHeaderPreservingSelection(header);
            }
        }

        if (isExpanded)
        {
            grid.ExpandRowGroup(group, true);
        }
        else
        {
            grid.CollapseRowGroup(group, true);
        }
    }

    private void MoveCurrentSlotToHeaderPreservingSelection(DataGridRowGroupHeader header)
    {
        var root = TopLevel.GetTopLevel(header) as Visual ?? header;
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
        var properties = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        var args = new PointerPressedEventArgs(header, pointer, root, new Point(0, 0), 0, properties, KeyModifiers.Control)
        {
            Handled = true
        };

        _isSynthesizingHeaderPointer = true;
        try
        {
            header.RaiseEvent(args);
        }
        finally
        {
            _isSynthesizingHeaderPointer = false;
        }
    }

    private void ResetPendingExpanderState(bool restoreIfDeferred)
    {
        var grid = AssociatedObject;
        var deferredSnapshot = _isDeferredExpanderRelease ? _pendingExpanderSelectionSnapshot : null;
        DetachPendingCaptureLostHandlers();
        _pressedExpanderButton = null;
        _pressedGroupHeader = null;
        _pendingExpanderSelectionSnapshot = null;
        _isDeferredExpanderRelease = false;

        if (restoreIfDeferred && grid != null && deferredSnapshot != null)
        {
            RestoreSelectedItemsIfNeeded(grid, deferredSnapshot);
            SyncSelectionIfChanged(grid, deferredSnapshot);
        }
    }

    private void SyncSelectionIfChanged(DataGrid grid, List<object> previousSnapshot)
    {
        var current = CaptureSelectedItems(grid);
        if (SelectionSequenceEquals(current, previousSnapshot))
        {
            return;
        }

        SyncSelectionToTargets(grid);
    }

    private void RestoreSelectedItemsIfNeeded(DataGrid grid, List<object> snapshot)
    {
        if (snapshot.Count == 0)
        {
            return;
        }

        var validItems = BuildValidItemSet(grid);
        var toRestore = new List<object>(snapshot.Count);
        foreach (var item in snapshot)
        {
            if (validItems.Contains(item))
            {
                toRestore.Add(item);
            }
        }

        if (toRestore.Count == 0)
        {
            return;
        }

        var current = CaptureSelectedItems(grid);
        if (SelectionSequenceEquals(current, toRestore))
        {
            return;
        }

        _isRestoringGroupSelection = true;
        try
        {
            if (grid.SelectionMode == DataGridSelectionMode.Single)
            {
                grid.SelectedItem = toRestore[^1];
                return;
            }

            grid.SelectedItems.Clear();

            var visibleItemSet = BuildVisibleRowItemSet(grid);
            object? firstVisibleSelected = null;
            foreach (var item in toRestore)
            {
                if (visibleItemSet.Contains(item))
                {
                    firstVisibleSelected = item;
                    break;
                }
            }

            if (firstVisibleSelected != null)
            {
                grid.SelectedItems.Add(firstVisibleSelected);
                foreach (var item in toRestore)
                {
                    if (!Equals(item, firstVisibleSelected))
                    {
                        grid.SelectedItems.Add(item);
                    }
                }
            }
            else
            {
                object? tempAnchor = visibleItemSet.FirstOrDefault();
                if (tempAnchor != null)
                {
                    grid.SelectedItems.Add(tempAnchor);
                }

                foreach (var item in toRestore)
                {
                    grid.SelectedItems.Add(item);
                }

                if (tempAnchor != null)
                {
                    grid.SelectedItems.Remove(tempAnchor);
                }
            }
        }
        finally
        {
            _isRestoringGroupSelection = false;
        }
    }

    private static void SetAllRowGroupsExpandedDirect(DataGrid grid, bool isExpanded)
    {
        var groups = grid.CollectionView?.Groups;
        if (groups == null)
        {
            return;
        }

        foreach (var group in groups.OfType<DataGridCollectionViewGroup>())
        {
            if (isExpanded)
            {
                grid.ExpandRowGroup(group, true);
            }
            else
            {
                grid.CollapseRowGroup(group, true);
            }
        }
    }

    private static List<object> CaptureSelectedItems(DataGrid grid)
    {
        var result = new List<object>();
        if (grid.SelectedItems != null)
        {
            foreach (var item in grid.SelectedItems)
            {
                if (item != null)
                {
                    result.Add(item);
                }
            }
        }

        return result;
    }

    private static bool SelectionSequenceEquals(List<object> left, List<object> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int i = 0; i < left.Count; i++)
        {
            if (!Equals(left[i], right[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static HashSet<object> BuildValidItemSet(DataGrid grid)
    {
        var set = new HashSet<object>();
        if (grid.CollectionView is IEnumerable view)
        {
            foreach (var item in view)
            {
                if (item != null)
                {
                    set.Add(item);
                }
            }
        }
        else if (grid.ItemsSource is IEnumerable source)
        {
            foreach (var item in source)
            {
                if (item != null)
                {
                    set.Add(item);
                }
            }
        }

        return set;
    }

    private static HashSet<object> BuildVisibleRowItemSet(DataGrid grid)
    {
        var set = new HashSet<object>();
        foreach (var row in grid.GetVisualDescendants().OfType<DataGridRow>())
        {
            if (row.IsVisible && row.DataContext != null)
            {
                set.Add(row.DataContext);
            }
        }

        return set;
    }

    private static DataGridRowGroupHeader? FindVisibleGroupHeader(DataGrid grid, DataGridCollectionViewGroup group)
    {
        foreach (var header in grid.GetVisualDescendants().OfType<DataGridRowGroupHeader>())
        {
            if (ReferenceEquals(header.DataContext, group))
            {
                return header;
            }
        }

        return null;
    }

    private static bool TryGetGroupExpander(
        DataGrid grid,
        Visual? source,
        out ToggleButton? toggleButton,
        out DataGridRowGroupHeader? header)
    {
        toggleButton = null;
        header = null;
        Visual? current = source;
        while (current != null && !ReferenceEquals(current, grid))
        {
            if (toggleButton == null && current is ToggleButton tb && tb.Name == ExpanderButtonPartName)
            {
                toggleButton = tb;
            }

            if (current is DataGridRowGroupHeader groupHeader)
            {
                if (toggleButton != null)
                {
                    header = groupHeader;
                    return true;
                }

                return false;
            }

            current = current.GetVisualParent();
        }

        return false;
    }
}
