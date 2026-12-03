using System.Diagnostics;
using Vader.Protocol;

namespace Vader.Device;

// The pad's command channel: one command in flight, paced as the pad needs.
// I/O errors propagate: MI_03 rejects a command report ("parameter is incorrect") and an unplugged pad fails the same
// way, and the caller decides whether that means "no reply".
public sealed class PadChannel : IDisposable
{
    private readonly HidStream hid;
    private readonly SemaphoreSlim inFlight = new(1, 1);
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private byte[] lastFrame = [];
    private long lastSentMs = -Pacing.RepeatWindowMs;

    private PadChannel(HidDevice device, HidStream hid)
    {
        Device = device;
        this.hid = hid;
    }

    public HidDevice Device { get; }

    // Status queries inserted before a quick identical repeat.
    public int RepeatsSeparated { get; private set; }

    public static PadChannel Open(HidDevice device)
    {
        var hid = HidStream.Open(device, write: true);
        if (hid.Caps.OutputLength == 0)
        {
            hid.Dispose();
            throw new IOException($"{device.Interface ?? device.Path} takes no output reports.");
        }
        return new PadChannel(device, hid);
    }

    // Sends a frame and returns the first reply to its command (report ID dropped); null on timeout.
    public async Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        await inFlight.WaitAsync(stop).ConfigureAwait(false);
        try
        {
            return await ExchangeAsync(frame, timeoutMs, reply => reply, stop).ConfigureAwait(false);
        }
        finally
        {
            inFlight.Release();
        }
    }

    // A request answered by several packets ([3] count, [4] index); null unless every packet arrived in time.
    public async Task<byte[][]?> RequestPacketsAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        await inFlight.WaitAsync(stop).ConfigureAwait(false);
        try
        {
            return await ExchangeAsync(frame, timeoutMs, PacketCollector(), stop).ConfigureAwait(false);
        }
        finally
        {
            inFlight.Release();
        }
    }

    private async Task<T?> ExchangeAsync<T>(byte[] frame, int timeoutMs, Func<byte[], T?> collect, CancellationToken stop)
        where T : class
    {
        var report = OutputReport(frame);
        // Before this command's timeout starts: the status query must not use up its time.
        await SeparateRepeatAsync(frame, stop).ConfigureAwait(false);
        await KeepGapAsync(stop).ConfigureAwait(false);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
        timeout.CancelAfter(timeoutMs);
        // An older buffered reply must not answer this request.
        Native.HidD_FlushQueue(hid.Handle);
        var buffer = new byte[hid.Caps.InputLength];
        try
        {
            lastFrame = frame;
            lastSentMs = clock.ElapsedMilliseconds;
            await hid.Stream.WriteAsync(report, timeout.Token).ConfigureAwait(false);
            while (true)
            {
                int read = await hid.Stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
                var reply = Frame.MatchReply(buffer.AsSpan(0, read), frame[Frame.CommandIndex]);
                var done = reply.IsEmpty ? null : collect(reply.ToArray());
                if (done is not null)
                {
                    return done;
                }
            }
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            return null;
        }
    }

    // Report ID 0 followed by the frame, sized to the collection's output report.
    private byte[] OutputReport(byte[] frame)
    {
        int room = hid.Caps.OutputLength - 1;
        if (Frame.UsedLength(frame) > room)
        {
            throw new ArgumentException($"The frame needs {Frame.UsedLength(frame)} bytes; this output report holds {room}.", nameof(frame));
        }
        var report = new byte[hid.Caps.OutputLength];
        frame.AsSpan(0, Math.Min(frame.Length, room)).CopyTo(report.AsSpan(1));
        return report;
    }

    private async Task SeparateRepeatAsync(byte[] frame, CancellationToken stop)
    {
        if (!Pacing.NeedsSeparator(lastFrame, frame, clock.ElapsedMilliseconds - lastSentMs))
        {
            return;
        }
        RepeatsSeparated++;
        await ExchangeAsync(Commands.Status(), Pacing.SeparatorTimeoutMs, reply => reply, stop).ConfigureAwait(false);
    }

    private async Task KeepGapAsync(CancellationToken stop)
    {
        int wait = Pacing.WaitBeforeSendMs(clock.ElapsedMilliseconds - lastSentMs);
        if (wait > 0)
        {
            await Task.Delay(wait, stop).ConfigureAwait(false);
        }
    }

    private static Func<byte[], byte[][]?> PacketCollector()
    {
        byte[][]? packets = null;
        int received = 0;
        return reply =>
        {
            if (!Blocks.IsPacket(reply) || (packets is not null && packets.Length != reply[Blocks.CountIndex]))
            {
                return null;
            }
            packets ??= new byte[reply[Blocks.CountIndex]][];
            int index = reply[Blocks.IndexIndex];
            if (packets[index] is null)
            {
                received++;
            }
            packets[index] = reply;
            return received == packets.Length ? packets : null;
        };
    }

    public void Dispose()
    {
        hid.Dispose();
        inFlight.Dispose();
    }
}
