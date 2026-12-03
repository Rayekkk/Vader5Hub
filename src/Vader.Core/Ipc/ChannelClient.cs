using System.Collections.Concurrent;

namespace Vader.Core.Ipc;

// The client end of the channel: sends requests, matches responses by Id and hands everything else (pushed
// status, a message from another protocol version) to Received. Owns the stream.
public sealed class ChannelClient(Stream stream) : IDisposable
{
    private readonly SemaphoreSlim writeGate = new(1, 1);
    private readonly ConcurrentDictionary<int, TaskCompletionSource<ServerMessage>> pending = new();
    private int lastId;

    // Raised on the reading thread.
    public event Action<ServerMessage>? Received;

    // Reads until the service closes the channel; requests still waiting then get NoReply.
    public async Task RunAsync(CancellationToken cancel)
    {
        try
        {
            while (await Framing.ReadAsync(stream, cancel).ConfigureAwait(false) is { } frame)
            {
                Dispatch(frame);
            }
        }
        finally
        {
            foreach (int id in pending.Keys)
            {
                if (pending.TryRemove(id, out TaskCompletionSource<ServerMessage>? waiter))
                {
                    waiter.TrySetResult(ServerMessage.Reply(id, ResultKind.NoReply, null));
                }
            }
        }
    }

    public Task<ServerMessage> SendAsync(RequestKind kind, SteamMode? mode, TimeSpan timeout, CancellationToken cancel)
    {
        return SendAsync(new Request(IpcProtocol.Version, 0, kind, mode), timeout, cancel);
    }

    // Never throws: a lost channel, a timeout or cancellation all come back as NoReply. Version and Id are set here.
    public async Task<ServerMessage> SendAsync(Request request, TimeSpan timeout, CancellationToken cancel)
    {
        int id = Interlocked.Increment(ref lastId);
        var waiter = new TaskCompletionSource<ServerMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = waiter;
        try
        {
            byte[] payload = MessageCodec.Encode(request with { Version = IpcProtocol.Version, Id = id });
            await writeGate.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                await Framing.WriteAsync(stream, payload, cancel).ConfigureAwait(false);
            }
            finally
            {
                writeGate.Release();
            }
            return await waiter.Task.WaitAsync(timeout, cancel).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or ObjectDisposedException or OperationCanceledException)
        {
            return ServerMessage.Reply(id, ResultKind.NoReply, null);
        }
        finally
        {
            pending.TryRemove(id, out _);
        }
    }

    public void Dispose()
    {
        stream.Dispose();
        writeGate.Dispose();
    }

    private void Dispatch(byte[] frame)
    {
        ServerMessage? message = MessageCodec.DecodeServerMessage(frame);
        if (message is null)
        {
            return;
        }
        if (message.Kind == MessageKind.Response && pending.TryRemove(message.Id, out TaskCompletionSource<ServerMessage>? waiter))
        {
            waiter.TrySetResult(message);
            return;
        }
        Received?.Invoke(message);
    }
}
