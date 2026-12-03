using System.Buffers.Binary;

namespace Vader.Protocol;

// Buttons of the 0xEF report as one little-endian word of [11..14].
// The bit index equals Space Station's key id in the profile key map.
[Flags]
public enum PadButtons : uint
{
    None = 0,
    Up = 1u << 0,
    Right = 1u << 1,
    Down = 1u << 2,
    Left = 1u << 3,
    A = 1u << 4,
    B = 1u << 5,
    Select = 1u << 6,
    X = 1u << 7,
    Y = 1u << 8,
    Start = 1u << 9,
    LB = 1u << 10,
    RB = 1u << 11,
    LT = 1u << 12,
    RT = 1u << 13,
    L3 = 1u << 14,
    R3 = 1u << 15,
    C = 1u << 16,
    Z = 1u << 17,
    M1 = 1u << 18,
    M2 = 1u << 19,
    M3 = 1u << 20,
    M4 = 1u << 21,
    LM = 1u << 22,
    RM = 1u << 23,
    FN = 1u << 24,
    Turbo = 1u << 25,
    Home = 1u << 27,
}

public readonly record struct Vector3(short X, short Y, short Z);

// The raw input report "5A A5 EF" the vendor channel streams while 0x11 raw data is on.
// Gyro: ±32768 = ±2000 °/s; accelerometer: 4096 = 1 g. Counter counts packets on the dongle and is 0 on the cable;
// Checksum is Σ[2..30] on the cable and 0 on the dongle.
public readonly record struct InputReport(
    short LeftX,
    short LeftY,
    short RightX,
    short RightY,
    PadButtons Buttons,
    byte LeftTrigger,
    byte RightTrigger,
    Vector3 Gyro,
    Vector3 Accel,
    byte Counter,
    byte Checksum,
    bool ChecksumValid)
{
    public const byte Command = 0xEF;
    private const int SticksIndex = 3;
    private const int ButtonsIndex = 11;
    private const int TriggersIndex = 15;
    private const int GyroIndex = 17;
    private const int AccelIndex = 23;
    private const int CounterIndex = 29;

    public static bool TryParse(ReadOnlySpan<byte> report, out InputReport parsed)
    {
        var r = Frame.Normalize(report);
        if (r.Length < Frame.Length || r[0] != Frame.Magic0 || r[1] != Frame.Magic1 || r[Frame.CommandIndex] != Command)
        {
            parsed = default;
            return false;
        }
        parsed = new InputReport(
            Int16(r, SticksIndex),
            Int16(r, SticksIndex + 2),
            Int16(r, SticksIndex + 4),
            Int16(r, SticksIndex + 6),
            (PadButtons)BinaryPrimitives.ReadUInt32LittleEndian(r[ButtonsIndex..]),
            r[TriggersIndex],
            r[TriggersIndex + 1],
            Vector(r, GyroIndex),
            Vector(r, AccelIndex),
            r[CounterIndex],
            r[Frame.ReplyChecksumIndex],
            Frame.Sum(r[Frame.CommandIndex..Frame.ReplyChecksumIndex]) == r[Frame.ReplyChecksumIndex]);
        return true;
    }

    private static Vector3 Vector(ReadOnlySpan<byte> r, int index)
    {
        return new Vector3(Int16(r, index), Int16(r, index + 2), Int16(r, index + 4));
    }

    private static short Int16(ReadOnlySpan<byte> r, int index)
    {
        return BinaryPrimitives.ReadInt16LittleEndian(r[index..]);
    }
}
