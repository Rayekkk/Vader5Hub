namespace Vader.App.ViewModels;

// One stick's reach per direction for the Test page's roundness check: the farthest tilt seen in each of 36 directions,
// against the full-scale circle (1.0). A square range reaches about 1.41 on the diagonals.
public sealed class StickRoundness
{
    public const int Sectors = 36;
    // Only tilts past half count: the user circles at the edge, and the way out from the centre says nothing.
    private const double Counted = 0.5;
    private const double FullScale = 32767;

    private readonly double[] reach = new double[Sectors];

    public IReadOnlyList<double> Reach => reach;

    public int Covered => reach.Count(r => r > 0);

    public bool Complete => Covered == Sectors;

    // Mean |reach − 1| over the directions seen.
    public double MeanError => Covered == 0 ? 0 : reach.Where(r => r > 0).Average(r => Math.Abs(r - 1));

    // The direction farthest from the circle and how far (positive: beyond it).
    public (int Sector, double Deviation) Worst
    {
        get
        {
            int worst = -1;
            for (int i = 0; i < Sectors; i++)
            {
                if (reach[i] > 0 && (worst < 0 || Math.Abs(reach[i] - 1) > Math.Abs(reach[worst] - 1)))
                {
                    worst = i;
                }
            }
            return worst < 0 ? (0, 0) : (worst, reach[worst] - 1);
        }
    }

    public void Reset()
    {
        Array.Clear(reach);
    }

    // True when a direction reached farther than before.
    public bool Add(short x, short y)
    {
        double nx = x / FullScale;
        double ny = y / FullScale;
        double r = Math.Sqrt((nx * nx) + (ny * ny));
        if (r < Counted)
        {
            return false;
        }
        int sector = Sector(Math.Atan2(ny, nx));
        if (r <= reach[sector])
        {
            return false;
        }
        reach[sector] = r;
        return true;
    }

    // The middle of a sector, counter-clockwise from "right".
    public static double Angle(int sector)
    {
        return (sector + 0.5) * 2 * Math.PI / Sectors;
    }

    private static int Sector(double angle)
    {
        double turn = (angle + (2 * Math.PI)) % (2 * Math.PI);
        return Math.Min(Sectors - 1, (int)(turn / (2 * Math.PI) * Sectors));
    }
}
