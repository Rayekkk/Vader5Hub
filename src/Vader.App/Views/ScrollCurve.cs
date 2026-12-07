namespace Vader.App.Views;

// One wheel glide, timed and shaped as Chromium glides a wheel notch on Windows: an ease-in-out cubic Bézier that
// lasts 200 ms for a notch and less for a long jump. A notch that arrives mid-glide starts a new curve from where the
// page is, at the speed it already has, so the motion never stops or jerks between notches. Times are in seconds.
public sealed class ScrollCurve
{
    // The ease-in-out control points; the curve ends at (1, 1).
    private const double X1 = 0.42;
    private const double X2 = 0.58;
    private const double FramesPerSecond = 60;
    // Up to ShortDistance a glide lasts LongestFrames; from LongDistance on, ShortestFrames; linear between.
    private const double ShortDistance = 120;
    private const double LongDistance = 480;
    private const double LongestFrames = 12;
    private const double ShortestFrames = 6;
    // A new notch during a fast glide ends no later than this many times the time the present speed needs to get
    // there, so a short extra distance does not swing past and back.
    private const double VelocityBoundFactor = 2.5;
    private const double MaxSlope = 1000;
    private const double Epsilon = 0.01;

    private double from;
    private double startTime;
    private double duration;
    private double y1;

    public ScrollCurve(double from, double to, double now)
    {
        this.from = from;
        Target = to;
        startTime = now;
        duration = Duration(to - from);
    }

    public double Target { get; private set; }

    // How long a glide over distance pixels lasts.
    public static double Duration(double distance)
    {
        double slope = (ShortestFrames - LongestFrames) / (LongDistance - ShortDistance);
        double frames = LongestFrames + ((Math.Abs(distance) - ShortDistance) * slope);
        return Math.Clamp(frames, ShortestFrames, LongestFrames) / FramesPerSecond;
    }

    public bool IsDone(double now)
    {
        return now - startTime >= duration;
    }

    public double ValueAt(double now)
    {
        double t = now - startTime;
        if (duration <= 0 || t >= duration)
        {
            return Target;
        }
        return t <= 0 ? from : from + ((Target - from) * Bezier.Y(Bezier.Solve(t / duration, X1, X2), y1, 1));
    }

    // The page's speed in pixels a second.
    public double VelocityAt(double now)
    {
        double t = now - startTime;
        if (duration <= 0 || t < 0 || t >= duration)
        {
            return 0;
        }
        double s = Bezier.Solve(t / duration, X1, X2);
        double slope = Bezier.Derivative(s, y1, 1) / Bezier.Derivative(s, X1, X2);
        return slope * (Target - from) / duration;
    }

    public void Retarget(double to, double now)
    {
        double current = ValueAt(now);
        double delta = to - current;
        if (Math.Abs(delta) < Epsilon || IsDone(now))
        {
            Restart(current, to, now, Duration(delta), 0);
            return;
        }
        double velocity = VelocityAt(now);
        double next = Math.Min(Duration(delta), VelocityBound(velocity, delta));
        if (next < Epsilon)
        {
            Restart(to, to, now, 0, 0);
            return;
        }
        // The new curve's first control point is raised so it starts at the speed the page already has.
        double slope = Math.Clamp(velocity * next / delta, -MaxSlope, MaxSlope);
        Restart(current, to, now, next, X1 * slope);
    }

    private static double VelocityBound(double velocity, double delta)
    {
        if (Math.Abs(velocity) < Epsilon)
        {
            return double.PositiveInfinity;
        }
        double bound = delta / velocity * VelocityBoundFactor;
        return bound < 0 ? double.PositiveInfinity : bound;
    }

    private void Restart(double start, double to, double now, double length, double firstY)
    {
        from = start;
        Target = to;
        startTime = now;
        duration = length;
        y1 = firstY;
    }
}

// A cubic Bézier from (0, 0) to (1, 1), one coordinate at a time.
internal static class Bezier
{
    private const int NewtonSteps = 8;
    private const int BisectionSteps = 30;
    private const double Precision = 1e-7;

    public static double Y(double s, double p1, double p2)
    {
        double u = 1 - s;
        return (3 * u * u * s * p1) + (3 * u * s * s * p2) + (s * s * s);
    }

    public static double Derivative(double s, double p1, double p2)
    {
        double u = 1 - s;
        return (3 * u * u * p1) + (6 * u * s * (p2 - p1)) + (3 * s * s * (1 - p2));
    }

    // The curve parameter at which x reaches the given value.
    public static double Solve(double x, double x1, double x2)
    {
        double s = x;
        for (int i = 0; i < NewtonSteps; i++)
        {
            double error = Y(s, x1, x2) - x;
            if (Math.Abs(error) < Precision)
            {
                return s;
            }
            double slope = Derivative(s, x1, x2);
            if (Math.Abs(slope) < Precision)
            {
                break;
            }
            s -= error / slope;
        }
        return Bisect(x, x1, x2);
    }

    private static double Bisect(double x, double x1, double x2)
    {
        double low = 0;
        double high = 1;
        double s = x;
        for (int i = 0; i < BisectionSteps; i++)
        {
            s = (low + high) / 2;
            if (Y(s, x1, x2) < x)
            {
                low = s;
            }
            else
            {
                high = s;
            }
        }
        return s;
    }
}
