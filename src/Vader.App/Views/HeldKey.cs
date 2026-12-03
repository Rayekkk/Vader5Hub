using System.Globalization;
using System.Windows;
using System.Windows.Data;
using Vader.Protocol;

namespace Vader.App.Views;

// Visible while the bound held keys include the key named by the parameter (a PadButtons name).
internal sealed class HeldKey : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool held = value is PadButtons keys && parameter is string name && Enum.TryParse(name, out PadButtons key) && (keys & key) != 0;
        return held ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return Binding.DoNothing;
    }
}
