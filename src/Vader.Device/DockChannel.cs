using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.Device;

// The Charging Dock 2 Pro's HID collection: one command in flight, its reply matched by command byte, and a reader
// that runs all the time because the dock also reports a seated pad (0xEF) unasked. Opened shared, as Space Station
// opens it. I/O errors end the reader; Closed then tells the owner to drop the channel.
public sealed class DockChannel : IDisposable
{
    // The dock's USB IDs: Flydigi's vendor ID and product IDs 0x6000–0x6FFF.
    public const string HardwareFamily = "vid_37d7&pid_6";

    // Space Station waits this long after opening before its first command.
    public const int SettleMs = 500;

    private readonly HidStream hid;
    private readonly byte reportId;
    private readonly SemaphoreSlim inFlight = new(1, 1);
    private readonly CancellationTokenSource stop = new();
    private readonly Task reader;
    private TaskCompletionSource<byte[]>? pending;
    private byte pendingCommand;

    private DockChannel(HidDevice device, HidStream hid)
    {
        Device = device;
        this.hid = hid;
        reportId = HidDevice.OutputReportId(hid.Handle, hid.Caps);
        reader = Task.Run(ReadLoopAsync);
    }

    public HidDevice Device { get; }

    public bool Closed => reader.IsCompleted;

    // The last 0xEF report; null until one came.
    public DockPadState? PadState { get; private set; }

    public event Action<DockPadState>? PadStateChanged;

    public static IReadOnlyList<HidDevice> Enumerate()
    {
        return HidDevice.Enumerate(HardwareFamily);
    }

    // The first collection that takes output reports; null when none opens.
    public static DockChannel? Open(IEnumerable<HidDevice> devices)
    {
        foreach (var device in devices.Where(d => d.Caps is { OutputLength: > 0, InputLength: > 0 }))
        {
            try
            {
                return new DockChannel(device, HidStream.Open(device, write: true));
            }
            catch (IOException)
            {
            }
        }
        return null;
    }

    // Sends the frame up to attempts times; the reply (report ID dropped) or null when none came in time.
    public async Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, int attempts, CancellationToken cancel)
    {
        await inFlight.WaitAsync(cancel).ConfigureAwait(false);
        try
        {
            for (int i = 0; i < attempts && !Closed; i++)
            {
                if (await ExchangeAsync(frame, timeoutMs, cancel).ConfigureAwait(false) is { } reply)
                {
                    return reply;
                }
            }
            return null;
        }
        finally
        {
            inFlight.Release();
        }
    }

    private async Task<byte[]?> ExchangeAsync(byte[] frame, int timeoutMs, CancellationToken cancel)
    {
        var waiting = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        pendingCommand = frame[2];
        Volatile.Write(ref pending, waiting);
        try
        {
            await hid.Stream.WriteAsync(OutputReport(frame), cancel).ConfigureAwait(false);
            return await waiting.Task.WaitAsync(TimeSpan.FromMilliseconds(timeoutMs), cancel).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        finally
        {
            Volatile.Write(ref pending, null);
        }
    }

    private byte[] OutputReport(byte[] frame)
    {
        int room = hid.Caps.OutputLength - 1;
        if (frame.Length > room)
        {
            throw new ArgumentException($"The frame needs {frame.Length} bytes; the dock's output report holds {room}.", nameof(frame));
        }
        var report = new byte[hid.Caps.OutputLength];
        report[0] = reportId;
        frame.CopyTo(report.AsSpan(1));
        return report;
    }

    private async Task ReadLoopAsync()
    {
        var buffer = new byte[hid.Caps.InputLength];
        try
        {
            while (!stop.IsCancellationRequested)
            {
                int read = await hid.Stream.ReadAsync(buffer, stop.Token).ConfigureAwait(false);
                Dispatch(Frame.Normalize(buffer.AsSpan(0, read)).ToArray());
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
        }
    }

    private void Dispatch(byte[] report)
    {
        byte? command = DockFrame.CommandOf(report);
        if (command == DockFrame.Status && DockPadState.Parse(report) is { } state)
        {
            PadState = state;
            PadStateChanged?.Invoke(state);
        }
        else if (command is not null && command == pendingCommand)
        {
            Volatile.Read(ref pending)?.TrySetResult(report);
        }
    }

    public void Dispose()
    {
        stop.Cancel();
        hid.Dispose();
        try
        {
            reader.Wait(TimeSpan.FromSeconds(1));
        }
        catch (AggregateException)
        {
        }
        stop.Dispose();
        inFlight.Dispose();
    }
}
