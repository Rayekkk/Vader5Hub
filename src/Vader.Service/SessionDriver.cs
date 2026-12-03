using Vader.Core;
using Vader.Core.Ipc;
using Vader.Core.Session;
using Vader.Protocol;
using IpcConnection = Vader.Core.Ipc.PadConnection;

namespace Vader.Service;

// One SteamSession step at a time: observes the pad, Steam and Space Station, runs the decision's commands in order
// (0x01, 0x11, 0x10), applies the hiding rule and describes the result. Used from the runner's loop only.
internal sealed class SessionDriver(SessionPorts ports, ILog log)
{
    // Opening tries every vendor collection with a 500 ms wait each; not more often than this.
    private const int OpenRetryMs = 1000;
    private const long Never = long.MinValue / 2;

    private readonly SteamSession session = new();
    private PadScan scan = new([], []);
    private RunningApps apps;
    private IPadLink? link;
    private PadInfo? info;
    private PadStatus? padStatus;
    // Replies since the previous step, for the next observation.
    private PadStatus? statusReply;
    private bool setAcked;
    private ushort? firmwareReply;
    // The third-party value this service last had acknowledged on the open channel.
    private bool? acked;
    private bool setMissLogged;
    private long lastOpenAttempt = Never;
    // When the pad last appeared; the channel is not searched before SessionTimings.SdlSettleMs after it.
    private long padSeenAt = Never;
    private bool openMissLogged;
    private SessionPhase? lastPhase;
    private string lastAttention = "";

    public bool SteamRunning => apps.Steam;

    // The open channel, for the clients' pad requests between steps; null while the pad is absent, not answering yet,
    // or left to Space Station.
    public IPadLink? Link => link;

    // The pad firmware from the last 0x01 reply on this channel.
    public ushort? Firmware => info?.Firmware;

    // The channel's first 0x11 was acknowledged: the session's own start is over and clients may use it.
    public bool SessionReady => link is not null && acked is not null;

    public long Now => ports.Clock();

    // Runs one step; Again is true when it sent commands or opened or closed the channel, so the next step should
    // follow at once with the outcome.
    public async Task<(BridgeStatus Status, bool Again)> StepAsync(SteamMode mode, CancellationToken stop)
    {
        long now = ports.Clock();
        Refresh();
        SessionDecision d = session.Step(Observe(now, mode));
        Report(d);
        bool again = await ExecuteAsync(d, now, stop).ConfigureAwait(false);
        ports.Hiding.Apply(d.Hide, scan, now);
        return (Describe(d, mode), again);
    }

    public void Recover()
    {
        ports.Hiding.Recover();
    }

    // Service stop: the pad goes back to a plain XInput pad, as the old service left it.
    public async Task ShutdownAsync(CancellationToken stop)
    {
        ports.Hiding.Apply(false, scan, ports.Clock());
        if (link is not null && acked == true)
        {
            bool off = await link.SetThirdPartyAsync(false, stop).ConfigureAwait(false);
            log.Write(off ? "third-party control switched off" : "no reply to switching third-party control off");
        }
        CloseLink(null);
    }

    private void Refresh()
    {
        PadScan? fresh = ports.Pads.Scan();
        if (fresh is not null && fresh.Roots.Count != scan.Roots.Count)
        {
            padSeenAt = scan.Roots.Count == 0 ? ports.Clock() : padSeenAt;
            log.Write(fresh.Roots.Count switch
            {
                0 => "no pad present",
                1 => $"pad present: {fresh.Roots[0]}",
                _ => $"pads present: {fresh.Roots.Count}",
            });
        }
        scan = fresh ?? scan;
        RunningApps now = ports.Processes.Scan() ?? apps;
        if (now != apps)
        {
            log.Write($"Steam {(now.Steam ? "running" : "not running")}, Space Station {(now.SpaceStation ? "running" : "not running")}");
        }
        apps = now;
    }

    private SessionObservation Observe(long now, SteamMode mode)
    {
        var o = new SessionObservation(now, mode, apps.Steam, apps.SpaceStation, scan.Roots.Count, scan.XInput.Count > 0,
            link is not null, statusReply, setAcked, firmwareReply, ports.Hiding.Observe(now));
        statusReply = null;
        setAcked = false;
        firmwareReply = null;
        return o;
    }

    private void Report(SessionDecision d)
    {
        if (d.Phase == lastPhase && d.Attention == lastAttention)
        {
            return;
        }
        lastPhase = d.Phase;
        lastAttention = d.Attention;
        log.Write($"phase {d.Phase}, attention {d.Attention}");
    }

    private async Task<bool> ExecuteAsync(SessionDecision d, long now, CancellationToken stop)
    {
        if (d.Close)
        {
            CloseLink("command channel closed");
            return true;
        }
        if (link is null)
        {
            return d.Phase == SessionPhase.Connecting && await TryOpenAsync(now, stop).ConfigureAwait(false);
        }
        if (d.QueryInfo)
        {
            Absorb(await link.InfoAsync(stop).ConfigureAwait(false));
        }
        if (d.SetThirdParty is { } on)
        {
            Absorb(on, await link.SetThirdPartyAsync(on, stop).ConfigureAwait(false));
        }
        if (d.QueryStatus)
        {
            statusReply = await link.StatusAsync(stop).ConfigureAwait(false);
            if (statusReply is not null && (padStatus is null || statusReply.Owner != padStatus.Owner || statusReply.ThirdParty != padStatus.ThirdParty))
            {
                string owner = statusReply.Owner.Length == 0 ? "none" : statusReply.Owner;
                log.Write($"status: third-party {(statusReply.ThirdParty ? "on" : "off")}, owner {owner}");
            }
            padStatus = statusReply ?? padStatus;
        }
        return d.QueryInfo || d.SetThirdParty is not null || d.QueryStatus;
    }

    private async Task<bool> TryOpenAsync(long now, CancellationToken stop)
    {
        if (now - lastOpenAttempt < OpenRetryMs || now - padSeenAt < SessionTimings.SdlSettleMs)
        {
            return false;
        }
        lastOpenAttempt = now;
        link = await ports.Opener.OpenAsync(stop).ConfigureAwait(false);
        if (link is null)
        {
            if (!openMissLogged)
            {
                openMissLogged = true;
                log.Write("no command channel answers yet; retrying");
            }
            return false;
        }
        openMissLogged = false;
        log.Write($"command channel: {link.Name}");
        return true;
    }

    private void Absorb(PadInfo? reply)
    {
        if (reply is null)
        {
            return;
        }
        if (info is null || info.Firmware != reply.Firmware || info.Connection != reply.Connection)
        {
            string receiver = reply.ReceiverFirmware == 0 ? "" : $", receiver {PadInfo.FirmwareText(reply.ReceiverFirmware)}";
            string unknown = reply.IsKnownDevice ? "" : " (not a Vader 5 Pro device ID)";
            log.Write($"pad 0x{reply.DeviceId:X2}{unknown}, firmware {PadInfo.FirmwareText(reply.Firmware)}, {reply.Connection}{receiver}, battery {reply.BatteryLevel?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?"}/5 {reply.Battery}");
        }
        info = reply;
        firmwareReply = reply.Firmware;
    }

    private void Absorb(bool on, bool answered)
    {
        setAcked = answered;
        if (answered && acked != on)
        {
            log.Write(on ? "third-party control switched on" : "third-party control switched off");
        }
        else if (answered)
        {
            log.Write($"third-party control {(on ? "on" : "off")} sent again");
        }
        else if (!answered && !setMissLogged)
        {
            log.Write($"no reply to switching third-party control {(on ? "on" : "off")}; retrying");
        }
        setMissLogged |= !answered;
        acked = answered ? on : acked;
    }

    private void CloseLink(string? reason)
    {
        if (link is null)
        {
            return;
        }
        link.Dispose();
        link = null;
        info = null;
        padStatus = null;
        acked = null;
        setMissLogged = false;
        if (reason is not null)
        {
            log.Write(reason);
        }
    }

    private BridgeStatus Describe(SessionDecision d, SteamMode mode)
    {
        IpcConnection connection = info?.Connection switch
        {
            Protocol.PadConnection.Cable => IpcConnection.Cable,
            Protocol.PadConnection.Dongle => IpcConnection.Dongle,
            _ => IpcConnection.None,
        };
        return new BridgeStatus(
            link is not null,
            connection,
            info?.BatteryLevel,
            info?.Battery == BatteryState.Charging,
            info is null ? null : PadInfo.FirmwareText(info.Firmware),
            info is null || info.ReceiverFirmware == 0 ? null : PadInfo.FirmwareText(info.ReceiverFirmware),
            mode,
            apps.Steam,
            link is not null && padStatus?.Owner == SessionTimings.SteamOwner,
            ports.Hiding.Held,
            d.Attention,
            IpcProtocol.Version,
            DeviceId: info?.DeviceId);
    }
}
