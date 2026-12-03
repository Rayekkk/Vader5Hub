using System.Threading.Channels;

namespace Vader.Core.Ipc;

// One connected client on the service side. Replies and pushes go through one queue and one writer, so frames
// never interleave and a slow client never blocks the code that raises a status change.
internal sealed class ChannelPeer : IDisposable
{
    // Far more than a healthy client ever has waiting; a client this far behind is cut off instead of growing
    // the service's memory.
    private const int MaxQueuedFrames = 16;

    private readonly CancellationTokenSource cancel;
    private readonly Channel<byte[]> outgoing = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(MaxQueuedFrames) { SingleReader = true });

    public ChannelPeer(Stream stream, CancellationToken stop)
    {
        Stream = stream;
        cancel = CancellationTokenSource.CreateLinkedTokenSource(stop);
    }

    public Stream Stream { get; }

    public CancellationToken Token => cancel.Token;

    public void Post(byte[] payload)
    {
        if (!outgoing.Writer.TryWrite(payload))
        {
            Abort();
        }
    }

    // Inputs are dropped rather than queued past half the queue: a client that falls behind loses reports, not the
    // room its replies and status need.
    public void PostInput(byte[] payload)
    {
        if (outgoing.Reader.Count < MaxQueuedFrames / 2)
        {
            _ = outgoing.Writer.TryWrite(payload);
        }
    }

    public async Task WriteLoopAsync()
    {
        try
        {
            await foreach (byte[] payload in outgoing.Reader.ReadAllAsync(cancel.Token).ConfigureAwait(false))
            {
                await Framing.WriteAsync(Stream, payload, cancel.Token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // The client is gone; Abort below ends its read side too.
        }
        finally
        {
            Abort();
        }
    }

    // Safe from any thread, also after Dispose: a broadcast may still hold this peer in its snapshot.
    public void Abort()
    {
        outgoing.Writer.TryComplete();
        try
        {
            cancel.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already closed.
        }
    }

    public void Dispose()
    {
        Abort();
        cancel.Dispose();
    }
}
