using System.Globalization;
using System.Windows.Data;

namespace Vader.App.Views;

// True for false: a page that Steam locks is enabled while Steam does not drive the pad.
internal sealed class NotValue : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is not true;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value is not true;
    }
}
