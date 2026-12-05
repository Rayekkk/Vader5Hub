namespace Vader.Protocol.Dock;

// Space Station's values; Solid exists on the dock but is not offered.
public enum DockMode : byte
{
    Off = 0,
    Solid = 1,
    Default = 2,
    Custom = 3,
    DiagonalFlow = 4,
    Breathing = 5,
    Gradient = 6,
    WaveGradient = 7,
    Rainbow = 8,
    Pulse = 9,
}

public enum DockDirection : byte
{
    None = 0,
    Right = 1,
    Left = 2,
    Down = 3,
    Up = 4,
}

// What one upload stores in the dock: a header of one-byte fields (frame count, period, brightness, mode, direction,
// colour count), the palette as RGB, then each frame's 162 LEDs as RGB. The dock plays the frames in a loop.
public sealed record DockAnimation(DockMode Mode, int Period, int Brightness, DockDirection Direction, IReadOnlyList<Rgb> Colors, IReadOnlyList<Rgb[]> Frames)
{
    // The frame count is one byte.
    public const int MaxFrames = 255;
    public const int PackBytes = 50;
    private const int HeaderBytes = 6;

    public byte[] ToBlob()
    {
        if (Frames.Count is 0 or > MaxFrames || Frames.Any(f => f.Length != DockLayout.Count))
        {
            throw new ArgumentException($"An animation has 1 to {MaxFrames} frames of {DockLayout.Count} LEDs.");
        }
        var blob = new byte[HeaderBytes + Colors.Count * 3 + Frames.Count * DockLayout.Count * 3];
        blob[0] = (byte)Frames.Count;
        blob[1] = (byte)Period;
        blob[2] = (byte)Brightness;
        blob[3] = (byte)Mode;
        blob[4] = (byte)Direction;
        blob[5] = (byte)Colors.Count;
        int at = HeaderBytes;
        foreach (var c in Colors.Concat(Frames.SelectMany(f => f)))
        {
            blob[at++] = c.R;
            blob[at++] = c.G;
            blob[at++] = c.B;
        }
        return blob;
    }

    // The upload as frames: 0x61 with the pack count, then the blob in 50-byte packs.
    public static IReadOnlyList<byte[]> Upload(byte[] blob)
    {
        int packs = (blob.Length + PackBytes - 1) / PackBytes;
        var frames = new List<byte[]> { DockCommands.Start(packs) };
        for (int i = 0; i < packs; i++)
        {
            int from = i * PackBytes;
            frames.Add(DockCommands.Pack(packs, i, blob.AsSpan(from, Math.Min(PackBytes, blob.Length - from))));
        }
        return frames;
    }
}
