using System.Windows.Threading;

namespace Vader.App.Services;

// Calls back at a steady pace on the window's thread, for the light strip preview.
public interface ITicker
{
    // Replaces the previous pace.
    void Every(TimeSpan interval, Action tick);

    void Pause();
}

public sealed class DispatcherTicker : ITicker
{
    private DispatcherTimer? timer;

    public void Every(TimeSpan interval, Action tick)
    {
        timer?.Stop();
        timer = new DispatcherTimer { Interval = interval };
        timer.Tick += (_, _) => tick();
        timer.Start();
    }

    public void Pause()
    {
        timer?.Stop();
    }
}
