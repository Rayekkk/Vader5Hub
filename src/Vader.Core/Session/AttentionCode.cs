namespace Vader.Core.Session;

// What the user has to act on; the same strings travel over the service-agent channel.
public static class AttentionCode
{
    public const string None = "none";
    public const string SpaceStation = "space-station";
    public const string MultiplePads = "multiple-pads";
    public const string Relink = "relink";
    public const string SteamMissed = "steam-missed";
    public const string OldFirmware = "old-firmware";
    public const string HidingFailed = "hiding-failed";
    public const string HidHideMissing = "hidhide-missing";
    public const string SteamLostPad = "steam-lost-pad";
}
