using static Vader.Core.Session.SessionTimings;

namespace Vader.Core.Session;

// The service's controller session as a pure state machine: what to send, whether to hide the pad's XInput function,
// and what to show. Call Step at least once a second, whenever an input changes, and at once after sending a
// decision's commands. Not thread-safe.
public sealed class SteamSession
{
    private SessionConnection? connection;
    // When the pad's XInput instances appeared, or a session opened or ended with them present; null while absent.
    private long? keptSince;
    // When the last hiding attempt failed; null once a rule is held.
    private long? hideFailedAt;
    // A rule was released while Steam ran and the pad stayed present; Steam no longer sees the pad.
    private bool steamLostPad;

    public SessionDecision Step(SessionObservation o)
    {
        Observe(o);
        SessionDecision d = Decide(o);
        TrackRelease(o, d);
        return steamLostPad && d.Attention == AttentionCode.None ? d with { Attention = AttentionCode.SteamLostPad } : d;
    }

    // Windows reports no arrival when the rule goes, so Steam sees the pad again only after it
    // reconnects, Steam restarts or Steam's driver takes it again.
    private void TrackRelease(SessionObservation o, SessionDecision d)
    {
        if (!o.XInputPresent || !o.SteamRunning || d.Hide)
        {
            steamLostPad = false;
        }
        else if (o.Hiding == HidingState.Held)
        {
            steamLostPad = true;
        }
    }

    private SessionDecision Decide(SessionObservation o)
    {
        if (o.SpaceStationRunning)
        {
            return Leave(o, AttentionCode.SpaceStation);
        }
        if (o.PadCount > 1)
        {
            return Leave(o, AttentionCode.MultiplePads);
        }
        if (o.PadCount == 0 || !o.ChannelOpen)
        {
            EndConnection(o);
            return Idle(o, o.PadCount == 0 ? SessionPhase.NoPad : SessionPhase.Connecting, o.ChannelOpen);
        }
        return InSession(o);
    }

    private static bool ModeWantsOn(SessionObservation o) => o.Mode switch
    {
        SteamMode.Always => true,
        SteamMode.Never => false,
        _ => o.SteamRunning,
    };

    private void Observe(SessionObservation o)
    {
        if (!o.XInputPresent)
        {
            keptSince = null;
        }
        else
        {
            keptSince ??= o.NowMs;
        }
        if (o.Hiding == HidingState.Failed)
        {
            hideFailedAt = o.NowMs;
        }
        else if (o.Hiding == HidingState.Held)
        {
            hideFailedAt = null;
        }
    }

    // Leaves the pad to Space Station or to the user sorting out several pads: nothing is sent and nothing hidden.
    private SessionDecision Leave(SessionObservation o, string attention)
    {
        EndConnection(o);
        return new SessionDecision(false, null, false, false, o.ChannelOpen, SessionPhase.Blocked, attention);
    }

    // No session: while Steam mode applies the rule is held with no pad present, so the pad is hidden the moment it
    // appears. Steam opens a visible XInput pad within about a second, before the 0x11 acknowledgement could arrive.
    private SessionDecision Idle(SessionObservation o, SessionPhase phase, bool close)
    {
        bool modeOn = ModeWantsOn(o);
        bool hide = Hide(o, o.PadCount == 0 ? modeOn : KeepsRule(o, modeOn));
        return new SessionDecision(false, null, false, hide, close, phase, HideAttention(o, modeOn));
    }

    private SessionDecision InSession(SessionObservation o)
    {
        var c = Open(o);
        c.Absorb(o);
        if (c.Lost(o))
        {
            EndConnection(o);
            return Idle(o, SessionPhase.Connecting, true);
        }
        long now = o.NowMs;
        bool modeOn = ModeWantsOn(o);
        bool wantOn = modeOn && !c.OldFirmware;
        bool queryInfo = c.QueryInfo(now);
        bool? set = c.SetThirdParty(now, wantOn, o.SteamRunning);
        bool queryStatus = c.QueryStatus(now);
        bool hide = Hide(o, WantsHiding(o, c, wantOn));
        return new SessionDecision(queryInfo, set, queryStatus, hide, false, Phase(o, c, wantOn), Attention(o, c, modeOn));
    }

    private SessionConnection Open(SessionObservation o)
    {
        if (connection is null)
        {
            connection = new SessionConnection(o);
            keptSince = keptSince is null ? null : o.NowMs;
        }
        return connection;
    }

    private void EndConnection(SessionObservation o)
    {
        if (connection is null)
        {
            return;
        }
        connection = null;
        // A kept rule gets its time again: the pad may still be present while no channel answers.
        keptSince = keptSince is null ? null : o.NowMs;
    }

    // Hidden only after an acknowledged 0x11; a rule kept from an earlier connection waits for it.
    // In Auto the 0x11 goes out in the step that sees Steam start and the rule follows on its acknowledgement, the
    // step after. Steam may open the XInput pad within a second of starting; if it wins, it keeps that pad until the
    // pad reconnects.
    private bool WantsHiding(SessionObservation o, SessionConnection c, bool wantOn)
    {
        if (!wantOn || c.DeadLink(o.NowMs))
        {
            return false;
        }
        return c.Acked == true || (c.Acked is null && KeepsRule(o, wantOn));
    }

    // A held rule lasts for KeptRuleMs after the pad appears.
    private bool KeepsRule(SessionObservation o, bool wantOn) =>
        wantOn && o.Hiding == HidingState.Held && (keptSince is null || o.NowMs - keptSince < KeptRuleMs);

    private bool Hide(SessionObservation o, bool want)
    {
        if (!want || o.Hiding == HidingState.Missing)
        {
            return false;
        }
        return hideFailedAt is null || o.NowMs - hideFailedAt >= HideRetryMs;
    }

    private static SessionPhase Phase(SessionObservation o, SessionConnection c, bool wantOn)
    {
        if (!wantOn)
        {
            return SessionPhase.XInput;
        }
        if (c.SteamOwns)
        {
            return SessionPhase.Steam;
        }
        return o.SteamRunning ? SessionPhase.WaitingForSteam : SessionPhase.Ready;
    }

    private string Attention(SessionObservation o, SessionConnection c, bool modeOn)
    {
        if (modeOn && c.OldFirmware)
        {
            return AttentionCode.OldFirmware;
        }
        if (c.DeadLink(o.NowMs))
        {
            return AttentionCode.Relink;
        }
        return c.SteamMissed ? AttentionCode.SteamMissed : HideAttention(o, modeOn && !c.OldFirmware);
    }

    private string HideAttention(SessionObservation o, bool wantOn)
    {
        if (!wantOn)
        {
            return AttentionCode.None;
        }
        if (o.Hiding == HidingState.Missing)
        {
            return AttentionCode.HidHideMissing;
        }
        return hideFailedAt is null ? AttentionCode.None : AttentionCode.HidingFailed;
    }
}
