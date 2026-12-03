namespace Vader.Protocol;

// One profile block as the pad stores it. Only fields Space Station writes are editable here;
// every other byte, including the ranges no known parser reads, is kept as read.
public sealed partial class ProfileBlock
{
    // [0] format minor, [1] format major; the field offsets below are those of major 3.
    private const int FormatMinorIndex = 0;
    private const int FormatMajorIndex = 1;
    private const byte FormatMajor = 3;
    private const byte FirstFormatMinor = 1;

    public ProfileBlock(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length != Blocks.Profile.Length)
        {
            throw new ArgumentException($"A profile is {Blocks.Profile.Length} bytes.", nameof(bytes));
        }
        if (bytes[FormatMajorIndex] != FormatMajor || bytes[FormatMinorIndex] < FirstFormatMinor)
        {
            throw new ArgumentException($"Unsupported profile format {bytes[FormatMajorIndex]}.{bytes[FormatMinorIndex]}.", nameof(bytes));
        }
        Bytes = bytes;
    }

    // The block itself, edited in place; callers hand it to BlockWrites as the desired block.
    public byte[] Bytes { get; }

    // The data version at 225..226, set by the save, never by an edit.
    public ushort DataVersion => BlockWrites.DataVersion(Bytes);

    public string Title => ProfileTitle.Read(Bytes);

    public ProfileBlock Copy()
    {
        return new ProfileBlock((byte[])Bytes.Clone());
    }

    public void SetTitle(string title)
    {
        ProfileTitle.Write(Bytes, title);
    }

    // A stored byte above 127 reads as 127 - b.
    private static int Signed(byte value)
    {
        return value <= 127 ? value : 127 - value;
    }

    private static byte InRange(int value, int min, int max)
    {
        if (value < min || value > max)
        {
            throw new ArgumentOutOfRangeException(nameof(value), $"Allowed: {min}..{max}.");
        }
        return (byte)value;
    }

    private static byte Percent(int value, int max)
    {
        return InRange(value, 0, max);
    }
}
