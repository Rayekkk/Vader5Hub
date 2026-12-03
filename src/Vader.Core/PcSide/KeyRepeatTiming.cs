namespace Vader.Core.PcSide;

// Windows' keyboard repeat settings (Control Panel › Keyboard) as times.
public static class KeyRepeatTiming
{
    // SPI_GETKEYBOARDDELAY: 0..3 is 250..1000 ms before the first repeat.
    private const int DelayStepMs = 250;
    // SPI_GETKEYBOARDSPEED: 0..31 is about 2.5..30 repeats a second, linear.
    private const double SlowestPerSecond = 2.5;
    private const double FastestPerSecond = 30;
    private const int FastestSpeed = 31;

    public static (TimeSpan Delay, TimeSpan Interval) From(int delay, int speed)
    {
        int d = Math.Clamp(delay, 0, 3);
        int s = Math.Clamp(speed, 0, FastestSpeed);
        double perSecond = SlowestPerSecond + ((FastestPerSecond - SlowestPerSecond) * s / FastestSpeed);
        return (TimeSpan.FromMilliseconds((d + 1) * DelayStepMs), TimeSpan.FromMilliseconds(Math.Round(1000 / perSecond)));
    }
}
