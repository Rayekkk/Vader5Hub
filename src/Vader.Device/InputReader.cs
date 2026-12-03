namespace Vader.Device;

// Reads input reports without sending anything; enables nothing on the pad.
public sealed class InputReader : IDisposable
{
    private readonly HidStream hid;
    private readonly byte[] buffer;

    private InputReader(HidDevice device, HidStream hid)
    {
        Device = device;
        this.hid = hid;
        buffer = new byte[hid.Caps.InputLength];
    }

    public HidDevice Device { get; }

    public static InputReader Open(HidDevice device)
    {
        return new InputReader(device, HidStream.Open(device, write: false));
    }

    // The next input report as Windows delivers it, report ID included.
    public async Task<byte[]> ReadAsync(CancellationToken cancel)
    {
        int read = await hid.Stream.ReadAsync(buffer, cancel).ConfigureAwait(false);
        return buffer[..read];
    }

    public void Dispose()
    {
        hid.Dispose();
    }
}
