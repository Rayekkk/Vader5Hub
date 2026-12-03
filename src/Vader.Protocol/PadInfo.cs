namespace Vader.Protocol;

public enum PadConnection
{
    Unknown = 0,
    Cable = 1,
    Dongle = 2,
    // Space Station's value; not seen on a real pad yet.
    Bluetooth = 3,
}

// Battery high nibble.
public enum BatteryState
{
    Discharging = 0,
    Charging = 1,
    Full = 2,
    Unknown = 0xFF,
}

// The 0x01 info reply. BatteryLevel is 0-5, or null outside that scale.
// ReceiverFirmware is 0 on the cable.
public sealed record PadInfo(
    byte DeviceId,
    PadConnection Connection,
    byte BatteryRaw,
    BatteryState Battery,
    int? BatteryLevel,
    ushort Firmware,
    ushort ReceiverFirmware)
{
    public const int DeviceIdIndex = 5;
    public const int ConnectionIndex = 6;
    public const int BatteryIndex = 11;
    public const int FirmwareIndex = 15;
    public const int ReceiverFirmwareIndex = 17;
    // The Vader 5 Pro's device ID; Vader5-Control also accepts 0x90 and 0x91.
    public const byte Vader5ProDeviceId = 0x82;
    private const int MaxBatteryLevel = 5;

    public bool IsKnownDevice => DeviceId is Vader5ProDeviceId or 0x90 or 0x91;

    public static PadInfo Parse(ReadOnlySpan<byte> reply)
    {
        reply = Frame.Normalize(reply);
        if (reply.Length < ReceiverFirmwareIndex + 2 || reply[Frame.CommandIndex] != Commands.GetInfo)
        {
            throw new ArgumentException("Not a 0x01 info reply.", nameof(reply));
        }
        byte connection = reply[ConnectionIndex];
        byte battery = reply[BatteryIndex];
        int level = battery & 0x0F;
        int state = battery >> 4;
        return new PadInfo(
            reply[DeviceIdIndex],
            connection is >= 1 and <= 3 ? (PadConnection)connection : PadConnection.Unknown,
            battery,
            state <= 2 ? (BatteryState)state : BatteryState.Unknown,
            level <= MaxBatteryLevel ? level : null,
            BigEndian(reply, FirmwareIndex),
            BigEndian(reply, ReceiverFirmwareIndex));
    }

    // Firmware is shown as its four hex digits, e.g. 7154.
    public static string FirmwareText(ushort firmware)
    {
        return firmware.ToString("X4", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static ushort BigEndian(ReadOnlySpan<byte> reply, int index)
    {
        return (ushort)(reply[index] << 8 | reply[index + 1]);
    }
}
