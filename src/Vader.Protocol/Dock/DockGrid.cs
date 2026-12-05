namespace Vader.Protocol.Dock;

// One LED's colour in frame j of the moving effects. LEDs are numbered row by row from the top, left to right in every
// row. The flow and pulse effects measure from LED 114 (row 8, fifth from the left) on a grid whose LEDs are 22.5 apart
// and whose rows are 22.5·√3/2 apart; the wave and rainbow use only the row and the place in it.
internal static class DockGrid
{
    private const double Pitch = 22.5;
    private const int CentreRow = 8;
    private const double WaveSpread = 0.3;
    private const double PulseRings = 10;

    private static readonly (int Row, int Index, double Dx, double Dy)[] Leds = Build();
    private static readonly double Farthest = Leds.Max(l => Math.Sqrt(l.Dx * l.Dx + l.Dy * l.Dy));

    public static Rgb Diagonal(Rgb a, Rgb b, int j, int led)
    {
        var l = Leds[led];
        double angle = Math.Atan2(l.Dy, l.Dx) + Phase(j);
        double t = Fraction((angle + Math.PI) / (2 * Math.PI));
        return Mix(a, b, t < 0.5 ? 2 * t : 2 - 2 * t, 1);
    }

    public static Rgb Wave(Rgb a, Rgb b, DockDirection direction, int j, int led)
    {
        var (row, index, _, _) = Leds[led];
        int length = DockLayout.Rows[row];
        int lastRow = DockLayout.Rows.Count - 1;
        bool vertical = direction is DockDirection.Down or DockDirection.Up;
        double x = vertical
            ? (direction == DockDirection.Up ? row : lastRow - row)
            : (direction == DockDirection.Left ? index : length - 1 - index);
        double f = vertical ? row / (double)lastRow : index / (double)(length - 1);
        if (direction is DockDirection.Up or DockDirection.Left)
        {
            f = 1 - f;
        }
        double wave = (Math.Sin(Phase(j) + WaveSpread * x) + 1) / 2;
        return Mix(a, b, f, wave);
    }

    public static Rgb Rainbow(DockDirection direction, int j, int led)
    {
        var (row, index, _, _) = Leds[led];
        int length = DockLayout.Rows[row];
        int rows = DockLayout.Rows.Count;
        double offset = direction switch
        {
            DockDirection.Down => 1 - row / (double)rows,
            DockDirection.Up => row / (double)rows,
            DockDirection.Right => 1 - index / (double)length,
            _ => index / (double)length,
        };
        return Hue(Fraction(j / (double)DockEffects.CycleFrames + offset));
    }

    public static Rgb Pulse(Rgb a, int j, int led)
    {
        var l = Leds[led];
        double distance = Math.Sqrt(l.Dx * l.Dx + l.Dy * l.Dy);
        double level = (Math.Sin(Phase(j) - PulseRings * distance / Farthest) + 1) / 2;
        return new Rgb(Round(a.R * level), Round(a.G * level), Round(a.B * level));
    }

    // HSL(h, 100 %, 50 %).
    public static Rgb Hue(double h)
    {
        return new Rgb(Round(255 * Channel(h + 1 / 3.0)), Round(255 * Channel(h)), Round(255 * Channel(h - 1 / 3.0)));
    }

    private static double Channel(double t)
    {
        t = t < 0 ? t + 1 : t > 1 ? t - 1 : t;
        return t < 1 / 6.0 ? 6 * t : t < 0.5 ? 1 : t < 2 / 3.0 ? 6 * (2 / 3.0 - t) : 0;
    }

    private static Rgb Mix(Rgb a, Rgb b, double t, double level)
    {
        return new Rgb(
            Round((a.R + (b.R - a.R) * t) * level),
            Round((a.G + (b.G - a.G) * t) * level),
            Round((a.B + (b.B - a.B) * t) * level));
    }

    private static double Phase(int j) => 2 * Math.PI * j / DockEffects.CycleFrames;

    private static double Fraction(double v) => v - Math.Floor(v);

    // Halves round up, as Space Station's renderer does.
    private static byte Round(double v) => (byte)Math.Clamp(Math.Floor(v + 0.5), 0, 255);

    private static (int, int, double, double)[] Build()
    {
        double rowStep = Pitch * Math.Sqrt(3) / 2;
        var leds = new List<(int, int, double, double)>();
        for (int row = 0; row < DockLayout.Rows.Count; row++)
        {
            int length = DockLayout.Rows[row];
            for (int i = 0; i < length; i++)
            {
                leds.Add((row, i, (i - (length - 1) / 2.0) * Pitch, (row - CentreRow) * rowStep));
            }
        }
        return [.. leds];
    }
}
