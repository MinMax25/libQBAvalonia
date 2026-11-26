using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace libQBAvalonia.Controls;

internal sealed class ComboBoxClearButton : Button
{
    private ComboBox? _owner;
    private ICommand? _clearCommand;

    protected override Type StyleKeyOverride => typeof(Button);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _owner = TemplatedParent as ComboBox;
        if (_owner != null)
        {
            _owner.PropertyChanged += OnOwnerPropertyChanged;
        }

        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner != null)
        {
            _owner.PropertyChanged -= OnOwnerPropertyChanged;
            _owner = null;
        }

        ObserveCommand(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnClick()
    {
        if (_owner is not { IsEffectivelyEnabled: true } owner || !IsVisible)
        {
            return;
        }

        if (IsFocused)
        {
            owner.Focus();
        }

        if (_clearCommand is ICommand command)
        {
            if (command.CanExecute(null))
            {
                command.Execute(null);
            }

            return;
        }

        object? value = ComboBoxHelper.GetClearValue(owner);
        if (value == null)
        {
            owner.SetCurrentValue(ComboBox.SelectedIndexProperty, -1);
        }
        else if (ComboBoxHelper.GetClearTarget(owner) == ComboBoxClearTarget.SelectedItem)
        {
            if (owner.Items.Contains(value))
            {
                owner.SetCurrentValue(ComboBox.SelectedItemProperty, value);
            }
        }
        else if (ContainsValue(owner, value))
        {
            owner.SetCurrentValue(ComboBox.SelectedValueProperty, value);
        }
    }

    private static bool ContainsValue(ComboBox owner, object value)
    {
        if (owner.SelectedValueBinding is not { } binding)
        {
            return owner.Items.Contains(value);
        }

        // Check the key before changing selection so an absent default cannot clear the bound value.
        var probe = new Control();
        using var expression = probe.Bind(TagProperty, binding);
        foreach (object? item in owner.Items)
        {
            probe.DataContext = item;
            if (Equals(probe.Tag, value))
            {
                return true;
            }
        }

        return false;
    }

    private void OnOwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ComboBox.SelectedIndexProperty || e.Property == ComboBox.SelectedItemProperty
            || e.Property == ComboBox.SelectedValueProperty || e.Property == ComboBoxHelper.ClearValueProperty
            || e.Property == ComboBoxHelper.ClearTargetProperty || e.Property == ComboBoxHelper.ClearCommandProperty
            || e.Property == ComboBoxHelper.CanClearProperty || e.Property == ComboBoxHelper.IsClearEnabledProperty
            || e.Property == ComboBoxHelper.ClearButtonTextProperty)
        {
            Refresh();
        }
    }

    private void ObserveCommand(ICommand? command)
    {
        if (ReferenceEquals(_clearCommand, command))
        {
            return;
        }

        if (_clearCommand != null)
        {
            _clearCommand.CanExecuteChanged -= OnCanExecuteChanged;
        }

        _clearCommand = command;
        if (_clearCommand != null)
        {
            _clearCommand.CanExecuteChanged += OnCanExecuteChanged;
        }
    }

    private void OnCanExecuteChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var owner = _owner;
        ObserveCommand(owner == null ? null : ComboBoxHelper.GetClearCommand(owner));

        if (owner == null || !ComboBoxHelper.GetIsClearEnabled(owner))
        {
            IsVisible = false;
            return;
        }

        var label = ComboBoxHelper.GetClearButtonText(owner);
        ToolTip.SetTip(this, label);
        AutomationProperties.SetName(this, label);

        object? selection = ComboBoxHelper.GetClearTarget(owner) == ComboBoxClearTarget.SelectedValue
            ? owner.SelectedValue
            : owner.SelectedItem;
        bool hasValueToClear = owner.SelectedIndex >= 0 && !Equals(selection, ComboBoxHelper.GetClearValue(owner));
        bool visible = ComboBoxHelper.GetCanClear(owner) ?? hasValueToClear;
        if (IsFocused && !visible)
        {
            owner.Focus();
        }

        IsVisible = visible;
        IsEnabled = _clearCommand?.CanExecute(null) ?? true;
    }
}
