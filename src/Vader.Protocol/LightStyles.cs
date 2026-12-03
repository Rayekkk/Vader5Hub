namespace Vader.Protocol;

// The window's ready-made light styles. Each becomes the 10 stored frames of mode 7, so the pad plays it
// like the factory rainbow and the frame editor can touch it up.
public enum LightStyle
{
    Solid,
    Gradient,
    Flow,
    Breath,
    Rainbow,
}

public static class LightStyles
{
    // One colour per LED at most; more could not all show.
    public const int MaxColors = Lights.Leds;
    private const int HueSteps = Lights.Leds;

    // Frames of the style. Gradient spreads the colours along the strip; Flow does the same around a loop and moves it
    // one LED a frame to the right (reverse: to the left); Breath fades between the colours, or to black and back with one.
    public static Rgb[,] Frames(LightStyle style, IReadOnlyList<Rgb> colors, bool reverse)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (style != LightStyle.Rainbow && colors.Count is < 1 or > MaxColors)
        {
            throw new ArgumentException($"A style takes 1..{MaxColors} colours.", nameof(colors));
        }
        var frames = new Rgb[Lights.Frames, Lights.Leds];
        for (int f = 0; f < Lights.Frames; f++)
        {
            for (int led = 0; led < Lights.Leds; led++)
            {
                frames[f, led] = Color(style, colors, reverse, f, led);
            }
        }
        return frames;
    }

    private static Rgb Color(LightStyle style, IReadOnlyList<Rgb> colors, bool reverse, int frame, int led)
    {
        // LED 0 is the left end, so a colour moving to higher LEDs moves right on the pad.
        int shift = reverse ? frame : Lights.Leds - frame;
        int moved = (led + shift) % Lights.Leds;
        return style switch
        {
            LightStyle.Solid => colors[0],
            LightStyle.Gradient => Along(colors, led / (double)(Lights.Leds - 1)),
            LightStyle.Flow => Around(colors, moved / (double)Lights.Leds),
            LightStyle.Breath => Breath(colors, frame),
            _ => Hue(moved / (double)HueSteps),
        };
    }

    // Position 0..1 along an open line of colours.
    private static Rgb Along(IReadOnlyList<Rgb> colors, double at)
    {
        if (colors.Count == 1)
        {
            return colors[0];
        }
        double scaled = at * (colors.Count - 1);
        int i = Math.Min((int)scaled, colors.Count - 2);
        return Mix(colors[i], colors[i + 1], scaled - i);
    }

    // Position 0..1 around a closed loop of colours, so the last one blends back into the first.
    private static Rgb Around(IReadOnlyList<Rgb> colors, double at)
    {
        double scaled = at * colors.Count;
        int i = (int)scaled % colors.Count;
        return Mix(colors[i], colors[(i + 1) % colors.Count], scaled - (int)scaled);
    }

    private static Rgb Breath(IReadOnlyList<Rgb> colors, int frame)
    {
        // A triangle 0 → 1 → 0 over the frames.
        double phase = 1 - Math.Abs(frame - Lights.Frames / 2.0) / (Lights.Frames / 2.0);
        return colors.Count == 1 ? Mix(Rgb.Black, colors[0], phase) : Along(colors, phase);
    }

    private static Rgb Hue(double at)
    {
        double h = at * 6;
        int sector = (int)h % 6;
        byte rise = (byte)Math.Round((h - (int)h) * 255);
        byte fall = (byte)(255 - rise);
        return sector switch
        {
            0 => new Rgb(255, rise, 0),
            1 => new Rgb(fall, 255, 0),
            2 => new Rgb(0, 255, rise),
            3 => new Rgb(0, fall, 255),
            4 => new Rgb(rise, 0, 255),
            _ => new Rgb(255, 0, fall),
        };
    }

    public static Rgb Mix(Rgb a, Rgb b, double t)
    {
        return new Rgb(Lerp(a.R, b.R, t), Lerp(a.G, b.G, t), Lerp(a.B, b.B, t));
    }

    private static byte Lerp(byte a, byte b, double t)
    {
        return (byte)Math.Round(a + (b - a) * t);
    }
}
