using Vader.Core;
using Vader.Core.Ipc;
using Vader.Protocol.Dock;

namespace Vader.Service;

// The charging dock beside the pad session: its own loop finds it, reads what Space Station reads on connecting, and
// serves the dock requests one at a time. While Space Station runs, or while the user left the dock to another
// program (released), the dock is not opened at all.
internal sealed class DockRunner(IDockFinder finder, IProcessScan processes, ILog log, bool released = false) : IDisposable
{
    private const int ScanMs = 2000;
    // Space Station waits this long after opening the dock before its first command.
    private const int SettleMs = 500;
    // Space Station gives the heartbeat 10 tries and other commands 3, each 500 ms.
    private const int TimeoutMs = 500;
    private const int HeartbeatAttempts = 10;
    private const int Attempts = 3;

    private readonly SemaphoreSlim busy = new(1, 1);
    private readonly CancellationTokenSource stop = new();
    private readonly Lock gate = new();
    private DockState? state;
    private IDockLink? link;
    private Task? loop;
    private bool released = released;

    public event Action? Changed;

    public DockState? State
    {
        get
        {
            lock (gate)
            {
                return state;
            }
        }
    }

    public void Start()
    {
        loop = Task.Run(() => RunAsync(stop.Token));
    }

    public async Task<PadReply> RequestAsync(Request request, CancellationToken cancel)
    {
        await busy.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            if (link is null || State?.Info is null)
            {
                return new PadReply(ResultKind.NoDock);
            }
            return request.Kind switch
            {
                RequestKind.SetDockOption => await SetOptionAsync(link, request.DockOption!.Value, request.Value == 1, cancel).ConfigureAwait(false),
                RequestKind.UploadDock => await UploadAsync(link, request.Data!, cancel).ConfigureAwait(false),
                _ => await ReadAsync(link, cancel).ConfigureAwait(false) ? new PadReply(ResultKind.Ok) : PadReply.NoReply,
            };
        }
        finally
        {
            busy.Release();
        }
    }

    // Leaves the dock to another program (closed until taken back) or takes it back; the next scan reopens it.
    public async Task ReleaseAsync(bool release, CancellationToken cancel)
    {
        await busy.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            released = release;
            log.Write(release ? "dock left to another program" : "dock taken back");
            await ScanAsync(cancel).ConfigureAwait(false);
        }
        finally
        {
            busy.Release();
        }
    }

    // One step of the loop, for tests that drive it themselves.
    internal async Task StepAsync(CancellationToken cancel)
    {
        await busy.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            await ScanAsync(cancel).ConfigureAwait(false);
        }
        finally
        {
            busy.Release();
        }
    }

    private async Task RunAsync(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            try
            {
                await StepAsync(cancel).ConfigureAwait(false);
                await Task.Delay(ScanMs, cancel).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                // The loop must outlive anything one step throws; the next one starts from a fresh scan.
                log.Write($"dock step failed: {ex.Message}");
                Close(null);
            }
        }
    }

    private async Task ScanAsync(CancellationToken cancel)
    {
        bool spaceStation = !released && (processes.Scan()?.SpaceStation ?? false);
        if (link is not null && (link.Closed || spaceStation || released))
        {
            Close(link.Closed ? "dock gone" : spaceStation ? "dock left to Space Station" : null);
        }
        if (spaceStation || released)
        {
            Set(finder.Present() ? new DockState(null, null, false, null, SpaceStation: spaceStation, Released: released) : null);
            return;
        }
        if (link is not null)
        {
            return;
        }
        if (finder.Open() is not { } opened)
        {
            Set(null);
            return;
        }
        link = opened;
        link.PadStateChanged += OnPadState;
        // A fresh state: nothing left from the time Space Station or another program had the dock.
        Set(new DockState(null, null, false, null));
        log.Write("dock present");
        await Task.Delay(SettleMs, cancel).ConfigureAwait(false);
        if (!await ReadAsync(link, cancel).ConfigureAwait(false))
        {
            // Tried again on the next scan; a dock that never answers is not shown.
            Close("the dock did not answer its heartbeat");
        }
    }

    private async Task<bool> ReadAsync(IDockLink dock, CancellationToken cancel)
    {
        var heartbeat = await dock.RequestAsync(DockCommands.Info(), TimeoutMs, HeartbeatAttempts, cancel).ConfigureAwait(false);
        if (heartbeat is null || DockInfo.Parse(heartbeat) is not { } info)
        {
            return false;
        }
        var led = await dock.RequestAsync(DockCommands.ReadLedConfig(), TimeoutMs, Attempts, cancel).ConfigureAwait(false);
        var config = led is null ? null : DockLedConfig.Parse(led);
        if (State?.Info is null)
        {
            log.Write($"dock type {info.DeviceType}, firmware {info.Firmware ?? "unknown"}, effect {config?.Mode.ToString() ?? "unread"}");
        }
        Update(s => s with { Info = info, Led = config ?? s.Led });
        return true;
    }

    private async Task<PadReply> SetOptionAsync(IDockLink dock, DockOption option, bool on, CancellationToken cancel)
    {
        var reply = await dock.RequestAsync(DockCommands.SetOption(option, on), TimeoutMs, Attempts, cancel).ConfigureAwait(false);
        if (reply is null)
        {
            return PadReply.NoReply;
        }
        if (!DockCommands.Accepted(reply))
        {
            log.Write($"dock refused {option} {on}: {Convert.ToHexString(reply)}");
            return new PadReply(ResultKind.Failed);
        }
        log.Write($"dock {option} {(on ? "on" : "off")}");
        Update(s => s with { Info = s.Info?.With(option, on) });
        return new PadReply(ResultKind.Ok);
    }

    private async Task<PadReply> UploadAsync(IDockLink dock, byte[] blob, CancellationToken cancel)
    {
        var upload = new DockUpload(dock, percent => Update(s => s with { UploadPercent = percent }));
        bool done;
        try
        {
            done = await upload.SendAsync(blob, cancel).ConfigureAwait(false);
        }
        finally
        {
            Update(s => s with { UploadPercent = null });
        }
        log.Write(done ? $"dock animation stored: {blob[0]} frames, mode {(DockMode)blob[3]}" : $"dock animation upload stopped: {upload.Failure}");
        if (done)
        {
            await ReadAsync(dock, cancel).ConfigureAwait(false);
        }
        return new PadReply(done ? ResultKind.Ok : ResultKind.NoReply);
    }

    private void OnPadState(DockPadState pad)
    {
        Update(s => s with { PadSeated = pad.PadSeated, PadBattery = pad.Battery });
    }

    private void Update(Func<DockState, DockState> change)
    {
        lock (gate)
        {
            if (state is null && link is null)
            {
                return;
            }
        }
        Set(change(State ?? new DockState(null, null, false, null)));
    }

    private void Set(DockState? next)
    {
        lock (gate)
        {
            if (next == state)
            {
                return;
            }
            state = next;
        }
        Changed?.Invoke();
    }

    private void Close(string? why)
    {
        if (link is not null)
        {
            link.PadStateChanged -= OnPadState;
            link.Dispose();
            link = null;
            if (why is not null)
            {
                log.Write(why);
            }
        }
        Set(null);
    }

    public void Dispose()
    {
        stop.Cancel();
        try
        {
            loop?.Wait(TimeSpan.FromSeconds(5));
        }
        catch (AggregateException)
        {
        }
        Close(null);
        stop.Dispose();
        busy.Dispose();
    }
}
