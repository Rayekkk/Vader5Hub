using System.Diagnostics;
using Vader.Core;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Service;

// Reads the pad's 0xEF stream while a client watches it and publishes every report whose inputs changed, marking as
// Paced those that come at most ~30 times a second. A second handle on the channel gets the stream, also while Steam holds the pad.
// Raw data is switched on only when Steam does not hold the pad (Steam switches it on itself), and
// switched off again only if this service switched it on and Steam still does not hold the pad.
internal sealed class InputWatch(ILog log) : IDisposable
{
    private const int PublishIntervalMs = 33;
    // An idle pad repeats the same report; its rate is still shown this often.
    private const int IdlePublishMs = 1000;
    // On the receiver a reply can be lost (seen 2026-12-03 19:06 for raw on, during a profile write);
    // the request is sent again on the next steps, and the stream is read meanwhile for a pad that never answers.
    private const int RawOnTries = 5;

    private volatile bool wanted;
    private IPadLink? watched;
    private IPadLink? failed;
    private CancellationTokenSource? reading;
    private Task? loop;
    private bool rawSwitchedOn;
    private int rawTriesLeft;

    public event Action<InputSnapshot>? Changed;

    public void Want(bool on)
    {
        wanted = on;
    }

    // From the session loop, after each step.
    public async Task UpdateAsync(IPadLink? link, bool ready, bool steamOwns, CancellationToken stop)
    {
        bool run = wanted && ready && link is not null && link != failed;
        if (watched is not null && (!run || link != watched || loop!.IsCompleted))
        {
            await StopAsync(link == watched, steamOwns, stop).ConfigureAwait(false);
        }
        if (run && watched is null)
        {
            await StartAsync(link!, steamOwns, stop).ConfigureAwait(false);
        }
        else if (watched is not null && rawTriesLeft > 0 && !steamOwns)
        {
            await RawOnAsync(watched, stop).ConfigureAwait(false);
        }
    }

    public void Dispose()
    {
        reading?.Cancel();
        reading?.Dispose();
    }

    private async Task StartAsync(IPadLink link, bool steamOwns, CancellationToken stop)
    {
        rawTriesLeft = steamOwns ? 0 : RawOnTries;
        if (!steamOwns)
        {
            await RawOnAsync(link, stop).ConfigureAwait(false);
        }
        IInputSource? source = link.OpenInput();
        if (source is null)
        {
            log.Write("input stream not opened");
            failed = link;
            await RawOffAsync(link, steamOwns, stop).ConfigureAwait(false);
            return;
        }
        watched = link;
        reading = new CancellationTokenSource();
        CancellationToken token = reading.Token;
        loop = Task.Run(() => ReadLoopAsync(source, token), CancellationToken.None);
        log.Write($"input stream watched{(rawSwitchedOn ? ", raw data switched on" : "")}");
    }

    private async Task StopAsync(bool sameLink, bool steamOwns, CancellationToken stop)
    {
        reading!.Cancel();
        try
        {
            await loop!.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Stopped as asked.
        }
        reading.Dispose();
        reading = null;
        IPadLink link = watched!;
        watched = null;
        if (sameLink)
        {
            await RawOffAsync(link, steamOwns, stop).ConfigureAwait(false);
        }
        rawSwitchedOn = false;
        rawTriesLeft = 0;
        log.Write("input stream no longer watched");
    }

    private async Task RawOnAsync(IPadLink link, CancellationToken stop)
    {
        int attempt = RawOnTries - rawTriesLeft + 1;
        rawTriesLeft--;
        rawSwitchedOn = await link.RequestAsync(Commands.SetStatusFlags(rawData: true), PadEditor.ReplyTimeoutMs, stop).ConfigureAwait(false) is not null;
        if (rawSwitchedOn)
        {
            rawTriesLeft = 0;
            if (attempt > 1)
            {
                log.Write($"raw data switched on, try {attempt}");
            }
        }
        else if (rawTriesLeft == 0)
        {
            log.Write($"raw data switch-on got no reply in {RawOnTries} tries");
        }
    }

    private async Task RawOffAsync(IPadLink link, bool steamOwns, CancellationToken stop)
    {
        if (rawSwitchedOn && !steamOwns)
        {
            _ = await link.RequestAsync(Commands.SetStatusFlags(rawData: false), PadEditor.ReplyTimeoutMs, stop).ConfigureAwait(false);
        }
        rawSwitchedOn = false;
    }

    private async Task ReadLoopAsync(IInputSource source, CancellationToken cancel)
    {
        using (source)
        {
            var clock = Stopwatch.StartNew();
            var rate = new RateCounter();
            InputReport shown = default;
            InputReport last = default;
            long shownAt = long.MinValue / 2;
            try
            {
                while (true)
                {
                    byte[] report = await source.ReadAsync(cancel).ConfigureAwait(false);
                    if (!InputReport.TryParse(report, out var input))
                    {
                        continue;
                    }
                    long now = clock.ElapsedMilliseconds;
                    rate.Add(now);
                    // The dongle's counter and the cable's checksum change with every packet; the inputs may not.
                    var plain = input with { Counter = 0, Checksum = 0 };
                    long since = now - shownAt;
                    bool paced = since >= PublishIntervalMs && (plain != shown || since >= IdlePublishMs);
                    if (paced || plain != last)
                    {
                        Changed?.Invoke(new InputSnapshot(input, rate.PerSecond(now), clock.Elapsed.Ticks / TimeSpan.TicksPerMicrosecond, paced));
                    }
                    last = plain;
                    if (paced)
                    {
                        shown = plain;
                        shownAt = now;
                    }
                }
            }
            catch (IOException ex)
            {
                log.Write($"input stream ended: {ex.Message}");
            }
        }
    }

    // Reports in the last second.
    private sealed class RateCounter
    {
        private readonly Queue<long> times = new();

        public void Add(long now)
        {
            times.Enqueue(now);
            Trim(now);
        }

        public int PerSecond(long now)
        {
            Trim(now);
            return times.Count;
        }

        private void Trim(long now)
        {
            while (times.Count > 0 && now - times.Peek() >= 1000)
            {
                _ = times.Dequeue();
            }
        }
    }
}
