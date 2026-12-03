namespace Vader.Protocol;

// Command bytes and the read-only requests built from them. Writes are built by BlockWrites and HardwareSettings;
// the editor sends them only when the user changes something.
public static class Commands
{
    public const byte GetInfo = 0x01;
    public const byte GetStatus = 0x10;
    public const byte SetStatus = 0x11;
    public const byte ReadVersions = 0xA1;
    public const byte SwitchSlot = 0xA2;
    public const byte ReadProfile = 0xA3;
    public const byte WriteProfileStart = 0xA4;
    public const byte WriteProfilePack = 0xA5;
    public const byte SaveNewVersion = 0xA6;
    public const byte ReadLights = 0xA7;
    public const byte WriteLightsStart = 0xA8;
    public const byte WriteLightsPack = 0xA9;
    public const byte SaveSameVersion = 0xAA;
    public const byte ReadMacros = 0xAC;
    public const byte WriteMacrosStart = 0xAD;
    public const byte WriteMacrosPack = 0xAE;
    // A 0x11 flag left at FF keeps its current value.
    public const byte Unchanged = 0xFF;

    public static byte[] Info()
    {
        return Frame.Build(GetInfo);
    }

    public static byte[] Status()
    {
        return Frame.Build(GetStatus);
    }

    public static byte[] Versions()
    {
        return Frame.Build(ReadVersions);
    }

    // XInput, raw data, keyboard, mouse and third-party control, in that order; null leaves a flag unchanged.
    public static byte[] SetStatusFlags(bool? xinput = null, bool? rawData = null, bool? keyboard = null, bool? mouse = null, bool? thirdParty = null)
    {
        return Frame.Build(SetStatus, Flag(xinput), Flag(rawData), Flag(keyboard), Flag(mouse), Flag(thirdParty));
    }

    private static byte Flag(bool? value)
    {
        if (value is null)
        {
            return Unchanged;
        }
        return value.Value ? (byte)1 : (byte)0;
    }
}
