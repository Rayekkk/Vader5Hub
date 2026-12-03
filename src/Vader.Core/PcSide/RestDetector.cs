using Vader.Protocol;

namespace Vader.Core.PcSide;

// Finds the gyro's reading at rest: a window of samples that all stay within Spread of their running mean gives that
// mean as the bias. Used by the window's "calibrate now" and by the tray while the pad lies still.
public sealed class RestDetector(long windowUs)
{
    // About 1.5 °/s (in the report's gyro units): a pad on a table moves less, a pad in the hand more.
    public const int Spread = 25;
    public const long ManualWindowUs = 3_000_000;
    public const long AutoWindowUs = 5_000_000;

    private long startUs = -1;
    private int count;
    private double sumX;
    private double sumY;
    private double sumZ;

    // The bias once a full still window has gone by; null meanwhile. A movement starts the window again.
    public GyroBias? Add(Vector3 gyro, long atUs)
    {
        if (startUs < 0 || !Near(gyro))
        {
            Restart(atUs);
        }
        count++;
        sumX += gyro.X;
        sumY += gyro.Y;
        sumZ += gyro.Z;
        if (atUs - startUs < windowUs)
        {
            return null;
        }
        var bias = new GyroBias(sumX / count, sumY / count, sumZ / count);
        startUs = -1;
        return bias;
    }

    private void Restart(long atUs)
    {
        startUs = atUs;
        count = 0;
        sumX = 0;
        sumY = 0;
        sumZ = 0;
    }

    private bool Near(Vector3 gyro)
    {
        return count == 0
            || (Math.Abs(gyro.X - sumX / count) <= Spread && Math.Abs(gyro.Y - sumY / count) <= Spread && Math.Abs(gyro.Z - sumZ / count) <= Spread);
    }
}
