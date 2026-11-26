using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace libQBAvalonia.Controls;

public enum ComboBoxClearTarget
{
    SelectedItem,
    SelectedValue
}

public sealed class ComboBoxHelper
{
    static ComboBoxHelper()
    {
        IsClearEnabledProperty.Changed.AddClassHandler<ComboBox>((comboBox, change) =>
        {
            ((IPseudoClasses)comboBox.Classes).Set(":qb-clear-enabled", change.GetNewValue<bool>());
        });
    }

    private ComboBoxHelper()
    {
    }

    public static readonly AttachedProperty<bool> IsClearEnabledProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxHelper, ComboBox, bool>("IsClearEnabled");

    public static readonly AttachedProperty<ComboBoxClearTarget> ClearTargetProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxHelper, ComboBox, ComboBoxClearTarget>("ClearTarget");

    public static readonly AttachedProperty<object?> ClearValueProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxHelper, ComboBox, object?>("ClearValue");

    public static readonly AttachedProperty<string> ClearButtonTextProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxHelper, ComboBox, string>("ClearButtonText", "Clear selection");

    public static readonly AttachedProperty<ICommand?> ClearCommandProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxHelper, ComboBox, ICommand?>("ClearCommand");

    public static readonly AttachedProperty<bool?> CanClearProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxHelper, ComboBox, bool?>("CanClear");

    public static bool GetIsClearEnabled(ComboBox comboBox) => comboBox.GetValue(IsClearEnabledProperty);
    public static void SetIsClearEnabled(ComboBox comboBox, bool value) => comboBox.SetValue(IsClearEnabledProperty, value);

    public static ComboBoxClearTarget GetClearTarget(ComboBox comboBox) => comboBox.GetValue(ClearTargetProperty);
    public static void SetClearTarget(ComboBox comboBox, ComboBoxClearTarget value) => comboBox.SetValue(ClearTargetProperty, value);

    public static object? GetClearValue(ComboBox comboBox) => comboBox.GetValue(ClearValueProperty);
    public static void SetClearValue(ComboBox comboBox, object? value) => comboBox.SetValue(ClearValueProperty, value);

    public static string GetClearButtonText(ComboBox comboBox) => comboBox.GetValue(ClearButtonTextProperty);
    public static void SetClearButtonText(ComboBox comboBox, string value) => comboBox.SetValue(ClearButtonTextProperty, value);

    public static ICommand? GetClearCommand(ComboBox comboBox) => comboBox.GetValue(ClearCommandProperty);
    public static void SetClearCommand(ComboBox comboBox, ICommand? value) => comboBox.SetValue(ClearCommandProperty, value);

    public static bool? GetCanClear(ComboBox comboBox) => comboBox.GetValue(CanClearProperty);
    public static void SetCanClear(ComboBox comboBox, bool? value) => comboBox.SetValue(CanClearProperty, value);
}
