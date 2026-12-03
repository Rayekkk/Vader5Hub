using System.Globalization;
using Vader.App.Services;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// A whole slot (profile, lights, macros) read and written through the service, for the profile file and the factory
// reset. The three writes share one backup stamp, so one backup row undoes them all.
internal sealed class SlotBlocks(IBridgeConnection connection, Editors editors, Func<DateTime> now)
{
    private static readonly BlockKind[] Kinds = [BlockKind.Profile, BlockKind.Lights, BlockKind.Macros];

    public async Task<(ResultKind Result, byte[][] Blocks)> ReadAllAsync(int slot)
    {
        // A live edit under way would be read half-done.
        await Task.WhenAll(editors.Profile.Idle, editors.LightBlock.Idle, editors.MacroBlock.Idle).ConfigureAwait(true);
        var blocks = new byte[Kinds.Length][];
        for (int i = 0; i < Kinds.Length; i++)
        {
            var request = new Request(IpcProtocol.Version, 0, RequestKind.ReadBlock, Slot: slot, Block: Kinds[i]);
            ServerMessage reply = await connection.SendAsync(request).ConfigureAwait(true);
            if (reply.Result != ResultKind.Ok || reply.Data?.Bytes is not { } bytes)
            {
                return (reply.Result == ResultKind.Ok ? ResultKind.NoReply : reply.Result, []);
            }
            blocks[i] = bytes;
        }
        return (ResultKind.Ok, blocks);
    }

    public async Task<ResultKind> WriteAllAsync(int slot, ProfileFile file)
    {
        (ResultKind result, byte[][] current) = await ReadAllAsync(slot).ConfigureAwait(true);
        if (result != ResultKind.Ok)
        {
            return result;
        }
        // The data version is the save's to set (BlockWrites.Matches); the file's would only add a chunk to write.
        byte[] profile = [.. file.Profile];
        current[0].AsSpan(BlockWrites.DataVersionIndex, 2).CopyTo(profile.AsSpan(BlockWrites.DataVersionIndex));
        string stamp = now().ToString(BlockBackups.TimeFormat, CultureInfo.InvariantCulture);
        byte[][] desired = [profile, file.Lights, file.Macros];
        for (int i = 0; i < Kinds.Length && result == ResultKind.Ok; i++)
        {
            result = await WriteAsync(new Request(IpcProtocol.Version, 0, RequestKind.WriteBlock, Slot: slot, Block: Kinds[i], Data: desired[i], Stamp: stamp)).ConfigureAwait(true);
        }
        return result;
    }

    // The editors show what the pad holds now.
    public async Task ReloadAsync(int slot)
    {
        await editors.LightBlock.LoadAsync(slot, force: true).ConfigureAwait(true);
        if (editors.Profile.Slot == slot)
        {
            await editors.Profile.LoadAsync(slot, force: true).ConfigureAwait(true);
        }
        if (editors.MacroBlock.Slot != slot)
        {
            return;
        }
        // The loaded macros replace an unapplied draft.
        if (editors.Macros.Dirty)
        {
            await editors.Macros.DiscardCommand.ExecuteAsync(null).ConfigureAwait(true);
        }
        else
        {
            await editors.MacroBlock.LoadAsync(slot, force: true).ConfigureAwait(true);
        }
    }

    private async Task<ResultKind> WriteAsync(Request request)
    {
        ResultKind result = (await connection.SendAsync(request).ConfigureAwait(true)).Result;
        // A torn write is finished by the same block sent again; a stale cache is read again by the retry.
        if (result is ResultKind.NoReply or ResultKind.Stale)
        {
            result = (await connection.SendAsync(request).ConfigureAwait(true)).Result;
        }
        return result;
    }
}
