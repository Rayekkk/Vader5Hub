
namespace Vader.Protocol.Dock;

// The Charging Dock 2 Pro's 162 LEDs: 16 rows of a hexagonal grid, widest at the third row, narrowing to 3 at the bottom.
public static class DockLayout
{
    public static readonly IReadOnlyList<int> Rows = [14, 15, 16, 15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3];

    public static readonly int Count = Rows.Sum();

    // Rows of a hexagonal grid sit sqrt(3)/2 of an LED step below each other.
    public const double RowStep = 0.866;

    private static readonly int Widest = Rows.Max();

    // Each LED's place from 0 to 1: X across the widest row, Y from the top row to the bottom one.
    public static readonly IReadOnlyList<(double X, double Y)> Places = BuildPlaces();

    private static (double X, double Y)[] BuildPlaces()
    {
        var places = new List<(double, double)>();
        for (int row = 0; row < Rows.Count; row++)
        {
            int length = Rows[row];
            for (int i = 0; i < length; i++)
            {
                double x = (i - (length - 1) / 2.0 + (Widest - 1) / 2.0) / (Widest - 1);
                places.Add((x, row / (double)(Rows.Count - 1)));
            }
        }
        return [.. places];
    }

    public static Rgb Scale(Rgb color, int brightness)
    {
        return new Rgb((byte)(color.R * brightness / 100), (byte)(color.G * brightness / 100), (byte)(color.B * brightness / 100));
    }

    public static Rgb Mix(Rgb a, Rgb b, double t)
    {
        return new Rgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }

    public static Rgb Hue(double h)
    {
        double r = Channel(h + 1 / 3.0);
        double g = Channel(h);
        double b = Channel(h - 1 / 3.0);
        return new Rgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
    }

    private static double Channel(double t)
    {
        t -= Math.Floor(t);
        return Math.Clamp(Math.Abs(t * 6 - 3) - 1, 0, 1);
    }
}
