using Vader.Device;
using Vader.Protocol.Dock;

namespace Vader.Service;

// The charging dock's open channel. Requests return null for "no reply" and never throw for I/O; Closed turns true
// once the dock is gone.
internal interface IDockLink : IDisposable
{
    bool Closed { get; }

    event Action<DockPadState>? PadStateChanged;

    Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, int attempts, CancellationToken cancel);
}

internal interface IDockFinder
{
    // Any dock collection present; sends nothing.
    bool Present();

    IDockLink? Open();
}

internal sealed class HidDockFinder : IDockFinder
{
    public bool Present()
    {
        return DockChannel.Enumerate().Count > 0;
    }

    public IDockLink? Open()
    {
        return DockChannel.Open(DockChannel.Enumerate()) is { } channel ? new HidDockLink(channel) : null;
    }
}

internal sealed class HidDockLink(DockChannel channel) : IDockLink
{
    public bool Closed => channel.Closed;

    public event Action<DockPadState>? PadStateChanged
    {
        add => channel.PadStateChanged += value;
        remove => channel.PadStateChanged -= value;
    }

    public Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, int attempts, CancellationToken cancel)
    {
        return channel.RequestAsync(frame, timeoutMs, attempts, cancel);
    }

    public void Dispose()
    {
        channel.Dispose();
    }
}

internal sealed class NoDock : IDockFinder
{
    public bool Present()
    {
        return false;
    }

    public IDockLink? Open()
    {
        return null;
    }
}
