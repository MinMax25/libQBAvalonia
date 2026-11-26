using System.Collections.ObjectModel;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Logging;
using Avalonia.Styling;
using Avalonia.Xaml.Interactivity;
using libQBAvalonia.Behaviors;
using libQBAvalonia.Controls;
using Xunit;

namespace libQBAvalonia.Tests;

public sealed class DataGridCountTests
{
    [Fact]
    public async Task CountsFollowFiltersSourceAndSelectionWithoutEnumeratingRealizedRows()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var source = new ObservableCollection<int>(Enumerable.Range(1, 128));
            var view = new DataGridCollectionView(source);
            var grid = new DataGrid { SelectionMode = DataGridSelectionMode.Extended };
            var counts = new DataGridExtendBehavior { CountsOnly = true };
            Interaction.GetBehaviors(grid).Add(counts);
            AssertCounts(counts, 0, 0, 0, false);

            grid.ItemsSource = view;
            var bar = new DataGridStatusBar { Counts = counts, SelectedLabel = "Picked" };
            var window = Show(grid, bar);
            try
            {
                grid.SelectedItems.Clear();
                AssertCounts(counts, 128, 128, 0, false);
                Assert.Equal("Rows: 128", bar.FindControl<TextBlock>("RowsText")!.Text);
                grid.ScrollIntoView(source[^1], null);
                window.UpdateLayout();
                AssertCounts(counts, 128, 128, 0, false);

                grid.SelectedItems.Add(1);
                grid.SelectedItems.Add(2);
                AssertCounts(counts, 128, 128, 2, false);
                Assert.Equal("Picked: 2", bar.FindControl<TextBlock>("SelectedText")!.Text);
                grid.SelectedItems.Clear();

                view.Filter = _ => true;
                AssertCounts(counts, 128, 128, grid.SelectedItems.Count, true);
                Assert.Equal("Rows: 128 / 128", bar.FindControl<TextBlock>("RowsText")!.Text);
                view.Filter = item => (int)item <= 5;
                source.Add(129); // This change cannot change the filtered view.
                AssertCounts(counts, 129, 5, grid.SelectedItems.Count, true);
                source.Remove(1);
                AssertCounts(counts, 128, 4, grid.SelectedItems.Count, true);

                view.Filter = _ => false;
                AssertCounts(counts, 128, 0, 0, true);
                Assert.Equal("Rows: 0 / 128", bar.FindControl<TextBlock>("RowsText")!.Text);
                view.Filter = null;
                AssertCounts(counts, 128, 128, grid.SelectedItems.Count, false);
                source.Clear();
                AssertCounts(counts, 0, 0, 0, false);
                Assert.Equal("Rows: 0", bar.FindControl<TextBlock>("RowsText")!.Text);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task GroupExpansionDoesNotChangeDataCountsWithOrWithoutAFilter()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var rows = new[] { new Row("A", 1), new Row("A", 2), new Row("B", 3) };
            var view = new DataGridCollectionView(rows);
            view.GroupDescriptions.Add(new DataGridPathGroupDescription(nameof(Row.Group)));
            var grid = new DataGrid { ItemsSource = view, SelectionMode = DataGridSelectionMode.Extended };
            var counts = new DataGridExtendBehavior();
            Interaction.GetBehaviors(grid).Add(counts);
            var window = Show(grid, new DataGridStatusBar { Counts = counts });
            try
            {
                grid.SelectedItems.Clear();
                grid.SelectedItems.Add(rows[0]);
                grid.SelectedItems.Add(rows[2]);
                AssertCounts(counts, 3, 3, 2, false);
                var groups = view.Groups.OfType<DataGridCollectionViewGroup>().ToArray();
                Assert.Equal(2, groups.Length);

                grid.CollapseRowGroup(groups[0], true);
                AssertCounts(counts, 3, 3, grid.SelectedItems.Count, false);
                grid.ExpandRowGroup(groups[0], true);
                AssertCounts(counts, 3, 3, grid.SelectedItems.Count, false);

                view.SortDescriptions.Add(DataGridSortDescription.FromPath(nameof(Row.Number)));
                AssertCounts(counts, 3, 3, grid.SelectedItems.Count, false);
                view.Filter = item => ((Row)item).Number > 1;
                foreach (var group in view.Groups.OfType<DataGridCollectionViewGroup>())
                {
                    grid.CollapseRowGroup(group, true);
                }
                AssertCounts(counts, 3, 2, grid.SelectedItems.Count, true);
                foreach (var group in view.Groups.OfType<DataGridCollectionViewGroup>())
                {
                    grid.ExpandRowGroup(group, true);
                }
                AssertCounts(counts, 3, 2, grid.SelectedItems.Count, true);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task RebindingAndReattachingFollowTheCurrentSourceAndPreserveDisplayBinding()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var oldRows = new ObservableCollection<int> { 1, 2 };
            var newRows = new ObservableCollection<int> { 3 };
            var grid = new DataGrid { DataContext = new Source(oldRows) };
            grid.Bind(DataGrid.ItemsSourceProperty, new Binding(nameof(Source.Rows)));
            var counts = new DataGridExtendBehavior();
            var behaviors = Interaction.GetBehaviors(grid);
            behaviors.Add(counts);
            var bar = new DataGridStatusBar { Grid = grid };
            var window = Show(grid, bar);
            try
            {
                AssertCounts(counts, 2, 2, grid.SelectedItems.Count, false);
                grid.DataContext = new Source(newRows);
                oldRows.Clear();
                AssertCounts(counts, 1, 1, grid.SelectedItems.Count, false);
                counts.TotalCountOverride = 20;
                counts.IsFilteredOverride = true;
                Assert.Equal("Rows: 1 / 20", bar.FindControl<TextBlock>("RowsText")!.Text);
                counts.TotalCountOverride = null;
                counts.IsFilteredOverride = null;

                behaviors.Remove(counts);
                newRows.Add(4);
                AssertCounts(counts, 0, 0, 0, false);
                Assert.Null(bar.Counts);
                behaviors.Add(counts);
                Assert.Same(counts, bar.Counts);
                AssertCounts(counts, 2, 2, grid.SelectedItems.Count, false);
                newRows.Add(5);
                Assert.Equal("Rows: 3", bar.FindControl<TextBlock>("RowsText")!.Text);

                var panel = Assert.IsType<DockPanel>(window.Content);
                panel.Children.Remove(grid);
                newRows.Add(6);
                panel.Children.Add(grid);
                window.UpdateLayout();
                AssertCounts(counts, 4, 4, grid.SelectedItems.Count, false);
                grid.DataContext = null;
                AssertCounts(counts, 0, 0, 0, false);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task StatusBarLifecycleProducesNoBindingErrorsAndTracksCounts()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var bindingLogs = new List<string>();
            var originalSink = Logger.Sink;
            Logger.Sink = new BindingLogCaptureSink(originalSink, bindingLogs);
            try
            {
                // 1. 初期化直後（Counts == null）
                var bar = new DataGridStatusBar();
                Assert.Null(bar.Counts);
                Assert.Equal("Rows: 0", bar.FindControl<TextBlock>("RowsText")!.Text);
                Assert.Equal("Selected: 0", bar.FindControl<TextBlock>("SelectedText")!.Text);

                // 2. Behavior未接続のDataGridでVisualTreeへAttach（Counts == null）
                var rows1 = new ObservableCollection<int> { 1, 2, 3 };
                var rows2 = new ObservableCollection<int> { 10, 20 };
                var grid = new DataGrid
                {
                    DataContext = new Source(rows1),
                    SelectionMode = DataGridSelectionMode.Extended
                };
                grid.Bind(DataGrid.ItemsSourceProperty, new Binding(nameof(Source.Rows)));
                bar.Grid = grid;
                var window = Show(grid, bar);
                try
                {
                    Assert.Null(bar.Counts);
                    Assert.Equal("Rows: 0", bar.FindControl<TextBlock>("RowsText")!.Text);
                    Assert.Equal("Selected: 0", bar.FindControl<TextBlock>("SelectedText")!.Text);

                    // 3. Behavior接続後に件数・選択数・ラベル変更へ追従
                    var behavior1 = new DataGridExtendBehavior();
                    var behaviors = Interaction.GetBehaviors(grid);
                    behaviors.Add(behavior1);
                    window.UpdateLayout();
                    Assert.Same(behavior1, bar.Counts);
                    grid.SelectedItems.Clear();
                    grid.SelectedItems.Add(1);
                    grid.SelectedItems.Add(2);
                    Assert.Equal("Rows: 3", bar.FindControl<TextBlock>("RowsText")!.Text);
                    Assert.Equal("Selected: 2", bar.FindControl<TextBlock>("SelectedText")!.Text);

                    bar.RowsLabel = "Items";
                    bar.SelectedLabel = "Picked";
                    Assert.Equal("Items: 3", bar.FindControl<TextBlock>("RowsText")!.Text);
                    Assert.Equal("Picked: 2", bar.FindControl<TextBlock>("SelectedText")!.Text);

                    // 4. Behavior差し替え（削除→Counts=null→新Behavior接続）
                    behaviors.Remove(behavior1);
                    Assert.Null(bar.Counts);
                    Assert.Equal("Items: 0", bar.FindControl<TextBlock>("RowsText")!.Text);
                    Assert.Equal("Picked: 0", bar.FindControl<TextBlock>("SelectedText")!.Text);

                    var behavior2 = new DataGridExtendBehavior();
                    behaviors.Add(behavior2);
                    Assert.Same(behavior2, bar.Counts);
                    Assert.Equal("Items: 3", bar.FindControl<TextBlock>("RowsText")!.Text);
                    Assert.Equal("Picked: 2", bar.FindControl<TextBlock>("SelectedText")!.Text);

                    // 旧Behaviorのプロパティ変更がStatusBarへ影響しないこと
                    behavior1.TotalCountOverride = 999;
                    behavior1.IsFilteredOverride = true;
                    Assert.Equal("Items: 3", bar.FindControl<TextBlock>("RowsText")!.Text);

                    // 5. DataContext変更とnull化
                    grid.DataContext = new Source(rows2);
                    Assert.Equal("Items: 2", bar.FindControl<TextBlock>("RowsText")!.Text);
                    grid.DataContext = null;
                    Assert.Equal("Items: 0", bar.FindControl<TextBlock>("RowsText")!.Text);
                    grid.DataContext = new Source(rows2);
                    Assert.Equal("Items: 2", bar.FindControl<TextBlock>("RowsText")!.Text);

                    // 6. 画面切替（Detach→再Attach）
                    var originalContent = window.Content;
                    window.Content = new Border();
                    window.UpdateLayout();
                    rows2.Add(30);
                    window.Content = originalContent;
                    window.UpdateLayout();
                    Assert.Same(behavior2, bar.Counts);
                    Assert.Equal("Items: 3", bar.FindControl<TextBlock>("RowsText")!.Text);

                    // 7. Grid参照のクリア→再設定
                    bar.Grid = null;
                    Assert.Null(bar.Counts);
                    Assert.Equal("Items: 0", bar.FindControl<TextBlock>("RowsText")!.Text);
                    Assert.Equal("Picked: 0", bar.FindControl<TextBlock>("SelectedText")!.Text);
                    bar.Grid = grid;
                    Assert.Same(behavior2, bar.Counts);
                    Assert.Equal("Items: 3", bar.FindControl<TextBlock>("RowsText")!.Text);
                }
                finally
                {
                    window.Close();
                }

                Assert.Empty(bindingLogs);
            }
            finally
            {
                Logger.Sink = originalSink;
            }
        }, CancellationToken.None);
    }

    private sealed class BindingLogCaptureSink(ILogSink? inner, List<string> bindingLogs) : ILogSink
    {
        public bool IsEnabled(LogEventLevel level, string area)
            => area == LogArea.Binding || (inner?.IsEnabled(level, area) ?? false);

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate)
        {
            if (area == LogArea.Binding)
            {
                bindingLogs.Add($"[{level}] {messageTemplate}");
            }

            inner?.Log(level, area, source, messageTemplate);
        }

        public void Log(LogEventLevel level, string area, object? source, string messageTemplate, params object?[] propertyValues)
        {
            if (area == LogArea.Binding)
            {
                bindingLogs.Add($"[{level}] {messageTemplate} ({string.Join(", ", propertyValues)})");
            }

            inner?.Log(level, area, source, messageTemplate, propertyValues);
        }
    }

    private static Window Show(DataGrid grid, DataGridStatusBar bar)
    {
        DockPanel.SetDock(bar, Dock.Bottom);
        var window = new Window
        {
            Width = 400,
            Height = 220,
            RequestedThemeVariant = ThemeVariant.Dark,
            Content = new DockPanel { Children = { bar, grid } }
        };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static void AssertCounts(DataGridExtendBehavior counts, int total, int visible, int selected, bool filtered)
    {
        Assert.Equal((total, visible, selected, filtered),
            (counts.TotalCount, counts.VisibleCount, counts.SelectedCount, counts.IsFiltered));
    }

    private sealed record Row(string Group, int Number);
    private sealed record Source(ObservableCollection<int> Rows);
}
