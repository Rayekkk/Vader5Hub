using Vader.App.Services;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Tests;

// The window's side of the service, scripted: replies Ok with the slot names, backups and settings set here unless a
// request kind is given another result.
internal sealed class FakeConnection(ServiceState state) : IBridgeConnection
{
    public event Action<ServiceState>? StateChanged;

    public event Action<InputSnapshot>? InputReceived;

    public ServiceState State { get; private set; } = state;

    public List<Request> Sent { get; } = [];

    public string[] Titles { get; } = ["", "", "", ""];

    public List<Backup> Backups { get; } = [];

    public HardwareSettings? Hardware { get; set; }

    public Dictionary<RequestKind, ResultKind> Results { get; } = [];

    // Answers for the next block writes, one each, before Results applies.
    public Queue<ResultKind> NextWrites { get; } = [];

    // The pad's blocks by kind, for every slot; a written block replaces the stored one. Without one a profile read
    // returns a blank block named from Titles.
    public Dictionary<BlockKind, byte[]> Stored { get; } = [];

    public void Push(ServiceState next)
    {
        State = next;
        StateChanged?.Invoke(next);
    }

    public void Feed(InputSnapshot input)
    {
        InputReceived?.Invoke(input);
    }

    public Task<ServerMessage> SendAsync(Request request)
    {
        Sent.Add(request);
        if (request.Kind == RequestKind.WriteBlock && HeldWrites is { } held)
        {
            return ReplyLaterAsync(request, held.Task);
        }
        return Task.FromResult(Reply(request));
    }

    // While set, block writes wait for it, so a test can act while a write is under way.
    public TaskCompletionSource? HeldWrites { get; set; }

    private async Task<ServerMessage> ReplyLaterAsync(Request request, Task release)
    {
        await release.ConfigureAwait(true);
        return Reply(request);
    }

    private ServerMessage Reply(Request request)
    {
        if (request.Kind == RequestKind.WriteBlock && NextWrites.TryDequeue(out ResultKind next) && next != ResultKind.Ok)
        {
            return ServerMessage.Reply(request.Id, next, State.Status);
        }
        if (Results.TryGetValue(request.Kind, out ResultKind refused))
        {
            return ServerMessage.Reply(request.Id, refused, State.Status);
        }
        if (request is { Kind: RequestKind.WriteBlock, Block: { } written, Data: { } bytes })
        {
            Stored[written] = [.. bytes];
        }
        PadData? data = request switch
        {
            { Kind: RequestKind.ReadBlock, Block: { } kind } when Stored.TryGetValue(kind, out byte[]? stored) => new PadData([.. stored]),
            { Kind: RequestKind.ReadBlock, Slot: { } slot } => Profile(slot),
            { Kind: RequestKind.ListBackups } => new PadData(Backups: Backups),
            { Kind: RequestKind.ReadHardware or RequestKind.ChangeHardware } when Hardware is not null => new PadData(Hardware: Hardware),
            _ => null,
        };
        return ServerMessage.Reply(request.Id, ResultKind.Ok, State.Status, data);
    }

    private PadData Profile(int slot)
    {
        var bytes = new byte[Blocks.Profile.Length];
        ProfileTitle.Write(bytes, Titles[slot]);
        return new PadData(bytes);
    }
}
