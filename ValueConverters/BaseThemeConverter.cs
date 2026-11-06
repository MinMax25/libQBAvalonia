using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace libQBAvalonia.ValueConverters;

public class BaseThemeConverter
    : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value != null && parameter != null)
        {
            return value.ToString()?.Equals(parameter.ToString()) ?? false;
        }

        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is true && parameter != null)
        {
            return Enum.Parse(targetType, parameter.ToString() ?? string.Empty);
        }

        return BindingOperations.DoNothing;
    }
}
