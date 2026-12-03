namespace Vader.Protocol;

// Feature switches of command 0x13; the number is also the bit (1-based, LSB first) in the 0x03 masks.
public enum HardwareToggle : byte
{
    QuickSwitch = 1,
    XboxHomeButton = 2,
    MotionDebounce = 3,
    MappingSwitch = 4,
    StickDebounce = 5,
    StickAutoCalibration = 6,
    StickRebound = 7,
    StatusBarAlwaysOn = 8,
    ScreenOff = 9,
    Audio = 10,
}

// The settings this bridge changes, each with one command. FastSwap is 0x13 QuickSwitch, TurboSwitch is 0x13
// MappingSwitch.
public enum HardwareSetting
{
    Sleep,
    StickPrecision,
    StickSensitivity,
    FastSwap,
    TurboSwitch,
    StickDebounce,
    StickAutoCalibration,
    StickRebound,
}

// What the pad keeps outside its profiles, as the 0x03 reply reports it.
public sealed record HardwareSettings(byte Usable, byte Enabled, byte Usable2, byte Enabled2,
    byte SleepMinutes, byte ReportRate, byte StickPrecision, byte StickSensitivity)
{
    public const byte ReadCommand = 0x03;
    public const byte ToggleCommand = 0x13;
    public const byte PrecisionCommand = 0x15;
    public const byte SensitivityCommand = 0x16;
    public const byte SleepCommand = 0x17;
    private const int FirstField = 5;

    // The values Space Station offers. Sleep in minutes, 0 = never; precision codes for 8, 9, 10, 11 and
    // 12 bit; sensitivity fast, middle, slow.
    public static ReadOnlySpan<byte> SleepChoices => [1, 5, 15, 60, 180, 0];
    public static ReadOnlySpan<byte> PrecisionChoices => [1, 4, 2, 5, 3];
    public static ReadOnlySpan<byte> SensitivityChoices => [14, 17, 19];

    public static byte[] Read()
    {
        return Frame.Build(ReadCommand);
    }

    public static HardwareSettings Parse(ReadOnlySpan<byte> reply)
    {
        reply = Frame.Normalize(reply);
        if (reply.Length < FirstField + 8 || reply[Frame.CommandIndex] != ReadCommand)
        {
            throw new ArgumentException("Not a 0x03 hardware status reply.", nameof(reply));
        }
        var f = reply.Slice(FirstField, 8);
        return new HardwareSettings(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7]);
    }

    public static int PrecisionBits(byte precision)
    {
        return precision switch
        {
            1 => 8,
            4 => 9,
            2 => 10,
            5 => 11,
            3 => 12,
            _ => 0,
        };
    }

    // The command for one change, or null when the value is not one this bridge sends.
    public static byte[]? Request(HardwareSetting setting, int value)
    {
        if (value is < 0 or > byte.MaxValue)
        {
            return null;
        }
        byte b = (byte)value;
        return setting switch
        {
            HardwareSetting.Sleep when SleepChoices.Contains(b) => Frame.Build(SleepCommand, b),
            HardwareSetting.StickPrecision when PrecisionChoices.Contains(b) => Frame.Build(PrecisionCommand, b),
            HardwareSetting.StickSensitivity when SensitivityChoices.Contains(b) => Frame.Build(SensitivityCommand, b),
            _ when ToggleOf(setting) is { } toggle && value is 0 or 1 => Frame.Build(ToggleCommand, (byte)toggle, b),
            _ => null,
        };
    }

    // The current value as Request takes it (toggles 0 or 1), or null when the pad marks the switch unusable.
    public int? Value(HardwareSetting setting)
    {
        return setting switch
        {
            HardwareSetting.Sleep => SleepMinutes,
            HardwareSetting.StickPrecision => StickPrecision,
            HardwareSetting.StickSensitivity => StickSensitivity,
            _ => ToggleValue(ToggleOf(setting)!.Value),
        };
    }

    public bool IsUsable(HardwareToggle toggle)
    {
        return Bit(toggle <= HardwareToggle.StatusBarAlwaysOn ? Usable : Usable2, toggle);
    }

    public bool IsOn(HardwareToggle toggle)
    {
        return Bit(toggle <= HardwareToggle.StatusBarAlwaysOn ? Enabled : Enabled2, toggle);
    }

    private int? ToggleValue(HardwareToggle toggle)
    {
        if (!IsUsable(toggle))
        {
            return null;
        }
        return IsOn(toggle) ? 1 : 0;
    }

    private static HardwareToggle? ToggleOf(HardwareSetting setting)
    {
        return setting switch
        {
            HardwareSetting.FastSwap => HardwareToggle.QuickSwitch,
            HardwareSetting.TurboSwitch => HardwareToggle.MappingSwitch,
            HardwareSetting.StickDebounce => HardwareToggle.StickDebounce,
            HardwareSetting.StickAutoCalibration => HardwareToggle.StickAutoCalibration,
            HardwareSetting.StickRebound => HardwareToggle.StickRebound,
            _ => null,
        };
    }

    private static bool Bit(byte mask, HardwareToggle toggle)
    {
        return (mask >> (((int)toggle - 1) % 8) & 1) == 1;
    }
}
