using System.IO.Pipes;
using System.Threading.Channels;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Tests;

public class ChannelHubTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task Every_request_kind_is_answered_over_a_pipe()
    {
        var control = new FakeControl();
        using var hub = new ChannelHub(control, new NullLog());
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using Connection connection = await Connection.OpenAsync(hub, cancel.Token);

        ServerMessage first = await connection.Pushes.Reader.ReadAsync(cancel.Token);
        Assert.Equal(MessageKind.Status, first.Kind);
        Assert.Equal(SteamMode.Auto, first.Status!.SteamMode);

        ServerMessage status = await connection.Client.SendAsync(RequestKind.GetStatus, null, Timeout, cancel.Token);
        Assert.Equal(MessageKind.Response, status.Kind);
        Assert.Equal(ResultKind.Ok, status.Result);
        Assert.Equal(control.Status, status.Status);

        ServerMessage set = await connection.Client.SendAsync(RequestKind.SetSteamMode, SteamMode.Never, Timeout, cancel.Token);
        Assert.Equal(ResultKind.Ok, set.Result);
        Assert.Equal(SteamMode.Never, set.Status!.SteamMode);
        Assert.Equal(SteamMode.Never, control.Status.SteamMode);
    }

    [Fact]
    public async Task Shutdown_is_answered_first_and_then_ends_the_service_and_a_hub_without_a_way_to_end_refuses_it()
    {
        var control = new FakeControl();
        var ended = new TaskCompletionSource();
        using var hub = new ChannelHub(control, new NullLog(), () => ended.TrySetResult());
        byte[] shutdown = MessageCodec.Encode(new Request(IpcProtocol.Version, 1, RequestKind.Shutdown));

        ServerMessage reply = await hub.HandleAsync(shutdown, CancellationToken.None);

        Assert.Equal(ResultKind.Ok, reply.Result);
        Assert.False(ended.Task.IsCompleted);
        await ended.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(control.LastPadRequest);
        using var console = new ChannelHub(control, new NullLog());
        Assert.Equal(ResultKind.BadRequest, (await console.HandleAsync(shutdown, CancellationToken.None)).Result);
    }

    [Fact]
    public async Task Space_station_is_switched_off_and_back_on_and_any_other_value_is_refused()
    {
        var control = new FakeControl();
        using var hub = new ChannelHub(control, new NullLog());

        ServerMessage off = await hub.HandleAsync(MessageCodec.Encode(new Request(IpcProtocol.Version, 1, RequestKind.SetSpaceStation, Value: 0)), CancellationToken.None);
        Assert.Equal((ResultKind.Ok, SpaceStationStart.Disabled), (off.Result, off.Status!.SpaceStation));
        ServerMessage on = await hub.HandleAsync(MessageCodec.Encode(new Request(IpcProtocol.Version, 2, RequestKind.SetSpaceStation, Value: 1)), CancellationToken.None);
        Assert.Equal(SpaceStationStart.Automatic, on.Status!.SpaceStation);
        ServerMessage odd = await hub.HandleAsync(MessageCodec.Encode(new Request(IpcProtocol.Version, 3, RequestKind.SetSpaceStation, Value: 2)), CancellationToken.None);
        Assert.Equal(ResultKind.BadRequest, odd.Result);
        Assert.Null(control.LastPadRequest);
    }

    [Fact]
    public async Task Another_version_gets_an_answer_and_the_channel_stays_open()
    {
        using var hub = new ChannelHub(new FakeControl(), new NullLog());
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        (NamedPipeServerStream server, NamedPipeClientStream client) = await PipePairAsync();
        await using (client)
        {
            Task serving = hub.ServeAsync(server, cancel.Token);
            Assert.Equal(MessageKind.Status, (await ReadAsync(client, cancel.Token)).Kind);

            await Framing.WriteAsync(client, """{"version":99,"id":7,"kind":"Teleport"}"""u8.ToArray(), cancel.Token);
            ServerMessage refused = await ReadAsync(client, cancel.Token);
            Assert.Equal(ResultKind.UnsupportedVersion, refused.Result);
            Assert.Equal(7, refused.Id);
            Assert.Equal(IpcProtocol.Version, refused.Version);

            await Framing.WriteAsync(client, MessageCodec.Encode(new Request(IpcProtocol.Version, 8, RequestKind.GetStatus)), cancel.Token);
            ServerMessage answered = await ReadAsync(client, cancel.Token);
            Assert.Equal(ResultKind.Ok, answered.Result);
            Assert.Equal(8, answered.Id);

            client.Close();
            await serving.WaitAsync(Timeout, cancel.Token);
            Assert.Equal(0, hub.ClientCount);
        }
    }

    [Fact]
    public async Task A_status_change_is_pushed_to_every_client()
    {
        var control = new FakeControl();
        using var hub = new ChannelHub(control, new NullLog());
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using Connection one = await Connection.OpenAsync(hub, cancel.Token);
        await using Connection two = await Connection.OpenAsync(hub, cancel.Token);
        // The first push proves each client is registered before the change.
        Assert.False((await one.Pushes.Reader.ReadAsync(cancel.Token)).Status!.SteamOwnsPad);
        Assert.False((await two.Pushes.Reader.ReadAsync(cancel.Token)).Status!.SteamOwnsPad);
        Assert.Equal(2, hub.ClientCount);

        control.Change(control.Status with { SteamOwnsPad = true, Attention = AttentionCode.SpaceStation });

        foreach (Connection connection in new[] { one, two })
        {
            ServerMessage push = await connection.Pushes.Reader.ReadAsync(cancel.Token);
            Assert.Equal(MessageKind.Status, push.Kind);
            Assert.Equal(0, push.Id);
            Assert.True(push.Status!.SteamOwnsPad);
            Assert.Equal(AttentionCode.SpaceStation, push.Status.Attention);
        }
    }

    [Fact]
    public async Task Only_a_watching_client_gets_input_and_its_leaving_stops_the_watch()
    {
        var control = new FakeControl();
        using var hub = new ChannelHub(control, new NullLog());
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using Connection watcher = await Connection.OpenAsync(hub, cancel.Token);
        await using Connection other = await Connection.OpenAsync(hub, cancel.Token);
        _ = await watcher.Pushes.Reader.ReadAsync(cancel.Token);
        _ = await other.Pushes.Reader.ReadAsync(cancel.Token);

        var watch = new Request(IpcProtocol.Version, 0, RequestKind.WatchInput, Value: 1);
        Assert.Equal(ResultKind.Ok, (await watcher.Client.SendAsync(watch, Timeout, cancel.Token)).Result);
        Assert.True(control.Watching);
        control.SendInput(new InputSnapshot(new Protocol.InputReport { Buttons = Protocol.PadButtons.A }, 480));

        ServerMessage input = await watcher.Pushes.Reader.ReadAsync(cancel.Token);
        Assert.Equal(MessageKind.Input, input.Kind);
        Assert.Equal(Protocol.PadButtons.A, input.Input!.Report.Buttons);
        Assert.Equal(480, input.Input.Rate);
        Assert.False(other.Pushes.Reader.TryRead(out _));

        ServerMessage read = await other.Client.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.ReadSlots), Timeout, cancel.Token);
        Assert.Equal(ResultKind.NotActive, read.Result);
        Assert.Equal((ushort)7, read.Data!.Version);
        Assert.Equal(RequestKind.ReadSlots, control.LastPadRequest!.Kind);

        await watcher.DisposeAsync();
        Assert.False(control.Watching);
    }

    [Fact]
    public async Task Only_a_full_feed_watcher_gets_the_reports_between_paced_ones()
    {
        var control = new FakeControl();
        using var hub = new ChannelHub(control, new NullLog());
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        await using Connection paced = await Connection.OpenAsync(hub, cancel.Token);
        await using Connection full = await Connection.OpenAsync(hub, cancel.Token);
        _ = await paced.Pushes.Reader.ReadAsync(cancel.Token);
        _ = await full.Pushes.Reader.ReadAsync(cancel.Token);
        _ = await paced.Client.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.WatchInput, Value: (int)InputFeed.Paced), Timeout, cancel.Token);
        _ = await full.Client.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.WatchInput, Value: (int)InputFeed.Full), Timeout, cancel.Token);

        control.SendInput(new InputSnapshot(new Protocol.InputReport { Buttons = Protocol.PadButtons.B }, 500, 1000, Paced: false));
        control.SendInput(new InputSnapshot(new Protocol.InputReport { Buttons = Protocol.PadButtons.A }, 500, 2000));

        Assert.Equal(Protocol.PadButtons.B, (await full.Pushes.Reader.ReadAsync(cancel.Token)).Input!.Report.Buttons);
        Assert.Equal(Protocol.PadButtons.A, (await full.Pushes.Reader.ReadAsync(cancel.Token)).Input!.Report.Buttons);
        Assert.Equal(Protocol.PadButtons.A, (await paced.Pushes.Reader.ReadAsync(cancel.Token)).Input!.Report.Buttons);
        Assert.False(paced.Pushes.Reader.TryRead(out _));
    }

    [Fact]
    public async Task A_waiting_request_gets_no_reply_when_the_service_goes_away()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        (NamedPipeServerStream server, NamedPipeClientStream pipe) = await PipePairAsync();
        using var client = new ChannelClient(pipe);
        Task reading = client.RunAsync(cancel.Token);
        Task<ServerMessage> request = client.SendAsync(RequestKind.GetStatus, null, Timeout, cancel.Token);
        Assert.NotNull(await Framing.ReadAsync(server, cancel.Token));
        await server.DisposeAsync();

        Assert.Equal(ResultKind.NoReply, (await request).Result);
        await reading.WaitAsync(Timeout, cancel.Token);
    }

    private static async Task<ServerMessage> ReadAsync(Stream stream, CancellationToken cancel)
    {
        byte[]? frame = await Framing.ReadAsync(stream, cancel);
        Assert.NotNull(frame);
        ServerMessage? message = MessageCodec.DecodeServerMessage(frame);
        Assert.NotNull(message);
        return message;
    }

    private static async Task<(NamedPipeServerStream Server, NamedPipeClientStream Client)> PipePairAsync()
    {
        string name = $"Vader.Tests.{Guid.NewGuid():N}";
        var server = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        await Task.WhenAll(server.WaitForConnectionAsync(), client.ConnectAsync());
        return (server, client);
    }

    // A hub-served pipe with a client reading it; pushes land in a queue the test awaits.
    private sealed class Connection : IAsyncDisposable
    {
        private Task serving = Task.CompletedTask;
        private Task reading = Task.CompletedTask;

        private Connection(ChannelClient client)
        {
            Client = client;
            client.Received += message => Pushes.Writer.TryWrite(message);
        }

        public ChannelClient Client { get; }

        public Channel<ServerMessage> Pushes { get; } = Channel.CreateUnbounded<ServerMessage>();

        public static async Task<Connection> OpenAsync(ChannelHub hub, CancellationToken cancel)
        {
            (NamedPipeServerStream server, NamedPipeClientStream pipe) = await PipePairAsync();
            var connection = new Connection(new ChannelClient(pipe));
            connection.serving = hub.ServeAsync(server, cancel);
            connection.reading = connection.Client.RunAsync(cancel);
            return connection;
        }

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await serving.WaitAsync(Timeout);
            await reading.WaitAsync(Timeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private sealed class FakeControl : IBridgeControl
    {
        public event Action<BridgeStatus>? StatusChanged;

        public BridgeStatus Status { get; private set; } = BridgeStatus.NoPad(SteamMode.Auto);

        public Task<ResultKind> SetSteamModeAsync(SteamMode mode, CancellationToken cancel)
        {
            Change(Status with { SteamMode = mode });
            return Task.FromResult(ResultKind.Ok);
        }

        public Task<ResultKind> SetSpaceStationAsync(bool enabled, CancellationToken cancel)
        {
            Change(Status with { SpaceStation = enabled ? SpaceStationStart.Automatic : SpaceStationStart.Disabled });
            return Task.FromResult(ResultKind.Ok);
        }

        public event Action<InputSnapshot>? InputChanged;

        public Request? LastPadRequest { get; private set; }

        public bool Watching { get; private set; }

        public void WatchInput(bool any)
        {
            Watching = any;
        }

        public void SendInput(InputSnapshot input)
        {
            InputChanged?.Invoke(input);
        }

        public Task<PadReply> PadRequestAsync(Request request, CancellationToken cancel)
        {
            LastPadRequest = request;
            return Task.FromResult(new PadReply(ResultKind.NotActive, new PadData(Version: 7)));
        }

        public void Change(BridgeStatus status)
        {
            Status = status;
            StatusChanged?.Invoke(status);
        }
    }

    private sealed class NullLog : ILog
    {
        public void Write(string message)
        {
        }
    }
}
