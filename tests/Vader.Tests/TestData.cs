using Vader.Protocol;

namespace Vader.Tests;

internal static class TestData
{
    // A frame as hex with optional dashes, zero-padded to 32 bytes like a HID report.
    public static byte[] Hex(string text)
    {
        return Convert.FromHexString(text.Replace("-", "", StringComparison.Ordinal).PadRight(64, '0'));
    }

    public static string HexOf(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexString(bytes);
    }

    // Replies recorded from Flydigi Space Station's service log on a real pad (firmware 7154).
    public static byte[][] Fixture(string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "fixtures", name);
        return File.ReadAllLines(path)
            .Where(line => !line.StartsWith('#') && line.Length > 0)
            .Select(Hex)
            .ToArray();
    }

    // Slot 0's profile and light blocks as a real pad stores them from the factory.
    public static byte[] LoggedProfile()
    {
        return Blocks.Assemble(Blocks.Profile, Fixture("config-read-profile0.txt"), 0);
    }

    public static byte[] LoggedLights()
    {
        return Blocks.Assemble(Blocks.Lights, Fixture("rgb-read-profile0.txt"), 0);
    }

    // The indexes at which two blocks of the same length differ.
    public static int[] Changed(byte[] before, byte[] after)
    {
        return Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]).ToArray();
    }
}
