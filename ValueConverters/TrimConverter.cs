using System.Globalization;
using Avalonia.Data.Converters;

namespace libQBAvalonia.ValueConverters;

public class TrimConverter
    : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value?.ToString();
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value?.ToString()?.Trim();
    }
}
