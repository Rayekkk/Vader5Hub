namespace Vader.Protocol;

// The mode byte [8]. 4 (feedback) belongs to another model and is not offered.
public enum LightMode : byte
{
    Flow = 1,
    Breath = 2,
    Gradient = 3,
    On = 5,
    Off = 6,
    // Plays the frames already stored, e.g. the factory rainbow. Space Station calls it "Default", but its Default
    // writes a static FF363C instead, so this mode is only kept, never chosen.
    StoredFrames = 7,
}

public sealed record LightSettings(LightMode Mode, int Brightness, int Period, IReadOnlyList<Rgb> Colors);

// The 320-byte light block, a 10-byte header, 10 x FF, then 10 frames of 10 LEDs (LED j of frame f at
// 20 + 30f + 3j). The pad animates the frames; Space Station computes them from the chosen effect, as here.
// LED 0 is the strip's left end, so a preview shows the indexes left to right as on the pad.
public static class Lights
{
    public const int Leds = 10;
    public const int Frames = 10;
    public const int MaxColors = 5;
    private const int FormatMinorIndex = 0;
    private const int FormatMajorIndex = 1;
    private const byte FormatMajor = 3;
    private const int ClickFeedbackIndex = 2;
    private const int LoopStartIndex = 3;
    private const int LoopEndIndex = 4;
    private const int PeriodIndex = 5;
    private const int BrightnessIndex = 6;
    private const int LedsPerFrameIndex = 7;
    private const int ModeIndex = 8;
    private const int FramesIndex = 20;
    private const int FrameBytes = Leds * 3;
    private const int BrightnessMax = 100;
    // Space Station's period slider; larger is slower.
    private const int PeriodMin = 1;
    private const int PeriodMax = 100;
    // Space Station's logged On write stores period 1 whatever the slider says.
    private const byte OnPeriod = 1;

    // What Space Station offers the Vader 5 Pro.
    public static IReadOnlyList<LightMode> Offered { get; } = [LightMode.Flow, LightMode.Breath, LightMode.Gradient, LightMode.On, LightMode.Off];

    // Read back as Space Station does: Breath stores colour/black pairs, Gradient one frame per colour.
    public static LightSettings Parse(byte[] blob)
    {
        Check(blob);
        var mode = (LightMode)blob[ModeIndex];
        int loopEnd = blob[LoopEndIndex];
        int count = mode switch
        {
            LightMode.Breath => (loopEnd + 1) / 2,
            LightMode.Gradient => loopEnd + 1,
            LightMode.On => 1,
            _ => 0,
        };
        var colors = new List<Rgb>();
        for (int i = 0; i < Math.Min(count, MaxColors); i++)
        {
            colors.Add(Led(blob, mode == LightMode.Breath ? 2 * i : i, 0));
        }
        return new LightSettings(mode, blob[BrightnessIndex], blob[PeriodIndex], colors);
    }

    // The block for these settings; every byte the effect does not define is kept from the pad's block.
    public static byte[] Build(byte[] current, LightSettings settings)
    {
        Check(current);
        CheckSettings(settings);
        var blob = (byte[])current.Clone();
        // Click feedback: not on this model.
        blob[ClickFeedbackIndex] = 0;
        blob[LoopEndIndex] = LoopEnd(settings);
        blob[PeriodIndex] = settings.Mode == LightMode.On ? OnPeriod : (byte)settings.Period;
        blob[BrightnessIndex] = (byte)settings.Brightness;
        blob[ModeIndex] = (byte)settings.Mode;
        for (int f = 0; f < Frames; f++)
        {
            for (int led = 0; led < Leds; led++)
            {
                SetLed(blob, f, led, FrameColor(settings, f, led));
            }
        }
        return blob;
    }

    // With as few changed bytes as possible: brightness and period alone touch only their header byte, so the frames
    // (and quirks such as Space Station's Flow loop end of 10) stay as stored.
    public static byte[] Update(byte[] current, LightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var now = Parse(current);
        if (now.Mode != settings.Mode || !now.Colors.SequenceEqual(settings.Colors))
        {
            return Build(current, settings);
        }
        CheckLevels(settings);
        var blob = (byte[])current.Clone();
        if (settings.Mode is not (LightMode.On or LightMode.Off))
        {
            blob[PeriodIndex] = (byte)settings.Period;
        }
        blob[BrightnessIndex] = (byte)settings.Brightness;
        return blob;
    }

    // The frames the pad loops through (loop start..loop end, within the 10 stored), for a preview.
    public static Rgb[,] LoopFrames(byte[] blob)
    {
        Check(blob);
        int start = Math.Min((int)blob[LoopStartIndex], Frames - 1);
        int end = Math.Clamp((int)blob[LoopEndIndex], start, Frames - 1);
        var frames = new Rgb[end - start + 1, Leds];
        for (int f = start; f <= end; f++)
        {
            for (int led = 0; led < Leds; led++)
            {
                frames[f - start, led] = Led(blob, f, led);
            }
        }
        return frames;
    }

    // All 10 stored frames, whatever the loop plays, for the frame editor.
    public static Rgb[,] StoredFrames(byte[] blob)
    {
        Check(blob);
        var frames = new Rgb[Frames, Leds];
        for (int f = 0; f < Frames; f++)
        {
            for (int led = 0; led < Leds; led++)
            {
                frames[f, led] = Led(blob, f, led);
            }
        }
        return frames;
    }

    // The 10 frames as the pad plays them: the loop repeated from frame 0, so a block of another mode (one colour
    // frame of On, Space Station's Gradient or Breath steps) keeps its look when it becomes 10 stored frames.
    public static Rgb[,] PlayedFrames(byte[] blob)
    {
        Rgb[,] loop = LoopFrames(blob);
        int count = loop.GetLength(0);
        var frames = new Rgb[Frames, Leds];
        for (int f = 0; f < Frames; f++)
        {
            for (int led = 0; led < Leds; led++)
            {
                frames[f, led] = loop[f % count, led];
            }
        }
        return frames;
    }

    // Plays the given 10 frames in a loop: mode 7 as the factory rainbow is stored; bytes 9..19 are kept.
    public static byte[] WithFrames(byte[] current, Rgb[,] frames, int brightness, int period)
    {
        Check(current);
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.GetLength(0) != Frames || frames.GetLength(1) != Leds)
        {
            throw new ArgumentException($"{Frames} frames of {Leds} LEDs.", nameof(frames));
        }
        CheckLevels(new LightSettings(LightMode.StoredFrames, brightness, period, []));
        var blob = (byte[])current.Clone();
        blob[ClickFeedbackIndex] = 0;
        blob[LoopStartIndex] = 0;
        blob[LoopEndIndex] = Frames - 1;
        blob[PeriodIndex] = (byte)period;
        blob[BrightnessIndex] = (byte)brightness;
        blob[ModeIndex] = (byte)LightMode.StoredFrames;
        for (int f = 0; f < Frames; f++)
        {
            for (int led = 0; led < Leds; led++)
            {
                SetLed(blob, f, led, frames[f, led]);
            }
        }
        return blob;
    }

    private static byte LoopEnd(LightSettings settings)
    {
        return (byte)(settings.Mode switch
        {
            // Space Station writes 10; the factory rainbow uses 9, the last frame (the end is inclusive).
            LightMode.Flow => Frames - 1,
            LightMode.Breath => 2 * settings.Colors.Count - 1,
            LightMode.Gradient => settings.Colors.Count - 1,
            _ => 0,
        });
    }

    private static Rgb FrameColor(LightSettings settings, int frame, int led)
    {
        int color = settings.Mode == LightMode.Breath ? frame / 2 : frame;
        return settings.Mode switch
        {
            LightMode.Flow => LightFlow.Color(frame, led),
            LightMode.Off => Rgb.Black,
            LightMode.Breath when frame % 2 == 1 => Rgb.Black,
            LightMode.On when frame > 0 => Rgb.Black,
            _ => color < settings.Colors.Count ? settings.Colors[color] : Rgb.Black,
        };
    }

    private static void CheckSettings(LightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!Offered.Contains(settings.Mode))
        {
            throw new ArgumentException("This light mode is not offered.", nameof(settings));
        }
        CheckLevels(settings);
        int needed = settings.Mode switch
        {
            LightMode.Breath or LightMode.On => 1,
            LightMode.Gradient => 2,
            _ => 0,
        };
        int allowed = settings.Mode switch
        {
            LightMode.Breath or LightMode.Gradient => MaxColors,
            LightMode.On => 1,
            _ => 0,
        };
        if (settings.Colors.Count < needed || settings.Colors.Count > allowed)
        {
            throw new ArgumentException($"This mode takes {needed}..{allowed} colours.", nameof(settings));
        }
    }

    private static void CheckLevels(LightSettings settings)
    {
        if (settings.Brightness is < 0 or > BrightnessMax || settings.Period is < PeriodMin or > PeriodMax)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), $"Brightness 0..{BrightnessMax}, period {PeriodMin}..{PeriodMax}.");
        }
    }

    private static Rgb Led(byte[] blob, int frame, int led)
    {
        int at = FramesIndex + frame * FrameBytes + led * 3;
        return new Rgb(blob[at], blob[at + 1], blob[at + 2]);
    }

    private static void SetLed(byte[] blob, int frame, int led, Rgb color)
    {
        int at = FramesIndex + frame * FrameBytes + led * 3;
        blob[at] = color.R;
        blob[at + 1] = color.G;
        blob[at + 2] = color.B;
    }

    private static void Check(byte[] blob)
    {
        ArgumentNullException.ThrowIfNull(blob);
        bool ours = blob.Length == Blocks.Lights.Length && blob[FormatMinorIndex] == 0 && blob[FormatMajorIndex] == FormatMajor;
        if (!ours || blob[LedsPerFrameIndex] != Leds)
        {
            throw new ArgumentException("Not a light block of this pad.", nameof(blob));
        }
    }
}
