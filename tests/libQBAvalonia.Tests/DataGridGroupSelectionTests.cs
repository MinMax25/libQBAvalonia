using System.Collections.ObjectModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Logging;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using libQBAvalonia.Behaviors;
using libQBAvalonia.Controls;
using Xunit;

namespace libQBAvalonia.Tests;

public sealed class DataGridGroupSelectionTests
{
    private sealed record RowItem(int Id, string Group, string Name);

    private sealed class RecordingCommand : ICommand
    {
        public List<object?> Parameters { get; } = [];
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) => Parameters.Add(parameter);
    }

    private sealed class BindingLogCaptureSink(ILogSink? inner, List<string> logs) : ILogSink
    {
        public bool IsEnabled(LogEventLevel level, string area) =>
            (level >= LogEventLevel.Warning && area == LogArea.Binding) || (inner?.IsEnabled(level, area) ?? false);

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
        {
            if (level >= LogEventLevel.Warning && area == LogArea.Binding)
            {
                logs.Add($"[{level}][{area}] {messageTemplate}");
            }

            inner?.Log(level, area, source, messageTemplate);
        }

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
        {
            if (level >= LogEventLevel.Warning && area == LogArea.Binding)
            {
                logs.Add($"[{level}][{area}] {messageTemplate} ({string.Join(", ", propertyValues)})");
            }

            inner?.Log(level, area, source, messageTemplate, propertyValues);
        }
    }

    [Fact]
    public async Task ExpanderClickPreservesSingleAndMultiSelectionAcrossGroups()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var items = CreateItems();
            var view = CreateGroupedView(items);
            var selectedRows = new ObservableCollection<RowItem>();
            var selectionCmd = new RecordingCommand();
            var behavior = new DataGridExtendBehavior
            {
                SelectedRows = selectedRows,
                SelectionChangedCommand = selectionCmd
            };
            var grid = CreateGrid(view, DataGridSelectionMode.Extended, behavior);
            var bar = new DataGridStatusBar { Grid = grid };
            var bindingLogs = new List<string>();
            var originalSink = Logger.Sink;
            Logger.Sink = new BindingLogCaptureSink(originalSink, bindingLogs);
            var window = Show(grid, bar);

            try
            {
                grid.SelectedItems.Clear();
                window.UpdateLayout();

                // 1. 単一選択中に無関係グループ(Group B)を折りたたみ・再展開
                ClickRow(window, grid, items[0]);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);

                int cmdCountBefore = selectionCmd.Parameters.Count;
                ClickExpander(window, grid, "Group B");
                Assert.Equal(false, GetExpander(grid, "Group B").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                ClickExpander(window, grid, "Group B");
                Assert.Equal(true, GetExpander(grid, "Group B").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                // 2. 単一選択中に選択行を含むグループ(Group A)を折りたたみ・再展開
                ClickExpander(window, grid, "Group A");
                Assert.Equal(false, GetExpander(grid, "Group A").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                ClickExpander(window, grid, "Group A");
                Assert.Equal(true, GetExpander(grid, "Group A").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                // 3. 複数グループにまたがる複数選択 (Item 1 in Group A, Item 5 in Group B)
                ClickRow(window, grid, items[4], RawInputModifiers.Control);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4]);

                cmdCountBefore = selectionCmd.Parameters.Count;
                // 無関係グループ(Group C)・選択行を含むグループ(Group A, B)をすべて折りたたみ
                ClickExpander(window, grid, "Group C");
                ClickExpander(window, grid, "Group A");
                ClickExpander(window, grid, "Group B");
                Assert.Equal(false, GetExpander(grid, "Group A").IsChecked);
                Assert.Equal(false, GetExpander(grid, "Group B").IsChecked);
                Assert.Equal(false, GetExpander(grid, "Group C").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                // 再展開しても選択が維持されること
                ClickExpander(window, grid, "Group A");
                Assert.Equal(true, GetExpander(grid, "Group A").IsChecked);
                Assert.Equal(false, GetExpander(grid, "Group B").IsChecked);
                Assert.Equal(false, GetExpander(grid, "Group C").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4]);

                ClickExpander(window, grid, "Group B");
                ClickExpander(window, grid, "Group C");
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                // 4. 再展開後の Ctrl+クリックによる個別解除・追加選択
                ClickRow(window, grid, items[0], RawInputModifiers.Control);
                AssertSelection(grid, behavior, bar, selectedRows, items[4]);

                ClickRow(window, grid, items[8], RawInputModifiers.Control);
                AssertSelection(grid, behavior, bar, selectedRows, items[4], items[8]);

                // 5. Shift+クリックによる範囲選択
                ClickRow(window, grid, items[4]);
                ClickRow(window, grid, items[6], RawInputModifiers.Shift);
                AssertSelection(grid, behavior, bar, selectedRows, items[4], items[5], items[6]);

                Assert.Empty(bindingLogs);
            }
            finally
            {
                Logger.Sink = originalSink;
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SingleSelectionModePreservesSelectionForUnrelatedGroupToggle()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var items = CreateItems();
            var view = CreateGroupedView(items);
            var selectedRows = new ObservableCollection<RowItem>();
            var selectionCmd = new RecordingCommand();
            var behavior = new DataGridExtendBehavior
            {
                SelectedRows = selectedRows,
                SelectionChangedCommand = selectionCmd
            };
            var grid = CreateGrid(view, DataGridSelectionMode.Single, behavior);
            var bar = new DataGridStatusBar { Grid = grid };
            var window = Show(grid, bar);

            try
            {
                grid.SelectedItem = null;
                window.UpdateLayout();

                ClickRow(window, grid, items[0]);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);

                int cmdCountBefore = selectionCmd.Parameters.Count;
                ClickExpander(window, grid, "Group B");
                Assert.Equal(false, GetExpander(grid, "Group B").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                ClickExpander(window, grid, "Group B");
                Assert.Equal(true, GetExpander(grid, "Group B").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task SetAllRowGroupsExpandedPreservesSelectionCountsAndSync()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var items = CreateItems();
            var view = CreateGroupedView(items);
            var selectedRows = new ObservableCollection<RowItem>();
            var selectionCmd = new RecordingCommand();
            var behavior = new DataGridExtendBehavior
            {
                SelectedRows = selectedRows,
                SelectionChangedCommand = selectionCmd
            };
            var grid = CreateGrid(view, DataGridSelectionMode.Extended, behavior);
            var bar = new DataGridStatusBar { Grid = grid };
            var window = Show(grid, bar);

            try
            {
                grid.SelectedItems.Clear();
                window.UpdateLayout();

                ClickRow(window, grid, items[0]);
                ClickRow(window, grid, items[5], RawInputModifiers.Control);
                ClickRow(window, grid, items[10], RawInputModifiers.Control);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[5], items[10]);

                int cmdCountBefore = selectionCmd.Parameters.Count;

                // 全折りたたみ
                DataGridExtendBehavior.SetAllRowGroupsExpanded(grid, false);
                window.UpdateLayout();
                Assert.Equal(false, GetExpander(grid, "Group A").IsChecked);
                Assert.Equal(false, GetExpander(grid, "Group B").IsChecked);
                Assert.Equal(false, GetExpander(grid, "Group C").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[5], items[10]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                // 全展開
                DataGridExtendBehavior.SetAllRowGroupsExpanded(grid, true);
                window.UpdateLayout();
                Assert.Equal(true, GetExpander(grid, "Group A").IsChecked);
                Assert.Equal(true, GetExpander(grid, "Group B").IsChecked);
                Assert.Equal(true, GetExpander(grid, "Group C").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[5], items[10]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task NonGroupedDataGridAndFilterSortDeleteRemainUnaffected()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            // 1. グループ化されていない DataGrid への副作用なし
            var flatItems = CreateItems();
            var flatSelected = new ObservableCollection<RowItem>();
            var flatBehavior = new DataGridExtendBehavior { SelectedRows = flatSelected };
            var flatGrid = CreateGrid(flatItems, DataGridSelectionMode.Extended, flatBehavior);
            var flatBar = new DataGridStatusBar { Grid = flatGrid };
            var flatWindow = Show(flatGrid, flatBar);

            try
            {
                flatGrid.SelectedItems.Clear();
                flatWindow.UpdateLayout();

                ClickRow(flatWindow, flatGrid, flatItems[0]);
                ClickRow(flatWindow, flatGrid, flatItems[2], RawInputModifiers.Control);
                Assert.Equal(new[] { flatItems[0], flatItems[2] }, flatGrid.SelectedItems.Cast<RowItem>().OrderBy(x => x.Id).ToArray());
                Assert.Equal(new[] { flatItems[0], flatItems[2] }, flatSelected.OrderBy(x => x.Id).ToArray());
                Assert.Equal(2, flatBehavior.SelectedCount);
            }
            finally
            {
                flatWindow.Close();
            }

            // 2. グループ化 DataGrid のフィルター・ソート・削除が正常に機能すること
            var items = CreateItems();
            var view = CreateGroupedView(items);
            var selectedRows = new ObservableCollection<RowItem>();
            var behavior = new DataGridExtendBehavior { SelectedRows = selectedRows };
            var grid = CreateGrid(view, DataGridSelectionMode.Extended, behavior);
            var bar = new DataGridStatusBar { Grid = grid };
            var window = Show(grid, bar);

            try
            {
                grid.SelectedItems.Clear();
                window.UpdateLayout();

                ClickRow(window, grid, items[0]);
                ClickRow(window, grid, items[4], RawInputModifiers.Control);
                ClickExpander(window, grid, "Group A");
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4]);

                // 折りたたまれた選択行を含む削除で無効行が復元されないこと
                var targets = selectedRows.ToArray();
                foreach (var target in targets)
                {
                    items.Remove(target);
                }
                window.UpdateLayout();
                Assert.Equal(10, behavior.TotalCount);
                Assert.Equal(10, behavior.VisibleCount);
                Assert.DoesNotContain(targets[0], grid.SelectedItems.Cast<RowItem>());
                Assert.DoesNotContain(targets[1], grid.SelectedItems.Cast<RowItem>());

                // フィルター適用・解除
                view.Filter = obj => obj is RowItem r && r.Group == "Group B";
                window.UpdateLayout();
                Assert.Equal(10, behavior.TotalCount);
                Assert.Equal(3, behavior.VisibleCount);
                Assert.True(behavior.IsFiltered);

                view.Filter = null;
                window.UpdateLayout();
                Assert.Equal(10, behavior.TotalCount);
                Assert.Equal(10, behavior.VisibleCount);
                Assert.False(behavior.IsFiltered);

                // ソート
                view.SortDescriptions.Add(DataGridSortDescription.FromPath(nameof(RowItem.Name)));
                window.UpdateLayout();
                Assert.Equal(10, behavior.VisibleCount);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task BehaviorDetachReattachTemplateReapplyAndOptOutWorkCleanly()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var items = CreateItems();
            var view = CreateGroupedView(items);
            var selectedRows = new ObservableCollection<RowItem>();
            var behavior = new DataGridExtendBehavior { SelectedRows = selectedRows };
            var grid = CreateGrid(view, DataGridSelectionMode.Extended, behavior);
            var bar = new DataGridStatusBar { Grid = grid };
            var window = Show(grid, bar);

            try
            {
                grid.SelectedItems.Clear();
                window.UpdateLayout();

                // Detach / Reattach
                var behaviors = Interaction.GetBehaviors(grid);
                behaviors.Remove(behavior);
                behaviors.Add(behavior);
                window.UpdateLayout();

                // ビジュアルツリー着脱（テンプレート再適用相当）
                var panel = Assert.IsType<DockPanel>(window.Content);
                panel.Children.Remove(grid);
                window.UpdateLayout();
                panel.Children.Add(grid);
                window.UpdateLayout();

                ClickRow(window, grid, items[0]);
                ClickExpander(window, grid, "Group B");
                Assert.Equal(false, GetExpander(grid, "Group B").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0]);

                // オプトアウト (PreserveSelectionOnGroupToggle = false) で標準挙動に戻ること
                behavior.PreserveSelectionOnGroupToggle = false;
                ClickExpander(window, grid, "Group B");
                Assert.Equal(true, GetExpander(grid, "Group B").IsChecked);
                Assert.Empty(grid.SelectedItems.Cast<RowItem>());
                Assert.Empty(selectedRows);
                Assert.Equal(0, behavior.SelectedCount);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task CollapsedExpanderPointerCaptureLostRestoresSelectionAndClearsSuppression()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var items = CreateItems();
            var view = CreateGroupedView(items);
            var selectedRows = new ObservableCollection<RowItem>();
            var selectionCmd = new RecordingCommand();
            var behavior = new DataGridExtendBehavior
            {
                SelectedRows = selectedRows,
                SelectionChangedCommand = selectionCmd
            };
            var grid = CreateGrid(view, DataGridSelectionMode.Extended, behavior);
            var bar = new DataGridStatusBar { Grid = grid };
            var window = Show(grid, bar);

            try
            {
                grid.SelectedItems.Clear();
                window.UpdateLayout();

                // 1. 複数選択後、Group A を折りたたむ
                ClickRow(window, grid, items[0]);
                ClickRow(window, grid, items[4], RawInputModifiers.Control);
                ClickExpander(window, grid, "Group A");
                Assert.Equal(false, GetExpander(grid, "Group A").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4]);

                // 2. 折りたたまれた Group A の Expander を押下し、MouseUp なしで PointerCaptureLost を発生させる
                int cmdCountBefore = selectionCmd.Parameters.Count;
                var expanderA = GetExpander(grid, "Group A");
                var pt = expanderA.TranslatePoint(new Point(expanderA.Bounds.Width / 2, expanderA.Bounds.Height / 2), window)!.Value;
                window.MouseDown(pt, MouseButton.Left);
                window.UpdateLayout();

                var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, isPrimary: true);
                expanderA.RaiseEvent(new PointerCaptureLostEventArgs(expanderA, pointer));
                window.UpdateLayout();

                // 次回 PointerPressed を待たずに即座に選択状態が復帰し、不要なコマンド発火もないこと
                Assert.Equal(false, GetExpander(grid, "Group A").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4]);
                Assert.Equal(cmdCountBefore, selectionCmd.Parameters.Count);

                // 3. 抑止フラグが解除されており、直後の選択変更が即座に ViewModel・件数へ同期されること
                grid.SelectedItems.Add(items[8]);
                window.UpdateLayout();
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4], items[8]);
                Assert.Equal(cmdCountBefore + 1, selectionCmd.Parameters.Count);

                // 4. その後の通常の Expander クリックも正常に機能すること
                ClickExpander(window, grid, "Group A");
                Assert.Equal(true, GetExpander(grid, "Group A").IsChecked);
                AssertSelection(grid, behavior, bar, selectedRows, items[0], items[4], items[8]);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    private static ObservableCollection<RowItem> CreateItems()
    {
        var items = new ObservableCollection<RowItem>();
        int id = 1;
        foreach (var group in new[] { "Group A", "Group B", "Group C" })
        {
            for (int i = 0; i < 4; i++)
            {
                items.Add(new RowItem(id, group, $"Item {id}"));
                id++;
            }
        }

        return items;
    }

    private static DataGridCollectionView CreateGroupedView(ObservableCollection<RowItem> items)
    {
        var view = new DataGridCollectionView(items);
        view.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(RowItem.Group)));
        return view;
    }

    private static DataGrid CreateGrid(System.Collections.IEnumerable itemsSource, DataGridSelectionMode mode, DataGridExtendBehavior behavior)
    {
        var grid = new DataGrid
        {
            ItemsSource = itemsSource,
            SelectionMode = mode,
            AutoGenerateColumns = false,
            Width = 600,
            Height = 500
        };
        grid.Columns.Add(new DataGridTextColumn { Header = "Id", Binding = new Binding(nameof(RowItem.Id)), Width = new DataGridLength(60), IsReadOnly = true });
        grid.Columns.Add(new DataGridTextColumn { Header = "Name", Binding = new Binding(nameof(RowItem.Name)), Width = new DataGridLength(200) });
        Interaction.GetBehaviors(grid).Add(behavior);
        return grid;
    }

    private static Window Show(DataGrid grid, DataGridStatusBar bar)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(bar, Dock.Bottom);
        panel.Children.Add(bar);
        panel.Children.Add(grid);
        var window = new Window { Content = panel, Width = 700, Height = 600 };
        window.Show();
        window.Activate();
        window.UpdateLayout();
        return window;
    }

    private static void MouseClick(Window window, Control target, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        var pt = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseDown(pt, MouseButton.Left, modifiers);
        window.MouseUp(pt, MouseButton.Left, modifiers);
        window.UpdateLayout();
    }

    private static void ClickRow(Window window, DataGrid grid, RowItem item, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        var row = Assert.Single(grid.GetVisualDescendants().OfType<DataGridRow>(), r => ReferenceEquals(r.DataContext, item));
        var cell = row.GetVisualDescendants().OfType<DataGridCell>().First();
        MouseClick(window, cell, modifiers);
    }

    private static ToggleButton GetExpander(DataGrid grid, string groupName)
    {
        var header = Assert.Single(
            grid.GetVisualDescendants().OfType<DataGridRowGroupHeader>(),
            h => h.DataContext is DataGridCollectionViewGroup g && Equals(g.Key, groupName));
        return Assert.Single(header.GetVisualDescendants().OfType<ToggleButton>(), b => b.Name == "PART_ExpanderButton");
    }

    private static void ClickExpander(Window window, DataGrid grid, string groupName)
    {
        MouseClick(window, GetExpander(grid, groupName));
    }

    private static void AssertSelection(
        DataGrid grid,
        DataGridExtendBehavior behavior,
        DataGridStatusBar bar,
        ObservableCollection<RowItem> selectedRows,
        params RowItem[] expected)
    {
        var expectedSorted = expected.OrderBy(x => x.Id).ToArray();
        var actualGrid = grid.SelectedItems.Cast<RowItem>().OrderBy(x => x.Id).ToArray();
        var actualVm = selectedRows.OrderBy(x => x.Id).ToArray();

        Assert.Equal(expectedSorted, actualGrid);
        Assert.Equal(expectedSorted, actualVm);
        Assert.Same(expected.Length == 1 ? expected[0] : null, behavior.SelectedRow);
        Assert.Equal(expected.Length, behavior.SelectedCount);
        Assert.Equal(12, behavior.TotalCount);
        Assert.Equal(12, behavior.VisibleCount);
        Assert.Equal("Rows: 12", bar.FindControl<TextBlock>("RowsText")!.Text);
        Assert.Equal($"Selected: {expected.Length}", bar.FindControl<TextBlock>("SelectedText")!.Text);
    }
}
