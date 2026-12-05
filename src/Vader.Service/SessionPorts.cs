using Vader.Core.Session;
using Vader.Protocol;

namespace Vader.Service;

// The I/O the session runner drives, kept small so its glue is tested with fakes. Real ones: DevicePorts.cs and
// HidingControl.cs. Clock is monotonic milliseconds (Environment.TickCount64).
// Dock finds the charging dock; null runs the service without one.
internal sealed record SessionPorts(IPadScan Pads, IProcessScan Processes, IPadOpener Opener, IHiding Hiding, Func<long> Clock,
    IDockFinder? Dock = null);

// Present pad roots and, when exactly one is present, its XInput instances (MI_00 and its IG_ child).
internal sealed record PadScan(IReadOnlyList<string> Roots, IReadOnlyList<string> XInput);

internal interface IPadScan
{
    // Null when Windows could not list devices: the caller keeps the previous scan instead of seeing no pad.
    PadScan? Scan();
}

internal readonly record struct RunningApps(bool Steam, bool SpaceStation);

internal interface IProcessScan
{
    // Null when the process list could not be read.
    RunningApps? Scan();
}

// The pad's open command channel. Every call returns null or false for "no reply", never throws for I/O.
internal interface IPadLink : IDisposable
{
    // The collection it talks to, for the log.
    string Name { get; }

    Task<PadInfo?> InfoAsync(CancellationToken stop);

    Task<bool> SetThirdPartyAsync(bool on, CancellationToken stop);

    Task<PadStatus?> StatusAsync(CancellationToken stop);

    // The first reply to the frame's command; null when none came within timeoutMs.
    Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, CancellationToken stop);

    // Every packet of a multi-packet answer; null unless all of them came within timeoutMs.
    Task<byte[][]?> RequestPacketsAsync(byte[] frame, int timeoutMs, CancellationToken stop);

    // A second, read-only handle on the same collection for the 0xEF stream; null when it would not open.
    IInputSource? OpenInput();
}

internal interface IInputSource : IDisposable
{
    // The next input report as Windows delivers it; throws IOException when the pad is gone.
    Task<byte[]> ReadAsync(CancellationToken cancel);
}

internal interface IPadOpener
{
    // The vendor collection that answers 0x01; null when none does.
    Task<IPadLink?> OpenAsync(CancellationToken stop);
}

// The HidHide rule over the pad's XInput function.
internal interface IHiding
{
    bool Held { get; }

    // The state for the next observation; Failed is reported once, for the attempt that failed.
    HidingState Observe(long now);

    // Takes, extends or releases the rule; failures are logged and show in the next Observe.
    void Apply(bool hide, PadScan scan, long now);

    // Lifts a rule a crashed run left behind (service start).
    void Recover();
}
