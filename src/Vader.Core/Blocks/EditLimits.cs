namespace Vader.Core.Blocks;

public static class EditLimits
{
    // Stored data is written only for pad firmware 7.1.4.1 up to, not including, 7.2.x, whose
    // profile format and setters differ and are not mapped.
    public const ushort MinimumFirmware = 0x7141;
    public const ushort FirstUnmappedFirmware = 0x7200;
}
