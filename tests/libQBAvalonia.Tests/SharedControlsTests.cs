using System.Collections;
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Avalonia.Xaml.Interactivity;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using libQBAvalonia.Behaviors;
using libQBAvalonia.Controls;
using libQBAvalonia.DialogServices;
using libQBAvalonia.Localization;
using Xunit;

namespace libQBAvalonia.Tests;

public sealed class SharedControlsTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData(DayOfWeek.Monday, false)]
    [InlineData(0, true)]
    [InlineData(99, true)]
    public async Task ClearPreservesTheSelectionBindingAndDoesNotOpenThePopup(object? clearValue, bool selectByKey)
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            object first = selectByKey ? 60 : clearValue is DayOfWeek ? DayOfWeek.Friday : "first";
            object next = selectByKey ? 62 : clearValue is DayOfWeek ? DayOfWeek.Saturday : "next";
            object[] choices = selectByKey
                ? [new Choice(60), new Choice(0), new Choice(62)]
                : clearValue == null ? [first, next] : [first, clearValue, next];
            var selection = new SelectionModel { Value = first };
            var comboBox = new ComboBox { ItemsSource = choices, Width = 220 };
            AvaloniaProperty<object?> property = selectByKey ? ComboBox.SelectedValueProperty : ComboBox.SelectedItemProperty;
            if (selectByKey)
            {
                comboBox.SelectedValueBinding = new Binding(nameof(Choice.Key));
                ComboBoxHelper.SetClearTarget(comboBox, ComboBoxClearTarget.SelectedValue);
            }

            comboBox.Bind(property, new Binding(nameof(SelectionModel.Value)) { Source = selection, Mode = BindingMode.TwoWay });
            ComboBoxHelper.SetIsClearEnabled(comboBox, true);
            ComboBoxHelper.SetClearValue(comboBox, clearValue);
            ComboBoxHelper.SetClearButtonText(comboBox, "Reset chooser");
            var window = Show(comboBox);
            try
            {
                var button = ClearButton(comboBox);
                Assert.True(button.IsVisible);
                Assert.Equal("Reset chooser", AutomationProperties.GetName(button));
                Click(window, button);
                Assert.False(comboBox.IsDropDownOpen);

                bool missingKey = Equals(clearValue, 99);
                Assert.Equal(missingKey ? first : clearValue, selection.Value);
                Assert.Equal(missingKey, button.IsVisible);

                selection.Value = next;
                Assert.Equal(next, comboBox.GetValue(property));
                Assert.True(button.IsVisible);

                ComboBoxHelper.SetIsClearEnabled(comboBox, false);
                window.UpdateLayout();
                Assert.DoesNotContain(comboBox.GetVisualDescendants().OfType<Button>(), candidate => candidate.Name == "ClearButton");
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ClearCanUseACommandWithoutAnItemAndTracksCanExecute()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            int invocations = 0;
            bool canExecute = false;
            var command = new RelayCommand(() => invocations++, () => canExecute);
            var comboBox = new ComboBox { Width = 220, ItemsSource = new[] { "Connected" } };
            ComboBoxHelper.SetIsClearEnabled(comboBox, true);
            ComboBoxHelper.SetCanClear(comboBox, true);
            ComboBoxHelper.SetClearCommand(comboBox, command);
            var window = Show(comboBox);
            try
            {
                var button = ClearButton(comboBox);
                Assert.True(button.IsVisible);
                Assert.False(button.IsEffectivelyEnabled);
                canExecute = true;
                command.NotifyCanExecuteChanged();
                Assert.True(button.IsEffectivelyEnabled);
                Assert.True(button.Focus());
                button.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                button.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Enter });
                Assert.Equal(1, invocations);
                Assert.False(comboBox.IsDropDownOpen);
                Assert.True(comboBox.IsFocused);
                ComboBoxHelper.SetCanClear(comboBox, false);
                Assert.False(button.IsVisible);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ColorPickerPublishesLiveColorAndClosesOnceWhenDetached()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var selection = new SelectionModel { Value = Colors.Red };
            var picker = new FlyoutColorPicker { Width = 140, Height = 32, DataContext = selection };
            picker.Bind(FlyoutColorPicker.ColorProperty, new Binding(nameof(SelectionModel.Value)));
            int opened = 0;
            int closed = 0;
            picker.FlyoutOpened += (_, _) => opened++;
            picker.FlyoutClosed += (_, _) => closed++;
            var window = Show(picker, ThemeVariant.Dark);
            try
            {
                var button = Assert.Single(picker.GetVisualDescendants().OfType<DropDownButton>());
                var flyout = Assert.IsType<Flyout>(button.Flyout);
                var editor = Assert.IsType<ColorView>(flyout.Content);
                Click(window, button);
                Assert.Equal(1, opened);
                Assert.Equal(Colors.Red, editor.Color);
                var translucent = Color.FromArgb(128, 32, 64, 96);
                editor.SetCurrentValue(ColorView.ColorProperty, translucent);
                Assert.Equal(translucent, picker.Color);
                Assert.Equal(translucent, selection.Value);
                window.Content = null;
                Assert.Equal(1, closed);

                var second = new SelectionModel { Value = Colors.Green };
                picker.DataContext = second;
                window.Content = picker;
                window.UpdateLayout();
                Click(window, button);
                Assert.Equal(2, opened);
                Assert.Equal(Colors.Green, editor.Color);
                editor.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.Equal(2, closed);
                Assert.False(flyout.IsOpen);
                Assert.Equal(translucent, selection.Value);
                Assert.Equal(Colors.Green, second.Value);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task GridSelectionAndDeleteCommandsAttachAndDetachTogether()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var grid = new DataGrid { ItemsSource = new[] { new Choice(10), new Choice(20) } };
            var rows = new ArrayList();
            var counts = new List<int>();
            int deleted = 0;
            var behavior = new DataGridExtendBehavior
            {
                SelectedRows = rows,
                SelectionChangedCommand = new RelayCommand<int>(counts.Add),
                DeleteCommand = new RelayCommand<IList>(items => deleted += items?.Count ?? 0)
            };
            var behaviors = Interaction.GetBehaviors(grid);
            behaviors.Add(behavior);
            var window = Show(grid);
            try
            {
                grid.SelectedIndex = 0;
                Assert.Same(grid.SelectedItem, behavior.SelectedRow);
                Assert.Single(rows);
                Assert.Equal(new[] { 1 }, counts);
                grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete });
                Assert.Equal(1, deleted);

                behaviors.Remove(behavior);
                grid.SelectedIndex = 1;
                grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete });
                Assert.Equal(new[] { 1 }, counts);
                Assert.Equal(1, deleted);
                Assert.Empty(rows);

                behaviors.Add(behavior);
                grid.SelectedIndex = 0;
                Assert.Equal(new[] { 1, 1 }, counts);
                grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete });
                Assert.Equal(2, deleted);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ClearThemePreservesNormalComboBoxPopupAndKeyboardSelection()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var comboBox = new ComboBox { Width = 210, ItemsSource = new[] { "First", "Second" }, SelectedIndex = 0 };
            ComboBoxHelper.SetIsClearEnabled(comboBox, true);
            var window = Show(comboBox);
            try
            {
                Assert.True(comboBox.Focus());
                comboBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.F4 });
                Assert.True(comboBox.IsDropDownOpen);
                var popup = Assert.Single(comboBox.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Popup>());
                Assert.True(popup.IsOpen);
                Assert.NotNull(comboBox.ContainerFromIndex(0));
                comboBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                Assert.False(popup.IsOpen);
                comboBox.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down });
                Assert.Equal("Second", comboBox.SelectedItem);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task GridEnterEndsEditingBeforeDeleteCanExecute()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var grid = new DataGrid { AutoGenerateColumns = false };
            var column = new DataGridTextColumn { Binding = new Binding(nameof(EditableRow.Text)) { Mode = BindingMode.TwoWay } };
            grid.Columns.Add(column);
            var row = new EditableRow { Text = "First" };
            grid.ItemsSource = new ObservableCollection<EditableRow> { row };
            int deleted = 0;
            var behavior = new DataGridExtendBehavior
            {
                DeleteCommand = new RelayCommand(() => deleted++)
            };
            Interaction.GetBehaviors(grid).Add(behavior);
            var window = Show(grid);
            try
            {
                var cell = Assert.Single(grid.GetVisualDescendants().OfType<DataGridCell>(), candidate => candidate.Content is TextBlock);
                Click(window, cell);
                Assert.Same(column, grid.CurrentColumn);
                Assert.True(grid.BeginEdit());
                Assert.True(behavior.IsEditing);
                window.UpdateLayout();
                var editor = Assert.Single(grid.GetVisualDescendants().OfType<TextBox>());
                editor.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete });
                Assert.Equal(0, deleted);
                editor.Text = "Edited";
                editor.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                Assert.False(behavior.IsEditing);
                Assert.Equal("Edited", row.Text);
                grid.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Delete });
                Assert.Equal(1, deleted);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OptedInTextBoxClearsWithoutFocusAndKeepsItsTwoWayBinding(bool dark)
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var model = new SelectionModel { Value = "Filter" };
            var filter = new TextBox();
            filter.Classes.Add("qb-clear-text");
            filter.Bind(TextBox.TextProperty, new Binding(nameof(SelectionModel.Value)) { Source = model, Mode = BindingMode.TwoWay });
            var standard = new TextBox { Text = "Standard" };
            standard.Classes.Add("clearButton");
            var other = new TextBox { Text = "Unchanged" };
            var panel = new StackPanel { Children = { filter, standard, other } };
            var window = Show(panel, dark ? ThemeVariant.Dark : ThemeVariant.Light);
            try
            {
                Assert.True(other.Focus());
                window.UpdateLayout();
                Assert.False(filter.IsFocused);
                Assert.Null(standard.InnerRightContent);
                Assert.Null(other.InnerRightContent);
                Button button = FindClearTextButton(filter);
                Assert.Equal("Clear text", AutomationProperties.GetName(button));
                Click(window, button);
                Assert.Equal(string.Empty, model.Value);
                Assert.Equal(string.Empty, filter.Text);
                window.UpdateLayout();
                Assert.Null(filter.InnerRightContent);

                model.Value = "   ";
                window.UpdateLayout();
                Assert.Equal("   ", filter.Text);
                button = FindClearTextButton(filter);
                Assert.True(button.Focus());
                button.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
                button.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.Enter });
                Assert.Equal(string.Empty, model.Value);

                Assert.True(standard.Focus());
                window.UpdateLayout();
                Assert.NotNull(standard.InnerRightContent);
                Assert.Equal("Standard", standard.Text);
                Assert.Equal("Unchanged", other.Text);
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ClearTextButtonUsesTheProvidedTextAndFollowsLanguageChanges()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var original = DialogTextProvider.ClearButtonTooltip;
            var text = "消去";
            DialogTextProvider.ClearButtonTooltip = () => text;
            var box = new TextBox { Text = "Filter" };
            box.Classes.Add("qb-clear-text");
            var window = Show(box);
            try
            {
                var button = FindClearTextButton(box);
                Assert.Equal("消去", AutomationProperties.GetName(button));
                Assert.Equal("消去", ToolTip.GetTip(button));

                text = "Löschen";
                LocalizationManager.Instance.SetCulture(CultureInfo.CurrentUICulture.Name);
                window.UpdateLayout();
                Assert.Equal("Löschen", AutomationProperties.GetName(button));
                Assert.Equal("Löschen", ToolTip.GetTip(button));
            }
            finally
            {
                DialogTextProvider.ClearButtonTooltip = original;
                LocalizationManager.Instance.SetCulture(CultureInfo.CurrentUICulture.Name);
                window.Close();
            }
        }, CancellationToken.None);
    }

    [Fact]
    public async Task ColorPickerNameCanBeReplacedByTheApplication()
    {
        await HeadlessTestSession.Instance.Value.Dispatch(() =>
        {
            var picker = new FlyoutColorPicker { Width = 140, Height = 32 };
            var window = Show(picker);
            try
            {
                var trigger = Assert.Single(picker.GetVisualDescendants().OfType<DropDownButton>());
                Assert.Equal("Color", AutomationProperties.GetName(trigger));

                AutomationProperties.SetName(picker, "色");
                Assert.Equal("色", AutomationProperties.GetName(picker));
                Assert.Equal("色", AutomationProperties.GetName(trigger));

                var model = new SelectionModel { Value = "Part color" };
                picker.Bind(AutomationProperties.NameProperty, new Binding(nameof(SelectionModel.Value)) { Source = model });
                Assert.Equal("Part color", AutomationProperties.GetName(trigger));
                model.Value = "パートの色";
                Assert.Equal("パートの色", AutomationProperties.GetName(trigger));
            }
            finally
            {
                window.Close();
            }
        }, CancellationToken.None);
    }

    private static Button FindClearTextButton(TextBox box) =>
        Assert.Single(box.GetVisualDescendants().OfType<Button>(), button => button.Name == "QbClearTextButton");

    private static Window Show(Control control, ThemeVariant? theme = null)
    {
        var window = new Window { Width = 600, Height = 400, Content = control, RequestedThemeVariant = theme ?? ThemeVariant.Light };
        window.Show();
        window.UpdateLayout();
        return window;
    }

    private static Button ClearButton(ComboBox comboBox) =>
        Assert.Single(comboBox.GetVisualDescendants().OfType<Button>(), button => button.Name == "ClearButton");

    private static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(point, MouseButton.Left, RawInputModifiers.None);
    }

    private sealed class SelectionModel : ObservableObject
    {
        private object? _value;

        public object? Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }
    }

    private sealed class EditableRow
    {
        public string Text { get; set; } = string.Empty;
    }

    private sealed record Choice(int Key);
}
