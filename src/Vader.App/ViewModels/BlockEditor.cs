using System.Globalization;
using Vader.App.Services;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// One block of the active slot (profile or lights) as the editor pages change it. Every change goes to the pad at once
//; changes made while a write is under way are sent together after it, so a dragged slider
// ends on its last value without queueing every step. All writes of one slot in one window session share a backup
// stamp, so the service keeps one backup of how the block was before the session.
public sealed class BlockEditor(IBridgeConnection connection, BlockKind kind, Func<DateTime> now)
{
    private int? slot;
    private byte[]? bytes;
    private string? stamp;
    private bool writing;
    private bool pending;
    private bool tried;
    private int? stampSlot;
    private TaskCompletionSource? idle;

    // After a (re)load: the block to show, or null without one.
    public event Action? Loaded;

    // After every write: Ok or why it was refused.
    public event Action<ResultKind>? Wrote;

    public byte[]? Bytes => bytes;

    public int? Slot => slot;

    // Reads the slot's block unless this slot was read already; a refused read is tried again only when forced.
    public async Task LoadAsync(int? active, bool force = false)
    {
        // A write under way holds the newest changes of this slot; reading now would drop them.
        if (active == slot && (writing || (tried && !force)))
        {
            return;
        }
        tried = active is not null;
        // One backup per slot for the window's life: a reconnect does not start another.
        if (active is not null && active != stampSlot)
        {
            stamp = null;
            stampSlot = active;
        }
        slot = active;
        bytes = null;
        if (active is { } s)
        {
            var request = new Request(IpcProtocol.Version, 0, RequestKind.ReadBlock, Slot: s, Block: kind);
            ServerMessage reply = await connection.SendAsync(request).ConfigureAwait(true);
            bytes = reply.Result == ResultKind.Ok && slot == s ? reply.Data?.Bytes : null;
        }
        Loaded?.Invoke();
    }

    // Changes the held block and sends it; nothing happens without a loaded block.
    public Task EditAsync(Action<byte[]> change)
    {
        if (bytes is null || slot is not { } target)
        {
            return Task.CompletedTask;
        }
        change(bytes);
        if (writing)
        {
            pending = true;
            return Task.CompletedTask;
        }
        writing = true;
        idle = new TaskCompletionSource();
        return WriteLoopAsync(target);
    }

    // Done when no write is under way, e.g. before a restore that must not be written over.
    public Task Idle => idle?.Task ?? Task.CompletedTask;

    private async Task WriteLoopAsync(int target)
    {
        bool reload = false;
        try
        {
            do
            {
                pending = false;
                ResultKind result = await WriteAsync(target, [.. bytes!]).ConfigureAwait(true);
                if (result == ResultKind.NoReply && slot == target && bytes is not null)
                {
                    // A torn write leaves the pad's block half-written; the same block sent again writes
                    // the rest, because the service compares it with a fresh read.
                    result = await WriteAsync(target, [.. bytes]).ConfigureAwait(true);
                }
                Wrote?.Invoke(result);
                // The pad's block is not the one shown: show the pad's.
                reload = result is ResultKind.Stale or ResultKind.NotActive or ResultKind.NoReply;
                if (reload)
                {
                    break;
                }
            }
            // Another slot loaded meanwhile: its block is never sent to this one.
            while (pending && bytes is not null && slot == target);
        }
        finally
        {
            writing = false;
            idle?.TrySetResult();
        }
        if (reload)
        {
            await LoadAsync(slot, force: true).ConfigureAwait(true);
        }
    }

    // The pad is gone: nothing to show until it is back.
    public void Forget()
    {
        bool had = bytes is not null;
        tried = false;
        slot = null;
        bytes = null;
        if (had)
        {
            Loaded?.Invoke();
        }
    }

    private async Task<ResultKind> WriteAsync(int target, byte[] desired)
    {
        stamp ??= now().ToString(BlockBackups.TimeFormat, CultureInfo.InvariantCulture);
        var request = new Request(IpcProtocol.Version, 0, RequestKind.WriteBlock, Slot: target, Block: kind, Data: desired, Stamp: stamp);
        return (await connection.SendAsync(request).ConfigureAwait(true)).Result;
    }
}
