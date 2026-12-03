using Vader.Core;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Service;

// Writes to the active slot as a transaction: backup before the first write over a block, only the
// chunks that differ, every packet acknowledged, then one flash save per burst (BlockCache.SaveDelayMs).
internal sealed class LiveWrites(BlockCache cache, IBackupStore backups, Random random, Func<long> clock, Func<DateTime> now, ILog log)
{
    // Space Station waits 500 ms for each packet's acknowledgement and up to 10 s for a save.
    private const int AckTimeoutMs = 500;
    private const int SaveTimeoutMs = 10_000;

    // Blocks whose last write was torn, so the pad's RAM holds part of it. A save (0xA6 stores the whole
    // slot) would put that into flash; the next write of the block compares with a fresh read and sends the rest.
    private readonly HashSet<(int Slot, BlockKind Kind)> torn = [];

    public BlockCache Cache => cache;

    public long? DueAt => cache.DueAt();

    public async Task<PadReply> WriteAsync(IPadLink link, Request request, PadEditor editor, CancellationToken stop)
    {
        int slot = request.Slot!.Value;
        BlockKind kind = request.Block!.Value;
        SlotVersions? slots = await editor.VersionsAsync(link, stop).ConfigureAwait(false);
        if (slots is null)
        {
            return PadReply.NoReply;
        }
        switch (cache.Check(slot, kind, slots))
        {
            case WriteCheck.NotActive:
                return new PadReply(ResultKind.NotActive, new PadData(Slots: slots));
            case WriteCheck.ChangedElsewhere when !torn.Contains((slot, kind)):
                return await StaleAsync(link, editor, slot, kind, slots, stop).ConfigureAwait(false);
        }
        ushort version = slots.Versions[slot];
        byte[]? current = cache.Get(slot, kind, version) ?? await editor.ReadFreshAsync(link, slot, kind, version, stop).ConfigureAwait(false);
        if (current is null)
        {
            return PadReply.NoReply;
        }
        PadReply? refused = await SendAsync(link, request.Stamp, slot, kind, current, request.Data!, stop).ConfigureAwait(false);
        return refused ?? new PadReply(ResultKind.Ok, new PadData(Version: version, Slots: slots));
    }

    // A backup written back to its slot with the full path: fresh read, backup of what it replaces, write, save at
    // once, then a read-back that must match.
    public async Task<PadReply> RestoreAsync(IPadLink link, Request request, PadEditor editor, CancellationToken stop)
    {
        int slot = request.Slot!.Value;
        BlockKind kind = request.Block!.Value;
        string? name = BlockBackups.FileName(request.Stamp!, kind, slot);
        if (name is null || backups.Read(name) is not { } desired || desired.Length != Blocks.Layout(kind).Length)
        {
            return new PadReply(ResultKind.BadRequest);
        }
        await FlushAsync(link, editor, stop).ConfigureAwait(false);
        SlotVersions? slots = await editor.VersionsAsync(link, stop).ConfigureAwait(false);
        if (slots is null)
        {
            return PadReply.NoReply;
        }
        if (slots.ActiveSlot != slot)
        {
            return new PadReply(ResultKind.NotActive, new PadData(Slots: slots));
        }
        byte[]? current = await editor.ReadFreshAsync(link, slot, kind, slots.Versions[slot], stop).ConfigureAwait(false);
        if (current is null)
        {
            return PadReply.NoReply;
        }
        PadReply? refused = await SendAsync(link, null, slot, kind, current, desired, stop).ConfigureAwait(false);
        if (refused is not null)
        {
            return refused;
        }
        return await SaveAndCheckAsync(link, editor, slot, kind, desired, stop).ConfigureAwait(false);
    }

    public async Task SaveDueAsync(IPadLink link, PadEditor editor, CancellationToken stop)
    {
        if (cache.Due(clock()) is { } due)
        {
            _ = await SaveAsync(link, editor, due.Slot, due.Kind, stop).ConfigureAwait(false);
        }
    }

    // Every pending save, now: before a slot switch, a restore and the service's stop.
    public async Task FlushAsync(IPadLink link, PadEditor editor, CancellationToken stop)
    {
        while (cache.Due(long.MaxValue) is { } due)
        {
            _ = await SaveAsync(link, editor, due.Slot, due.Kind, stop).ConfigureAwait(false);
        }
    }

    // The channel closed: pending saves never went out, so their slots are read again next session.
    public void EndSession()
    {
        torn.Clear();
        cache.EndSession();
    }

    // Null when the write went through; otherwise the reply that says why not. A torn write leaves the slot unsaved.
    private async Task<PadReply?> SendAsync(IPadLink link, string? stamp, int slot, BlockKind kind, byte[] current, byte[] desired, CancellationToken stop)
    {
        IReadOnlyList<byte[]> commands;
        try
        {
            commands = BlockWrites.Changes(Blocks.Layout(kind), slot, current, desired);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            log.Write($"{kind} write to slot {slot} refused: {ex.Message}");
            return new PadReply(ResultKind.BadRequest);
        }
        if (commands.Count == 0)
        {
            // A torn write whose last acknowledgement was lost: the block is whole after all.
            _ = torn.Remove((slot, kind));
            return null;
        }
        if (!BackUp(stamp, slot, kind, current))
        {
            return new PadReply(ResultKind.BackupFailed);
        }
        foreach (byte[] frame in commands)
        {
            if (await link.RequestAsync(frame, AckTimeoutMs, stop).ConfigureAwait(false) is null)
            {
                log.Write($"{kind} write to slot {slot} torn: no acknowledgement of 0x{frame[Frame.CommandIndex]:X2}");
                // Only this block is unknown; the slot's other pending writes keep their saves.
                cache.Unsaved(slot, kind);
                _ = torn.Add((slot, kind));
                return PadReply.NoReply;
            }
        }
        cache.Wrote(slot, kind, desired, clock());
        _ = torn.Remove((slot, kind));
        return null;
    }

    // A block that failed its backup leaves the cache, so the next write reads it again and retries the backup.
    private bool BackUp(string? stamp, int slot, BlockKind kind, byte[] current)
    {
        if (!cache.TakeBackup(slot, kind))
        {
            return true;
        }
        string? name = BlockBackups.NewBackup(stamp, now(), kind, slot, backups.Exists);
        if (name is null || backups.Write(name, current))
        {
            return true;
        }
        cache.Drop(slot, kind);
        return false;
    }

    private static async Task<PadReply> StaleAsync(IPadLink link, PadEditor editor, int slot, BlockKind kind, SlotVersions slots, CancellationToken stop)
    {
        ushort version = slots.Versions[slot];
        byte[]? fresh = await editor.ReadFreshAsync(link, slot, kind, version, stop).ConfigureAwait(false);
        return fresh is null ? PadReply.NoReply : new PadReply(ResultKind.Stale, new PadData(fresh, version, slots));
    }

    private async Task<PadReply> SaveAndCheckAsync(IPadLink link, PadEditor editor, int slot, BlockKind kind, byte[] desired, CancellationToken stop)
    {
        if (!await SaveAsync(link, editor, slot, kind, stop).ConfigureAwait(false))
        {
            return new PadReply(ResultKind.Mismatch);
        }
        SlotVersions? slots = editor.Slots;
        ushort version = slots!.Versions[slot];
        byte[]? readBack = await editor.ReadFreshAsync(link, slot, kind, version, stop).ConfigureAwait(false);
        if (readBack is null)
        {
            return PadReply.NoReply;
        }
        bool same = BlockWrites.Matches(Blocks.Layout(kind), desired, readBack);
        log.Write($"{kind} of slot {slot} restored: read-back {(same ? "matches" : "DIFFERS")}");
        return new PadReply(same ? ResultKind.Ok : ResultKind.Mismatch, new PadData(readBack, version, slots));
    }

    // A6 stores the active slot under a new version; the version 0xA1 reports afterwards keys the cache.
    private async Task<bool> SaveAsync(IPadLink link, PadEditor editor, int slot, BlockKind kind, CancellationToken stop)
    {
        if (torn.Any(t => t.Slot == slot))
        {
            // Switching the pad off reverts the RAM to the last save, which is whole; the slot is read again next session.
            cache.Unsaved(slot);
            log.Write($"{kind} of slot {slot} not saved: a torn write in the slot is not repaired");
            return false;
        }
        SlotVersions? before = await editor.VersionsAsync(link, stop).ConfigureAwait(false);
        if (before is null)
        {
            cache.Unsaved(slot, kind);
            log.Write($"{kind} of slot {slot} not saved: no 0xA1 reply");
            return false;
        }
        SaveCheck check = cache.BeforeSave(slot, kind, before);
        if (check != SaveCheck.Send)
        {
            log.Write($"{kind} of slot {slot} not saved: {check}");
            return check == SaveCheck.Nothing;
        }
        ushort old = before.Versions[slot];
        if (await link.RequestAsync(BlockWrites.SaveNewVersion(old, random), SaveTimeoutMs, stop).ConfigureAwait(false) is null)
        {
            cache.Unsaved(slot, kind);
            log.Write($"{kind} of slot {slot} not saved: no reply to 0xA6");
            return false;
        }
        SlotVersions? after = await editor.VersionsAsync(link, stop).ConfigureAwait(false);
        ushort? next = after?.Versions[slot];
        if (next is null)
        {
            // Whether the save took is unknown: the slot is read again next session.
            cache.Unsaved(slot);
        }
        bool saved = next is { } v && cache.Saved(slot, kind, old, v);
        log.Write($"{kind} of slot {slot} {(saved ? "saved" : "NOT saved")}: version {old:X4} -> {next?.ToString("X4", System.Globalization.CultureInfo.InvariantCulture) ?? "?"}");
        return saved;
    }
}
