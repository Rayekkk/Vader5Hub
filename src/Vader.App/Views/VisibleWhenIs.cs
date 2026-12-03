using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Vader.App.Views;

// Visible when the bound value equals the parameter (the page a view belongs to).
internal sealed class VisibleWhenIs : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Equals(value?.ToString(), parameter?.ToString()) ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
