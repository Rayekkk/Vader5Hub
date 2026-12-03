using System.IO.Pipes;
using System.Security.Principal;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Agent;

// What the agent knows about the service: not reachable, reachable with a status, or reachable but speaking
// another protocol version (Status null).
internal sealed record LinkState(bool Online, BridgeStatus? Status)
{
    public static readonly LinkState Offline = new(false, null);
}

// The agent's connection to the service. While the service is absent it tries again every few seconds; nothing
// spins in between.
internal sealed class ServiceLink(Action<string> log) : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StopWait = TimeSpan.FromSeconds(1);

    private readonly CancellationTokenSource stop = new();
    private readonly EventGuard events = new(log);
    private ChannelClient? client;
    private LinkState state = LinkState.Offline;

    // Statuses the service pushed; a reply's status older than the last push is not taken. The check and the state
    // change are one step under stateGate, so a push cannot land between them.
    private readonly Lock stateGate = new();
    private int pushes;
    private Task? loop;

    // Raised from a pool thread whenever State changes.
    public event Action? Changed;

    // The pad's input while WatchInput asked for it, from the link's reading thread.
    public event Action<InputSnapshot>? InputReceived;

    public LinkState State => Volatile.Read(ref state);

    public void Start()
    {
        loop = Task.Run(() => RunAsync(stop.Token));
    }

    public void RequestSteamMode(SteamMode mode)
    {
        if (Volatile.Read(ref client) is { } current)
        {
            _ = SendModeAsync(current, mode);
        }
    }

    // Sends a request without waiting; its reply's status is taken like any other. Dropped while offline.
    // Fire and forget; done gets the result (NoReply without a service), on a pool thread.
    public void Send(Request request, Action<ResultKind>? done = null)
    {
        if (Volatile.Read(ref client) is { } current)
        {
            _ = SendRequestAsync(current, request, done);
            return;
        }
        done?.Invoke(ResultKind.NoReply);
    }

    // The reply, or null while offline; the reply's status is taken like any other.
    public async Task<ServerMessage?> AskAsync(Request request)
    {
        if (Volatile.Read(ref client) is not { } current)
        {
            return null;
        }
        int before = Volatile.Read(ref pushes);
        ServerMessage reply = await current.SendAsync(request, RequestTimeout, stop.Token).ConfigureAwait(false);
        OnReply(reply, before);
        return reply;
    }

    public void Dispose()
    {
        stop.Cancel();
        _ = loop?.Wait(StopWait);
        stop.Dispose();
    }

    private async Task RunAsync(CancellationToken cancel)
    {
        while (!cancel.IsCancellationRequested)
        {
            if (await TryConnectAsync(cancel).ConfigureAwait(false) is { } pipe)
            {
                await ServeAsync(new ChannelClient(pipe), cancel).ConfigureAwait(false);
            }
            try
            {
                await Task.Delay(RetryDelay, cancel).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    // Identification only: whoever serves the pipe learns who the user is but cannot act as them.
    private static async Task<NamedPipeClientStream?> TryConnectAsync(CancellationToken cancel)
    {
        var pipe = new NamedPipeClientStream(".", IpcProtocol.PipeName, PipeDirection.InOut,
            PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        try
        {
            // A zero timeout is a single attempt; a longer one would spin while the pipe does not exist.
            await pipe.ConnectAsync(0, cancel).ConfigureAwait(false);
            return pipe;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            return null;
        }
    }

    private async Task ServeAsync(ChannelClient connected, CancellationToken cancel)
    {
        using (connected)
        {
            log("service connected");
            connected.Received += OnReceived;
            Volatile.Write(ref client, connected);
            try
            {
                await connected.RunAsync(cancel).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or OperationCanceledException)
            {
                // The service went away or sent something unreadable; reconnect either way.
            }
            Volatile.Write(ref client, null);
        }
        SetState(LinkState.Offline);
        log("service disconnected");
    }

    private async Task SendModeAsync(ChannelClient current, SteamMode mode)
    {
        int before = Volatile.Read(ref pushes);
        ServerMessage reply = await current.SendAsync(RequestKind.SetSteamMode, mode, RequestTimeout, stop.Token).ConfigureAwait(false);
        log($"Steam mode {mode}: {reply.Result}");
        OnReply(reply, before);
    }

    private async Task SendRequestAsync(ChannelClient current, Request request, Action<ResultKind>? done)
    {
        int before = Volatile.Read(ref pushes);
        ServerMessage reply = await current.SendAsync(request, RequestTimeout, stop.Token).ConfigureAwait(false);
        log($"{request.Kind} {request.Value ?? request.Slot}: {reply.Result}");
        OnReply(reply, before);
        done?.Invoke(reply.Result);
    }

    // A reply is handled on a pool thread and can come after a newer pushed status (e.g. Steam taking the pad);
    // its status counts only when nothing was pushed while it was on its way.
    private void OnReply(ServerMessage reply, int pushesBefore)
    {
        lock (stateGate)
        {
            if (reply.Result != ResultKind.UnsupportedVersion && pushes != pushesBefore)
            {
                return;
            }
            OnReceived(reply);
        }
    }

    private void OnReceived(ServerMessage message)
    {
        if (message.Kind == MessageKind.Input && message.Input is { } input)
        {
            events.Raise(InputReceived, input);
            return;
        }
        lock (stateGate)
        {
            if (message.Kind == MessageKind.Status)
            {
                pushes++;
            }
            if (message.Result == ResultKind.UnsupportedVersion)
            {
                log($"service speaks protocol {message.Version}, agent {IpcProtocol.Version}");
                SetState(new LinkState(true, null));
            }
            else if (message.Status is { } status)
            {
                SetState(new LinkState(true, status));
            }
        }
    }

    private void SetState(LinkState next)
    {
        Volatile.Write(ref state, next);
        events.Raise(Changed);
    }
}
