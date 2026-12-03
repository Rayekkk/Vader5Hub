using System.Collections.Concurrent;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Service;

// The clients' pad requests, queued from any thread and served by the session loop between steps, so they never
// overlap the session's own commands. Also sends due saves and keeps the active slot current.
internal sealed class PadRequests(PadEditor editor, LiveWrites writes, ILog log)
{
    // How often 0xA1 is asked so a slot switched on the pad shows; rarely while Steam holds the pad, which keeps its
    // channel quiet.
    private const int SlotPollMs = 3000;
    private const int SlotPollSteamMs = 30_000;

    private readonly ConcurrentQueue<(Request Request, TaskCompletionSource<PadReply> Done)> jobs = new();
    private IPadLink? served;
    private long lastSlotPoll;

    // The active slot while a session is open.
    public int? ActiveSlot => served is null ? null : editor.Slots?.ActiveSlot;

    public Task<PadReply> EnqueueAsync(Request request, CancellationToken cancel)
    {
        var done = new TaskCompletionSource<PadReply>(TaskCreationOptions.RunContinuationsAsynchronously);
        jobs.Enqueue((request, done));
        return done.Task.WaitAsync(cancel);
    }

    // Milliseconds until the next save is due, or null when none is pending.
    public long? MsUntilDue(long now)
    {
        return writes.DueAt is { } at ? Math.Max(0, at - now) : null;
    }

    public async Task ServeAsync(SessionDriver driver, bool steamOwns, CancellationToken stop)
    {
        Follow(driver.Link, driver.Now);
        if (served is not null && !driver.SessionReady)
        {
            // Requests wait until the session's 0x11 was answered.
            return;
        }
        while (jobs.TryDequeue(out var job))
        {
            job.Done.TrySetResult(await HandleAsync(driver, job.Request, stop).ConfigureAwait(false));
        }
        if (served is null)
        {
            return;
        }
        await writes.SaveDueAsync(served, editor, stop).ConfigureAwait(false);
        long now = driver.Now;
        if (now - lastSlotPoll >= (steamOwns ? SlotPollSteamMs : SlotPollMs))
        {
            lastSlotPoll = now;
            _ = await editor.VersionsAsync(served, stop).ConfigureAwait(false);
        }
    }

    // Service stop: pending saves go out, waiting requests are told there is no pad.
    public async Task CloseAsync(CancellationToken stop)
    {
        if (served is not null)
        {
            await writes.FlushAsync(served, editor, stop).ConfigureAwait(false);
        }
        while (jobs.TryDequeue(out var job))
        {
            job.Done.TrySetResult(new PadReply(ResultKind.NoPad));
        }
    }

    // The first 0xA1 waits a poll interval, so a new channel starts with the session's own 0x01 and 0x11.
    private void Follow(IPadLink? link, long now)
    {
        if (link == served)
        {
            return;
        }
        if (served is not null)
        {
            writes.EndSession();
            editor.EndSession();
        }
        served = link;
        lastSlotPoll = now;
    }

    // A request that throws must not stop the loop or leave its client waiting.
    private async Task<PadReply> HandleAsync(SessionDriver driver, Request request, CancellationToken stop)
    {
        if (served is null)
        {
            return new PadReply(ResultKind.NoPad);
        }
        try
        {
            return await editor.HandleAsync(served, request, driver.Firmware, stop).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Write($"{request.Kind} failed: {ex}");
            return PadReply.NoReply;
        }
    }
}
