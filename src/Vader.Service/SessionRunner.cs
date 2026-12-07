using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Service;

// The service's pad session behind the pipe: one loop steps the driver at least once a second, at once when woken
// (pad arrival or removal, a Steam mode change) and again right after a step that sent commands, so their replies
// are seen without waiting.
internal sealed class SessionRunner : IBridgeControl, IDisposable
{
    private const int StepIntervalMs = 1000;
    // Auto while Steam is not running: its start is seen within half a second, before it opens the XInput pad.
    private const int SteamWatchMs = 500;
    // A decision that keeps asking for another step at once still yields to the interval after this many.
    private const int MaxStepsWithoutWait = 8;
    private const int ErrorDelayMs = 2000;
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(5);

    private readonly SessionDriver driver;
    private readonly PadRequests pad;
    private readonly InputWatch input;
    private readonly SettingsStore store;
    private readonly ILog log;
    private readonly ISpaceStation spaceStation;
    private readonly DockRunner? dock;
    private readonly SemaphoreSlim wake = new(0, 1);
    private readonly CancellationTokenSource stop = new();
    private readonly Lock gate = new();
    private BridgeStatus status;
    private Task? loop;

    public SessionRunner(SessionDriver driver, PadRequests pad, SettingsStore store, ILog log, ISpaceStation? spaceStation = null, DockRunner? dock = null)
    {
        this.dock = dock;
        if (dock is not null)
        {
            dock.Changed += PublishDock;
        }
        this.spaceStation = spaceStation ?? new NoSpaceStation();
        this.driver = driver;
        this.pad = pad;
        input = new InputWatch(log);
        this.store = store;
        this.log = log;
        status = BridgeStatus.NoPad(store.Load().SteamMode);
        log.Write($"Steam mode {status.SteamMode}");
    }

    public event Action<BridgeStatus>? StatusChanged;

    public event Action<InputSnapshot>? InputChanged
    {
        add => input.Changed += value;
        remove => input.Changed -= value;
    }

    public BridgeStatus Status
    {
        get
        {
            lock (gate)
            {
                return status;
            }
        }
    }

    private SteamMode Mode => Status.SteamMode;

    public void Start()
    {
        driver.Recover();
        loop = Task.Run(() => RunAsync(stop.Token));
    }

    // Safe from any thread, including Configuration Manager callbacks.
    public void Wake()
    {
        try
        {
            if (wake.CurrentCount == 0)
            {
                wake.Release();
            }
        }
        catch (SemaphoreFullException)
        {
            // Woken twice at once: one step serves both.
        }
    }

    // A mode that could not be saved still applies until the service restarts; the log says so.
    public Task<ResultKind> SetSteamModeAsync(SteamMode mode, CancellationToken cancel)
    {
        BridgeStatus changed;
        lock (gate)
        {
            if (status.SteamMode == mode)
            {
                return Task.FromResult(ResultKind.Ok);
            }
            _ = store.Save(store.Load() with { SteamMode = mode });
            status = status with { SteamMode = mode };
            changed = status;
        }
        log.Write($"Steam mode {mode}");
        StatusChanged?.Invoke(changed);
        Wake();
        return Task.FromResult(ResultKind.Ok);
    }

    // The next step sees the change: Space Station gone frees the pad, its start type reaches the status.
    public async Task<ResultKind> SetSpaceStationAsync(bool enabled, CancellationToken cancel)
    {
        bool done = await spaceStation.SetAsync(enabled, cancel).ConfigureAwait(false);
        Wake();
        return done ? ResultKind.Ok : ResultKind.Failed;
    }

    // Kept even without a dock connected, so a dock plugged in later stays with the other program.
    private async Task<PadReply> ReleaseDockAsync(bool release, CancellationToken cancel)
    {
        lock (gate)
        {
            _ = store.Save(store.Load() with { DockReleased = release });
        }
        if (dock is not null)
        {
            await dock.ReleaseAsync(release, cancel).ConfigureAwait(false);
        }
        return new PadReply(ResultKind.Ok);
    }

    // Served by the loop between steps; the reply comes when the pad answered (or did not).
    public Task<PadReply> PadRequestAsync(Request request, CancellationToken cancel)
    {
        if (request.Kind == RequestKind.ReleaseDock)
        {
            return ReleaseDockAsync(request.Value == 1, cancel);
        }
        if (request.Kind is RequestKind.ReadDock or RequestKind.SetDockOption or RequestKind.UploadDock)
        {
            return dock?.RequestAsync(request, cancel) ?? Task.FromResult(new PadReply(ResultKind.NoDock));
        }
        Task<PadReply> reply = pad.EnqueueAsync(request, cancel);
        Wake();
        return reply;
    }

    public void WatchInput(bool any)
    {
        input.Want(any);
        Wake();
    }

    // One step and the pad requests waiting for it, for tests that drive the clock themselves.
    internal async Task<bool> StepAsync(CancellationToken cancel)
    {
        (BridgeStatus next, bool again) = await driver.StepAsync(Mode, cancel).ConfigureAwait(false);
        await pad.ServeAsync(driver, next.SteamOwnsPad, cancel).ConfigureAwait(false);
        await input.UpdateAsync(driver.Link, driver.SessionReady, next.SteamOwnsPad, cancel).ConfigureAwait(false);
        Publish(next);
        return again;
    }

    // Stops the loop, then gives the pad back (hiding rule released, 0x11 off when this session switched it on).
    public void Dispose()
    {
        if (loop is null)
        {
            return;
        }
        stop.Cancel();
        _ = loop.Wait(StopWait);
        loop = null;
        using var shutdown = new CancellationTokenSource(StopWait);
        try
        {
            input.Want(false);
            _ = input.UpdateAsync(driver.Link, true, Status.SteamOwnsPad, shutdown.Token).Wait(StopWait);
            input.Dispose();
            _ = pad.CloseAsync(shutdown.Token).Wait(StopWait);
            _ = driver.ShutdownAsync(shutdown.Token).Wait(StopWait);
        }
        catch (AggregateException ex)
        {
            log.Write($"giving the pad back failed: {ex.InnerException?.Message}");
        }
        stop.Dispose();
    }

    private async Task RunAsync(CancellationToken cancel)
    {
        int steps = 0;
        while (!cancel.IsCancellationRequested)
        {
            int delay;
            try
            {
                bool again = await StepAsync(cancel).ConfigureAwait(false) && ++steps < MaxStepsWithoutWait;
                steps = again ? steps : 0;
                delay = again ? 0 : Interval();
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // The loop must outlive anything one step throws; the next step starts from a fresh scan.
                log.Write($"step failed: {ex}");
                delay = ErrorDelayMs;
            }
            if (delay > 0 && !await WaitAsync(delay, cancel).ConfigureAwait(false))
            {
                return;
            }
        }
    }

    // A pending save shortens the wait, so it goes out BlockCache.SaveDelayMs after the last write.
    private int Interval()
    {
        int interval = Mode == SteamMode.Auto && !driver.SteamRunning ? SteamWatchMs : StepIntervalMs;
        return pad.MsUntilDue(driver.Now) is { } due ? (int)Math.Min(interval, due) : interval;
    }

    private async Task<bool> WaitAsync(int ms, CancellationToken cancel)
    {
        try
        {
            _ = await wake.WaitAsync(ms, cancel).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    // The mode is read under the lock, so a step that raced a mode change does not show the old one.
    private void Publish(BridgeStatus next)
    {
        lock (gate)
        {
            next = next with { SteamMode = status.SteamMode, ActiveSlot = pad.ActiveSlot, SpaceStation = spaceStation.Start(), Dock = dock?.State };
            if (next == status)
            {
                return;
            }
            status = next;
        }
        StatusChanged?.Invoke(next);
    }

    private void PublishDock()
    {
        BridgeStatus next;
        lock (gate)
        {
            next = status with { Dock = dock?.State };
            if (next == status)
            {
                return;
            }
            status = next;
        }
        StatusChanged?.Invoke(next);
    }
}
