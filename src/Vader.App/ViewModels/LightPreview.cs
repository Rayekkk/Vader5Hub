using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The light strip as the pad plays it, for the pad graphics: the looped frames one after another, dimmed by the
// brightness, all dark when the lights are off. Null while no light block is known, so the graphic keeps its look.
public sealed partial class LightPreview : ObservableObject
{
    // One step lasts 100 ms × period.
    private const int StepMs = 100;
    private const int MinPeriod = 1;
    // A dim LED still looks saturated, so low brightness is shown lighter than a linear scale would.
    private const double DimFloor = 0.4;

    private Rgb[,] frames = new Rgb[0, Lights.Leds];
    private double level;
    private int frame;

    [ObservableProperty]
    public partial Rgb[]? Strip { get; set; }

    // How long one frame stays; the window's timer calls Tick at this pace.
    public TimeSpan Interval { get; private set; } = TimeSpan.FromMilliseconds(StepMs * 4);

    public event Action? IntervalChanged;

    public void Show(byte[]? blob)
    {
        if (blob is null)
        {
            frames = new Rgb[0, Lights.Leds];
            Strip = null;
            return;
        }
        LightSettings settings = Lights.Parse(blob);
        bool dark = settings.Mode == LightMode.Off || settings.Brightness == 0;
        frames = dark ? new Rgb[1, Lights.Leds] : Lights.LoopFrames(blob);
        level = dark ? 0 : DimFloor + (1 - DimFloor) * settings.Brightness / 100.0;
        frame = 0;
        var interval = TimeSpan.FromMilliseconds(StepMs * Math.Max(MinPeriod, settings.Period));
        if (interval != Interval)
        {
            Interval = interval;
            IntervalChanged?.Invoke();
        }
        Publish();
    }

    public void Tick()
    {
        if (frames.GetLength(0) <= 1)
        {
            return;
        }
        frame = (frame + 1) % frames.GetLength(0);
        Publish();
    }

    private void Publish()
    {
        var leds = new Rgb[Lights.Leds];
        for (int led = 0; led < leds.Length; led++)
        {
            leds[led] = LightStyles.Mix(Rgb.Black, frames[frame, led], level);
        }
        Strip = leds;
    }
}
