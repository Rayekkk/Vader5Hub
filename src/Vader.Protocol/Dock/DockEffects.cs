namespace Vader.Protocol.Dock;

// The frames of each dock effect, matching what Space Station sends: one cycle of 50 frames for the moving effects,
// a fade down and back up for Breathing, one frame for Off and Solid. Colours are full strength; the dock applies the
// brightness from the header. Default and Custom have no generator: their frames come from a file or a picture.
public static class DockEffects
{
    public const int CycleFrames = 50;

    private static readonly Rgb FirstFallback = new(255, 0, 0);
    private static readonly Rgb SecondFallback = new(0, 0, 255);

    public static IReadOnlyList<Rgb[]> Frames(DockMode mode, IReadOnlyList<Rgb> colors, DockDirection direction)
    {
        Rgb a = colors.Count > 0 ? colors[0] : FirstFallback;
        Rgb b = colors.Count > 1 ? colors[1] : SecondFallback;
        return mode switch
        {
            DockMode.Off => [Fill(Rgb.Black)],
            DockMode.Breathing => Breathing(a),
            DockMode.DiagonalFlow => Cycle((j, led) => DockGrid.Diagonal(a, b, j, led)),
            DockMode.Gradient => Cycle((j, _) => DockGrid.Hue(j / (double)CycleFrames)),
            DockMode.WaveGradient => Cycle((j, led) => DockGrid.Wave(a, b, direction, j, led)),
            DockMode.Rainbow => Cycle((j, led) => DockGrid.Rainbow(direction, j, led)),
            DockMode.Pulse => Cycle((j, led) => DockGrid.Pulse(a, j, led)),
            _ => [Fill(a)],
        };
    }

    private static Rgb[] Fill(Rgb color)
    {
        return Enumerable.Repeat(color, DockLayout.Count).ToArray();
    }

    private static Rgb[][] Cycle(Func<int, int, Rgb> color)
    {
        var frames = new Rgb[CycleFrames][];
        for (int j = 0; j < CycleFrames; j++)
        {
            frames[j] = new Rgb[DockLayout.Count];
            for (int led = 0; led < DockLayout.Count; led++)
            {
                frames[j][led] = color(j, led);
            }
        }
        return frames;
    }

    // Each step keeps (50 − step)/50 of the last, rounded down, until black; then the same steps back up, without
    // repeating the full colour or black.
    private static List<Rgb[]> Breathing(Rgb color)
    {
        var down = new List<Rgb> { color };
        Rgb v = color;
        for (int step = 1; step <= CycleFrames; step++)
        {
            v = new Rgb(Fade(v.R, step), Fade(v.G, step), Fade(v.B, step));
            down.Add(v);
            if (v == Rgb.Black)
            {
                break;
            }
        }
        var colorsInOrder = down.Concat(Enumerable.Range(1, down.Count - 2).Select(i => down[down.Count - 1 - i]));
        return [.. colorsInOrder.Select(Fill)];
    }

    private static byte Fade(byte value, int step)
    {
        return (byte)(value * (CycleFrames - step) / CycleFrames);
    }
}
