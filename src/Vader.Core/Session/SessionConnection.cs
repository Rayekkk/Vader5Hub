using Vader.Protocol;
using static Vader.Core.Session.SessionTimings;

namespace Vader.Core.Session;

// One open command channel: the replies it gave and the commands it is due. A switched-off pad ends it, so every
// connection sends its own 0x11.
internal sealed class SessionConnection(SessionObservation opened)
{
    private const long Never = long.MinValue / 2;
    private readonly long start = opened.NowMs;
    private ushort? firmware;
    private bool infoMissed;
    private bool answered;
    private bool xinputSeen;
    private bool infoPending;
    private bool setPending;
    private bool statusPending;
    private long infoAskedAt = Never;
    private long statusAskedAt = opened.Status is null ? Never : opened.NowMs;
    private long setSentAt = Never;
    private bool? setSent;
    private int statusMisses;
    private long? steamWaitStart;
    private int resends;
    private readonly bool steamAtOpen = opened.SteamRunning;
    // Steam's driver takes a pad whose third-party flag is already on while it initialises the pad as it appears,
    // before this service sends anything. A first 0x10 reading the flag on and no owner means that init failed, and
    // Steam does not try again until the pad reconnects.
    private bool initMissed;
    private bool waitMissed;

    public PadStatus? Status { get; private set; }

    // The third-party value the pad last acknowledged in this connection; null before the first acknowledgement.
    public bool? Acked { get; private set; }

    // Shown once 0x11 is acknowledged on while Steam runs, until Steam holds the pad.
    public bool SteamMissed => steamWaitStart is not null && (initMissed || waitMissed);

    public bool OldFirmware => firmware < MinimumSteamFirmware;

    public bool SteamOwns => Status?.Owner == SteamOwner;

    // Only 0x01 or an acknowledged 0x11 shows the link carries commands; 0x10 alone does not.
    public bool DeadLink(long now) => !answered && now - start >= DeadLinkMs;

    // The pad's XInput instances went away (switched off on the dongle) or 0x10 stopped answering.
    public bool Lost(SessionObservation o) => statusMisses >= StatusMissesToClose || (xinputSeen && !o.XInputPresent);

    public void Absorb(SessionObservation o)
    {
        xinputSeen |= o.XInputPresent;
        if (o.Firmware is not null)
        {
            firmware = o.Firmware;
            answered = true;
        }
        else if (infoPending)
        {
            infoMissed = true;
        }
        if (setPending && o.SetAcked)
        {
            Acked = setSent;
            answered = true;
        }
        AbsorbStatus(o.Status);
        infoPending = false;
        setPending = false;
        statusPending = false;
    }

    public bool QueryInfo(long now)
    {
        bool due = firmware is null
            ? now - infoAskedAt >= StatusIntervalMs
            : !SteamOwns && now - infoAskedAt >= InfoRefreshMs;
        if (due)
        {
            infoAskedAt = now;
            infoPending = true;
        }
        return due;
    }

    public bool QueryStatus(long now)
    {
        int interval = SteamOwns ? SteamKeepAliveMs : StatusIntervalMs;
        bool due = now - statusAskedAt >= interval;
        if (due)
        {
            statusAskedAt = now;
            statusPending = true;
        }
        return due;
    }

    // Sent once per connection even when the pad already has the value, retried until acknowledged, and
    // resent while Steam has not taken the pad. Waits for the 0x01 reply, or its absence, so old firmware is never
    // switched on.
    public bool? SetThirdParty(long now, bool wantOn, bool steamRunning)
    {
        bool resend = SteamResend(now, wantOn, steamRunning);
        bool settled = firmware is not null || infoMissed;
        bool? value = null;
        if (settled && Acked != wantOn && (setSent != wantOn || now - setSentAt >= SetRetryMs))
        {
            value = wantOn;
        }
        else if (resend)
        {
            value = true;
        }
        if (value is not null)
        {
            setSent = value;
            setSentAt = now;
            setPending = true;
        }
        return value;
    }

    private void AbsorbStatus(PadStatus? status)
    {
        if (status is null)
        {
            statusMisses += statusPending ? 1 : 0;
            return;
        }
        initMissed |= Status is null && steamAtOpen && status.ThirdParty && status.Owner != SteamOwner;
        Status = status;
        statusMisses = 0;
        // Read after the acknowledged 0x11 (commands go out in that order): a different flag was changed elsewhere.
        if (Acked is { } acked && status.ThirdParty != acked)
        {
            Acked = null;
        }
    }

    // The wait starts when third-party control is acknowledged on while Steam runs and does not hold the pad.
    private bool SteamResend(long now, bool wantOn, bool steamRunning)
    {
        if (!wantOn || Acked != true || !steamRunning || SteamOwns)
        {
            steamWaitStart = null;
            resends = 0;
            waitMissed = false;
            return false;
        }
        steamWaitStart ??= now;
        long waited = now - steamWaitStart.Value;
        if (resends < SteamResendMs.Length)
        {
            bool due = waited >= SteamResendMs[resends];
            resends += due ? 1 : 0;
            return due;
        }
        waitMissed = waited >= SteamMissedMs;
        return false;
    }
}
