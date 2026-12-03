namespace Vader.Protocol;

// Space Station's stick curve maths: the curve runs through the dead zone point, P1, P2
// and the edge point; the pad gets it as 9 output samples at 0, 12.5 .. 100 % input, stored as output % + 50.
public static class StickCurves
{
    // Curve points are 0..127 of the travel.
    public const int FullTravel = 127;
    // The recorded factory P1 is 63 (3F); Space Station writes 64.
    public const int FactoryMid = 63;
    public const int Mid = 64;
    public const int QuickY = 96;
    public const int SlowY = 32;
    public const int SampleCount = 9;
    // A sample is stored as output percent + 50, so -50..100 % fits a byte.
    public const int SampleOffset = 50;

    public static (int X, int Y) Preset(StickCurve curve)
    {
        return curve switch
        {
            StickCurve.Default => (Mid, Mid),
            StickCurve.Quick => (Mid, QuickY),
            StickCurve.Slow => (Mid, SlowY),
            _ => throw new ArgumentException("Not a preset.", nameof(curve)),
        };
    }

    // Space Station's conversion of X to absolute travel, in doubles and truncated exactly as it does.
    public static byte CalculatePoint(int x, int center)
    {
        double c = center & 0xFF;
        double xp = x * 100.0 / FullTravel;
        return (byte)(int)((c + (100.0 - c) * xp / 100.0) * FullTravel / 100.0);
    }

    public static byte[] Points(int center, int edge, (int X, int Y) p1, (int X, int Y) p2)
    {
        (double X, double Y) c = (center > 0 ? center : 0, center < 0 ? -center : 0);
        (double X, double Y) e = (edge > 0 ? 100 - edge : 100, edge > 0 ? 100 : 100 + edge);
        var a1 = Absolute(c, e, p1);
        (double X, double Y)[] points = [c, a1, Absolute(c, e, p2), e];
        var result = new byte[SampleCount];
        for (int i = 0; i < SampleCount; i++)
        {
            double output = Round(Evaluate(100.0 * i / (SampleCount - 1), points, a1));
            result[i] = (byte)(Math.Clamp(output, -SampleOffset, 100) + SampleOffset);
        }
        return result;
    }

    private static (double X, double Y) Absolute((double X, double Y) c, (double X, double Y) e, (int X, int Y) p)
    {
        return (Round(c.X + (e.X - c.X) * (p.X / (double)FullTravel)), Round(c.Y + (e.Y - c.Y) * (p.Y / (double)FullTravel)));
    }

    // JavaScript's Math.round: halves go up.
    private static double Round(double value)
    {
        return Math.Floor(value + 0.5);
    }

    // Space Station's piecewise-linear evaluation, extrapolating below the dead zone point (the pad clamps).
    private static double Evaluate(double z, (double X, double Y)[] w, (double X, double Y) p1)
    {
        if (w[0].X == p1.X && w[0].Y == 0 && z == w[0].X)
        {
            return w[0].Y;
        }
        for (int i = p1.Y == 0 ? 2 : 1; i < w.Length; i++)
        {
            var a = w[i - 1];
            var b = w[i];
            if (z > b.X)
            {
                continue;
            }
            if (z == b.X && i + 1 < w.Length && b.X == w[i + 1].X && b.Y < w[i + 1].Y)
            {
                return w[i + 1].Y;
            }
            if (a.X == b.X)
            {
                return a.Y == 0 && b.Y != 0 ? (z < a.X ? a.Y : b.Y) : a.Y;
            }
            return a.Y + (b.Y - a.Y) * (z - a.X) / (b.X - a.X);
        }
        return w[^1].Y;
    }
}
