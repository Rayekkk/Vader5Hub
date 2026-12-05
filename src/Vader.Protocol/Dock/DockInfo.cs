namespace Vader.Protocol.Dock;

// The heartbeat (0x01) reply: the dock's variant, firmware and its four options. There is no other way to read the
// options. Offsets are of the reply without its report ID.
public sealed record DockInfo(byte DeviceType, string? Firmware, bool SleepWhileCharging, bool LightingSync, bool LightsOffWithPc, bool BatteryAnimation)
{
    private const int DeviceTypeIndex = 6;
    private const int FirmwareIndex = 16;
    private const int OptionsIndex = 18;

    public bool this[DockOption option] => option switch
    {
        DockOption.SleepWhileCharging => SleepWhileCharging,
        DockOption.LightingSync => LightingSync,
        DockOption.LightsOffWithPc => LightsOffWithPc,
        _ => BatteryAnimation,
    };

    // Null when the reply is too short to hold the options.
    public static DockInfo? Parse(ReadOnlySpan<byte> reply)
    {
        if (reply.Length <= OptionsIndex + 3 || DockFrame.CommandOf(reply) != DockCommands.Heartbeat)
        {
            return null;
        }
        byte a = reply[FirmwareIndex];
        byte b = reply[FirmwareIndex + 1];
        // Four nibbles, a.b.c.d; all zero means the dock gave none.
        string? firmware = a == 0 && b == 0 ? null : $"{a >> 4}.{a & 0x0F}.{b >> 4}.{b & 0x0F}";
        return new DockInfo(reply[DeviceTypeIndex], firmware, reply[OptionsIndex] == 1, reply[OptionsIndex + 1] == 1,
            reply[OptionsIndex + 2] == 1, reply[OptionsIndex + 3] == 1);
    }

    public DockInfo With(DockOption option, bool on) => option switch
    {
        DockOption.SleepWhileCharging => this with { SleepWhileCharging = on },
        DockOption.LightingSync => this with { LightingSync = on },
        DockOption.LightsOffWithPc => this with { LightsOffWithPc = on },
        _ => this with { BatteryAnimation = on },
    };
}

// The stored effect's settings (0x14 reply); the frames themselves cannot be read back.
public sealed record DockLedConfig(DockMode Mode, int Brightness, int Period, DockDirection Direction, IReadOnlyList<Rgb> Colors)
{
    private const int MaxColors = 9;

    public static DockLedConfig? Parse(ReadOnlySpan<byte> reply)
    {
        if (reply.Length < 9 || DockFrame.CommandOf(reply) != DockCommands.ReadLed)
        {
            return null;
        }
        int count = reply[8];
        var colors = new List<Rgb>();
        for (int i = 0; count is > 0 and <= MaxColors && i < count && 9 + i * 3 + 2 < reply.Length; i++)
        {
            colors.Add(new Rgb(reply[9 + i * 3], reply[10 + i * 3], reply[11 + i * 3]));
        }
        return new DockLedConfig((DockMode)reply[4], reply[5], reply[6], (DockDirection)reply[7], colors);
    }
}

// The dock's unasked 0xEF report: whether a pad sits in it and that pad's battery as the dock gives it.
public sealed record DockPadState(bool PadSeated, int Battery)
{
    public static DockPadState? Parse(ReadOnlySpan<byte> report)
    {
        if (report.Length < 9 || DockFrame.CommandOf(report) != DockFrame.Status)
        {
            return null;
        }
        return new DockPadState(report[7] == 1, report[8]);
    }
}
