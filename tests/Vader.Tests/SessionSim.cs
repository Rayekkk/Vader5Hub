using Vader.Core;
using Vader.Core.Session;
using Vader.Protocol;

namespace Vader.Tests;

// A pad, Steam and HidHide driven by SteamSession's decisions the way the service drives the real ones.
internal sealed class SessionSim
{
    private readonly SteamSession session = new();
    private PadStatus? statusReply;
    private bool setAcked;
    private ushort? firmwareReply;
    private bool hideFailed;
    private bool steamRunning;
    private bool ackedOnThisChannel;

    public long Now { get; set; } = 1000;
    public SteamMode Mode { get; set; } = SteamMode.Auto;
    public bool SpaceStation { get; set; }
    public int Pads { get; set; } = 1;
    public bool PadOn { get; set; } = true;
    // The channel opens and 0x10 answers.
    public bool ChannelAnswers { get; set; } = true;
    // 0x01 and 0x11 answer; false with ChannelAnswers is a dead link.
    public bool CommandsAnswer { get; set; } = true;
    // 0x11 alone can stay silent while 0x01 answers.
    public bool SetAnswers { get; set; } = true;
    // Steam's SDL driver takes the pad on a 0x11 reply while third-party control is on.
    public bool SteamTakes { get; set; } = true;
    public ushort Firmware { get; set; } = 0x7154;
    public bool HidHideInstalled { get; set; } = true;
    public bool HideFails { get; set; }
    public bool ThirdParty { get; set; }
    public string Owner { get; set; } = "";
    public bool Channel { get; private set; }
    public bool Hidden { get; private set; }
    public SessionDecision Last { get; private set; } = null!;
    public List<(long At, bool On)> Sets { get; } = [];
    public List<long> StatusQueries { get; } = [];
    public List<(long At, bool Hidden)> HideLog { get; } = [];
    // A new rule taken before this channel acknowledged 0x11 on breaks the handover order.
    public int TakenBeforeAck { get; private set; }

    public bool SteamRunning
    {
        get => steamRunning;
        set
        {
            steamRunning = value;
            Owner = value ? Owner : "";
        }
    }

    public SessionDecision Settle()
    {
        var d = Step();
        for (int i = 0; i < 5 && (d.QueryInfo || d.SetThirdParty is not null || d.QueryStatus || d.Close); i++)
        {
            d = Step();
        }
        return d;
    }

    public void Run(long ms, int tick = 100)
    {
        long end = Now + ms;
        while (Now < end)
        {
            Settle();
            Now += tick;
        }
    }

    private SessionDecision Step()
    {
        OpenChannel();
        var hiding = !HidHideInstalled ? HidingState.Missing : hideFailed ? HidingState.Failed : Hidden ? HidingState.Held : HidingState.None;
        var o = new SessionObservation(Now, Mode, SteamRunning, SpaceStation, Pads, Pads > 0 && PadOn, Channel,
            statusReply, setAcked, firmwareReply, hiding);
        statusReply = null;
        setAcked = false;
        firmwareReply = null;
        hideFailed = false;
        Last = session.Step(o);
        Execute(Last);
        return Last;
    }

    private void OpenChannel()
    {
        if (Pads == 0)
        {
            Channel = false;
        }
        if (!Channel && Pads == 1 && PadOn && ChannelAnswers && !SpaceStation)
        {
            Channel = true;
            ackedOnThisChannel = false;
            // Steam's driver initialises a pad as it appears and takes it at once when the flag is already on.
            Owner = ThirdParty && SteamRunning && SteamTakes ? "SDL" : Owner;
            statusReply = Status();
        }
    }

    private PadStatus Status() => new(true, false, false, false, ThirdParty, Owner);

    private void Execute(SessionDecision d)
    {
        if (d.Close)
        {
            Channel = false;
        }
        bool talks = Channel && PadOn && CommandsAnswer;
        firmwareReply = d.QueryInfo && talks ? Firmware : null;
        if (d.SetThirdParty is { } on)
        {
            Sets.Add((Now, on));
            Set(on, talks);
        }
        if (d.QueryStatus)
        {
            StatusQueries.Add(Now);
            statusReply = Channel && PadOn && ChannelAnswers ? Status() : null;
        }
        ApplyHide(d.Hide);
    }

    private void Set(bool on, bool talks)
    {
        if (!talks || !SetAnswers)
        {
            return;
        }
        ThirdParty = on;
        setAcked = true;
        ackedOnThisChannel |= on;
        Owner = on && SteamRunning && SteamTakes ? "SDL" : on ? Owner : "";
    }

    private void ApplyHide(bool want)
    {
        if (!HidHideInstalled || want == Hidden)
        {
            return;
        }
        if (want && HideFails)
        {
            hideFailed = true;
            return;
        }
        TakenBeforeAck += want && !ackedOnThisChannel ? 1 : 0;
        Hidden = want;
        HideLog.Add((Now, want));
    }
}
