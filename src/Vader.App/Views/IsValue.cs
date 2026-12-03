using System.Globalization;
using System.Windows.Data;

namespace Vader.App.Views;

// Two-way "value equals parameter" for radio buttons: checking one sets the bound value to its parameter (a page, an
// index), unchecking leaves the value alone.
internal sealed class IsValue : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Equals(value?.ToString(), parameter?.ToString());
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not true || parameter is not string text)
        {
            return Binding.DoNothing;
        }
        return targetType.IsEnum ? Enum.Parse(targetType, text) : System.Convert.ChangeType(text, targetType, CultureInfo.InvariantCulture);
    }
}
