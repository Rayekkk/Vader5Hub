namespace Vader.Protocol.Dock;

public enum DockOption
{
    SleepWhileCharging,
    LightingSync,
    LightsOffWithPc,
    BatteryAnimation,
}

// The dock's commands as Space Station sends them. Reads: 0x01 heartbeat (identity, firmware, options), 0x02 name,
// 0x04 UID, 0x14 the stored effect's settings. Writes: one option each (one byte, 0 or 1), and an animation as
// 0x61 (start) followed by 0x62 packs, each acknowledged before the next.
public static class DockCommands
{
    public const byte Heartbeat = 0x01;
    public const byte Name = 0x02;
    public const byte Uid = 0x04;
    public const byte SleepWhileCharging = 0x11;
    public const byte LightingSync = 0x12;
    public const byte LightsOffWithPc = 0x13;
    public const byte ReadLed = 0x14;
    public const byte BatteryAnimation = 0x19;
    public const byte UploadStart = 0x61;
    public const byte UploadPack = 0x62;

    // Space Station's upload start carries this byte before the pack count; its meaning is not known.
    private const byte UploadStartMarker = 0x0A;

    public static byte[] Info() => DockFrame.Build(Heartbeat);

    public static byte[] ReadLedConfig() => DockFrame.Build(ReadLed);

    public static byte CommandOf(DockOption option) => option switch
    {
        DockOption.SleepWhileCharging => SleepWhileCharging,
        DockOption.LightingSync => LightingSync,
        DockOption.LightsOffWithPc => LightsOffWithPc,
        _ => BatteryAnimation,
    };

    public static byte[] SetOption(DockOption option, bool on) => DockFrame.Build(CommandOf(option), on ? (byte)1 : (byte)0);

    // A setter's reply carries 0 in [4] when the dock took the value.
    public static bool Accepted(ReadOnlySpan<byte> reply) => reply.Length > 4 && reply[4] == 0;

    public static byte[] Start(int packCount)
    {
        return DockFrame.Build(UploadStart, UploadStartMarker, 0, 0, (byte)(packCount >> 8), (byte)packCount);
    }

    public static byte[] Pack(int packCount, int index, ReadOnlySpan<byte> chunk)
    {
        var payload = new byte[chunk.Length + 5];
        payload[0] = (byte)(packCount >> 8);
        payload[1] = (byte)packCount;
        payload[2] = (byte)(index >> 8);
        payload[3] = (byte)index;
        payload[4] = (byte)chunk.Length;
        chunk.CopyTo(payload.AsSpan(5));
        return DockFrame.Build(UploadPack, payload);
    }
}
