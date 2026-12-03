using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Vader.App.Views;

// Visible for true and for a non-empty value; collapsed for false, null and "". The parameter "not" turns it round.
internal sealed class VisibleWhenSet : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool set = value switch
        {
            null => false,
            bool flag => flag,
            string text => text.Length > 0,
            _ => true,
        };
        return set != (parameter is "not") ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
