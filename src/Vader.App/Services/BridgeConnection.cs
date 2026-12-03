using System.IO;
using System.IO.Pipes;
using System.Security.Principal;
using Vader.Core.Ipc;

namespace Vader.App.Services;

// What the window knows about the service: not reachable, reachable with a status, or reachable but speaking another
// protocol version (Status null).
public sealed record ServiceState(bool Online, BridgeStatus? Status)
{
    public static readonly ServiceState Offline = new(false, null);
}

// The window's side of the channel to the service. Events come from pool threads.
public interface IBridgeConnection
{
    event Action<ServiceState>? StateChanged;

    event Action<InputSnapshot>? InputReceived;

    ServiceState State { get; }

    // Never throws; without a service the reply is NoReply.
    Task<ServerMessage> SendAsync(Request request);
}

// Connects to the service's pipe and keeps trying every couple of seconds while it is absent.
// log: where a failing event subscriber is reported (EventGuard).
public sealed class BridgeConnection(Action<string> log) : IBridgeConnection, IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);
    // A block write waits behind the pad's other work; a restore saves and reads back (up to ~15 s).
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(20);

    private readonly CancellationTokenSource stop = new();
    private readonly EventGuard events = new(log);
    private ChannelClient? client;
    private ServiceState state = ServiceState.Offline;
    private Task? loop;

    public event Action<ServiceState>? StateChanged;

    public event Action<InputSnapshot>? InputReceived;

    public ServiceState State => Volatile.Read(ref state);

    public void Start()
    {
        loop = Task.Run(() => RunAsync(stop.Token));
    }

    public async Task<ServerMessage> SendAsync(Request request)
    {
        if (Volatile.Read(ref client) is not { } current)
        {
            return ServerMessage.Reply(0, ResultKind.NoReply, null);
        }
        ServerMessage reply = await current.SendAsync(request, RequestTimeout, stop.Token).ConfigureAwait(false);
        OnReceived(reply);
        return reply;
    }

    public void Dispose()
    {
        stop.Cancel();
        _ = loop?.Wait(TimeSpan.FromSeconds(1));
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
        SetState(ServiceState.Offline);
    }

    private void OnReceived(ServerMessage message)
    {
        if (message.Kind == MessageKind.Input && message.Input is { } input)
        {
            events.Raise(InputReceived, input);
        }
        else if (message.Result == ResultKind.UnsupportedVersion)
        {
            SetState(new ServiceState(true, null));
        }
        else if (message.Status is { } status)
        {
            SetState(new ServiceState(true, status));
        }
    }

    private void SetState(ServiceState next)
    {
        if (next == Volatile.Read(ref state))
        {
            return;
        }
        Volatile.Write(ref state, next);
        events.Raise(StateChanged, next);
    }
}
