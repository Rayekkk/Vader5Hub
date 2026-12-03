namespace Vader.Core.Session;

// Times are milliseconds of the caller's monotonic clock.
public static class SessionTimings
{
    // Status poll while Steam does not hold the pad: shows Steam's takeover and a silent pad within a couple of seconds.
    public const int StatusIntervalMs = 1000;

    // One 0x10 every 30 s keeps the pad alive while Steam holds it, as Space Station does.
    public const int SteamKeepAliveMs = 30_000;

    // An unacknowledged 0x11 is retried each second; its reply is what Steam reacts to.
    public const int SetRetryMs = 1000;

    // Steam checks the pad only on a 0x11 reply and does not repeat a missed check, so 0x11 is sent again
    // this long after Steam could first have taken the pad, then the user is asked to switch the pad off and on.
    public static ReadOnlySpan<int> SteamResendMs => [3000, 8000, 15_000];
    public const int SteamMissedMs = 20_000;

    // 0x10 answering while 0x01 and 0x11 do not is a dead link that only a power cycle has cured.
    public const int DeadLinkMs = 5000;

    // A rule kept across a switched-off pad is released when 0x11 is not acknowledged within this
    // long of the pad being present, so a silent pad does not stay hidden.
    public const int KeptRuleMs = 10_000;

    public const int HideRetryMs = 30_000;

    // Steam's SDL driver initialises a pad that just appeared with replies it waits for only ~100 ms, and
    // the receiver drops commands sent close together, so the service stays silent this long after the pad appears.
    public const int SdlSettleMs = 2000;

    // The battery is reported only on a 0x01 request.
    public const int InfoRefreshMs = 60_000;

    // Two status queries in a row without a reply: the pad was switched off or unplugged.
    public const int StatusMissesToClose = 2;

    // Steam's SDL driver needs pad firmware 0x7141 or newer.
    public const ushort MinimumSteamFirmware = 0x7141;

    // The 0x10 owner while Steam holds the pad.
    public const string SteamOwner = "SDL";
}
