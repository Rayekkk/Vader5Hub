using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Vader.Protocol;

namespace Vader.App.Views;

// One LED colour as a brush, for the frame editor and the colour chips.
internal sealed class RgbBrush : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        Rgb rgb = value is Rgb c ? c : Rgb.Black;
        var brush = new SolidColorBrush(Color.FromRgb(rgb.R, rgb.G, rgb.B));
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}

// The strip's LEDs, left to right, as one gradient along the pad graphic's strip. Null keeps the graphic's own look;
// a dark strip is drawn as nothing at all.
internal sealed class StripBrush : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not Rgb[] { Length: > 0 } leds)
        {
            return null;
        }
        if (leds.All(l => l == Rgb.Black))
        {
            return Brushes.Transparent;
        }
        var stops = new GradientStopCollection();
        for (int i = 0; i < leds.Length; i++)
        {
            stops.Add(new GradientStop(Color.FromRgb(leds[i].R, leds[i].G, leds[i].B), i / (double)(leds.Length - 1)));
        }
        var brush = new LinearGradientBrush(stops, 0);
        brush.Freeze();
        return brush;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
