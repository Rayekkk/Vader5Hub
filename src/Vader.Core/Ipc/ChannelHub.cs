namespace Vader.Core.Ipc;

// The service end of the channel: answers each client's requests and pushes every status change to all of them.
// Transport-free, so tests drive it over in-process pipes.
public sealed class ChannelHub : IDisposable
{
    // The reply to Shutdown goes out before the pipe closes.
    private static readonly TimeSpan ReplyGrace = TimeSpan.FromMilliseconds(300);

    private readonly IBridgeControl control;
    private readonly ILog log;
    private readonly Action? shutdown;
    private readonly Lock gate = new();
    private readonly List<ChannelPeer> peers = [];
    private readonly Dictionary<ChannelPeer, InputFeed> watchers = [];

    // shutdown: how the service ends itself; without it Shutdown is refused.
    public ChannelHub(IBridgeControl control, ILog log, Action? shutdown = null)
    {
        this.control = control;
        this.log = log;
        this.shutdown = shutdown;
        control.StatusChanged += Broadcast;
        control.InputChanged += SendInput;
    }

    public int ClientCount
    {
        get
        {
            lock (gate)
            {
                return peers.Count;
            }
        }
    }

    // Serves one client until it disconnects or stop is cancelled, then disposes the stream. The client gets the
    // current status first, so it never has to ask.
    public async Task ServeAsync(Stream stream, CancellationToken stop)
    {
        using var peer = new ChannelPeer(stream, stop);
        int count = Add(peer);
        log.Write($"client connected ({count} now)");
        Task writer = peer.WriteLoopAsync();
        try
        {
            peer.Post(MessageCodec.Encode(ServerMessage.Push(control.Status)));
            await ReadLoopAsync(peer).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException)
        {
            log.Write($"client dropped: {ex.Message}");
        }
        catch (OperationCanceledException)
        {
            // Stopping, or the writer gave up on this client.
        }
        finally
        {
            count = Remove(peer);
            peer.Abort();
            await writer.ConfigureAwait(false);
            await stream.DisposeAsync().ConfigureAwait(false);
            log.Write($"client disconnected ({count} left)");
        }
    }

    // watch: how this client's WatchInput is applied; null where there is no client to push to.
    public async Task<ServerMessage> HandleAsync(byte[] frame, CancellationToken cancel, Action<InputFeed>? watch = null)
    {
        DecodedRequest decoded = MessageCodec.DecodeRequest(frame);
        if (decoded.Request is not { } request)
        {
            log.Write($"request {decoded.Id} refused: {decoded.Failure}");
            return ServerMessage.Reply(decoded.Id, decoded.Failure, null);
        }
        if (request.Kind == RequestKind.SetSteamMode && request.Mode is { } mode)
        {
            ResultKind result = await control.SetSteamModeAsync(mode, cancel).ConfigureAwait(false);
            return ServerMessage.Reply(request.Id, result, control.Status);
        }
        if (request.Kind == RequestKind.SetSpaceStation)
        {
            ResultKind result = await control.SetSpaceStationAsync(request.Value == 1, cancel).ConfigureAwait(false);
            return ServerMessage.Reply(request.Id, result, control.Status);
        }
        if (request.Kind == RequestKind.Shutdown)
        {
            return ServerMessage.Reply(request.Id, StartShutdown(), control.Status);
        }
        if (request.Kind == RequestKind.GetStatus)
        {
            return ServerMessage.Reply(request.Id, ResultKind.Ok, control.Status);
        }
        if (request.Kind == RequestKind.WatchInput)
        {
            watch?.Invoke((InputFeed)request.Value!.Value);
            return ServerMessage.Reply(request.Id, watch is null ? ResultKind.BadRequest : ResultKind.Ok, control.Status);
        }
        PadReply reply = await control.PadRequestAsync(request, cancel).ConfigureAwait(false);
        return ServerMessage.Reply(request.Id, reply.Result, control.Status, reply.Data);
    }

    private ResultKind StartShutdown()
    {
        if (shutdown is not { } end)
        {
            return ResultKind.BadRequest;
        }
        log.Write("shutdown asked by a client");
        _ = Task.Run(async () =>
        {
            await Task.Delay(ReplyGrace).ConfigureAwait(false);
            end();
        });
        return ResultKind.Ok;
    }

    public void Dispose()
    {
        control.StatusChanged -= Broadcast;
        control.InputChanged -= SendInput;
    }

    private async Task ReadLoopAsync(ChannelPeer peer)
    {
        while (await Framing.ReadAsync(peer.Stream, peer.Token).ConfigureAwait(false) is { } frame)
        {
            ServerMessage reply = await HandleAsync(frame, peer.Token, on => Watch(peer, on)).ConfigureAwait(false);
            peer.Post(MessageCodec.Encode(reply));
        }
    }

    private void Broadcast(BridgeStatus status)
    {
        byte[] payload = MessageCodec.Encode(ServerMessage.Push(status));
        ChannelPeer[] snapshot;
        lock (gate)
        {
            snapshot = [.. peers];
        }
        foreach (ChannelPeer peer in snapshot)
        {
            peer.Post(payload);
        }
    }

    // control.WatchInput only sets a flag, so it is called under the gate: two clients changing their watch at once
    // must not leave the service with the older answer.
    private void Watch(ChannelPeer peer, InputFeed feed)
    {
        lock (gate)
        {
            if (feed == InputFeed.Off)
            {
                _ = watchers.Remove(peer);
            }
            else
            {
                watchers[peer] = feed;
            }
            control.WatchInput(watchers.Count > 0);
        }
    }

    private void SendInput(InputSnapshot input)
    {
        ChannelPeer[] snapshot;
        lock (gate)
        {
            snapshot = [.. watchers.Where(w => input.Paced || w.Value == InputFeed.Full).Select(w => w.Key)];
        }
        if (snapshot.Length == 0)
        {
            return;
        }
        byte[] payload = MessageCodec.Encode(ServerMessage.PushInput(input));
        foreach (ChannelPeer peer in snapshot)
        {
            peer.PostInput(payload);
        }
    }

    private int Add(ChannelPeer peer)
    {
        lock (gate)
        {
            peers.Add(peer);
            return peers.Count;
        }
    }

    private int Remove(ChannelPeer peer)
    {
        lock (gate)
        {
            peers.Remove(peer);
            if (watchers.Remove(peer) && watchers.Count == 0)
            {
                control.WatchInput(false);
            }
            return peers.Count;
        }
    }
}
