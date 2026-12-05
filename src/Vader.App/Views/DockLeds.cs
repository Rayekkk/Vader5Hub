using System.Windows;
using System.Windows.Media;
using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.App.Views;

// The dock's 162 LEDs in their hexagonal triangle, each drawn in the colour the effect gives it.
internal sealed class DockLeds : FrameworkElement
{
    public static readonly DependencyProperty LedsProperty = DependencyProperty.Register(
        nameof(Leds), typeof(IReadOnlyList<Rgb>), typeof(DockLeds), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<Rgb>? Leds
    {
        get => (IReadOnlyList<Rgb>?)GetValue(LedsProperty);
        set => SetValue(LedsProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double width = double.IsInfinity(availableSize.Width) ? 320 : availableSize.Width;
        return new Size(width, HeightFor(width));
    }

    protected override void OnRender(DrawingContext context)
    {
        if (Leds is not { } leds || leds.Count != DockLayout.Count)
        {
            return;
        }
        double step = ActualWidth / DockLayout.Rows.Max();
        double radius = step * 0.42;
        var rim = new Pen(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), 0.6);
        for (int i = 0; i < leds.Count; i++)
        {
            (double x, double y) = DockLayout.Places[i];
            var centre = new Point(step / 2 + x * (ActualWidth - step), step / 2 + y * (DockLayout.Rows.Count - 1) * step * DockLayout.RowStep);
            Rgb c = leds[i];
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(c.R, c.G, c.B)), rim, centre, radius, radius);
        }
    }

    private static double HeightFor(double width)
    {
        double step = width / DockLayout.Rows.Max();
        return step + (DockLayout.Rows.Count - 1) * step * DockLayout.RowStep;
    }
}
