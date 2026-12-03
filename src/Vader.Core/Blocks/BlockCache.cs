using Vader.Protocol;

namespace Vader.Core.Blocks;

public enum WriteCheck
{
    Write,
    // Only the active slot is written; an A1 value outside 0..3 counts as no active slot.
    NotActive,
    ChangedElsewhere,
}

public enum SaveCheck
{
    Send,
    Nothing,
    SlotChanged,
    ChangedElsewhere,
}

// The service's copy of the blocks it read or wrote, per slot, keyed by the slot version 0xA1 reports:
// while the version stays, the copy is what the slot holds, so a read costs one 0xA1 and a live write sends only the
// chunks that differ. A live write leaves its save pending until SaveDelayMs after the block's last write.
// Times are the caller's monotonic milliseconds. Not thread-safe.
public sealed class BlockCache
{
    // One save per burst of live writes; the pad takes it within 0.8 s of the last change.
    public const int SaveDelayMs = 250;

    private readonly Dictionary<(int Slot, BlockKind Kind), CachedBlock> entries = [];
    // Slots whose RAM may differ from flash under the same version (a save dropped, a write torn): a read caches the
    // RAM, which switching the pad off reverts, so the next session reads them again. Cleared by a confirmed save.
    private readonly HashSet<int> unsaved = [];

    public byte[]? Get(int slot, BlockKind kind, ushort version)
    {
        return entries.TryGetValue((slot, kind), out var e) && e.Version == version ? e.Bytes : null;
    }

    // A block read from the pad, or written and saved by the full path (backedUp); any pending save of it is settled.
    public void Put(int slot, BlockKind kind, ushort version, byte[] bytes, bool backedUp = false)
    {
        entries[(slot, kind)] = new CachedBlock(bytes, version, backedUp);
    }

    // Before a write: true once per block read fresh (or not cached), so a block another writer changed is backed up
    // again.
    public bool TakeBackup(int slot, BlockKind kind)
    {
        if (!entries.TryGetValue((slot, kind), out var e))
        {
            return true;
        }
        bool first = !e.BackedUp;
        e.BackedUp = true;
        return first;
    }

    // Before a live write, from a fresh 0xA1 reply. A block not cached under the slot's current version was changed by
    // another writer or not read since the service started, so the app is told instead of its draft overwriting it.
    public WriteCheck Check(int slot, BlockKind kind, SlotVersions versions)
    {
        if (versions.ActiveSlot != slot)
        {
            return WriteCheck.NotActive;
        }
        return Get(slot, kind, versions.Versions[slot]) is null ? WriteCheck.ChangedElsewhere : WriteCheck.Write;
    }

    // The pad acknowledged every packet: the copy follows, and a new write restarts the save's wait.
    public void Wrote(int slot, BlockKind kind, byte[] bytes, long now)
    {
        var e = entries[(slot, kind)];
        e.Bytes = bytes;
        e.WrittenAt = now;
    }

    public bool Pending(int slot, BlockKind kind)
    {
        return entries.TryGetValue((slot, kind), out var e) && e.WrittenAt is not null;
    }

    // When the next save is due, or null when none is pending.
    public long? DueAt()
    {
        return entries.Values.Where(e => e.WrittenAt is not null).Select(e => e.WrittenAt + SaveDelayMs).Min();
    }

    // A block whose save is due at now (long.MaxValue flushes every pending one).
    public (int Slot, BlockKind Kind)? Due(long now)
    {
        foreach (var (key, e) in entries)
        {
            if (e.WrittenAt is { } at && now - at >= SaveDelayMs)
            {
                return key;
            }
        }
        return null;
    }

    // Just before a save, from a fresh 0xA1 reply. The pad switched slot: its live writes are not saved and the slot
    // is read again. Another writer saved the slot: the block is read again.
    public SaveCheck BeforeSave(int slot, BlockKind kind, SlotVersions versions)
    {
        if (!entries.TryGetValue((slot, kind), out var e) || e.WrittenAt is null)
        {
            return SaveCheck.Nothing;
        }
        if (versions.ActiveSlot != slot)
        {
            Unsaved(slot);
            return SaveCheck.SlotChanged;
        }
        if (versions.Versions[slot] != e.Version)
        {
            Unsaved(slot, kind);
            return SaveCheck.ChangedElsewhere;
        }
        return SaveCheck.Send;
    }

    // After an acknowledged save and the 0xA1 read that follows it: the version 0xA1 reports keys every block of the
    // slot cached under the old one. False when the version stayed.
    public bool Saved(int slot, BlockKind kind, ushort before, ushort after)
    {
        if (after == before)
        {
            Unsaved(slot, kind);
            return false;
        }
        Rekey(slot, before, after);
        if (entries.TryGetValue((slot, kind), out var e))
        {
            e.WrittenAt = null;
        }
        return true;
    }

    public void Rekey(int slot, ushort before, ushort after)
    {
        foreach (var ((s, _), e) in entries)
        {
            if (s == slot && e.Version == before)
            {
                e.Version = after;
            }
        }
        unsaved.Remove(slot);
    }

    // The slot's live writes were not saved (or only partly written): its block (null: every block) leaves the cache,
    // pending save included, and the slot is read again in the next session.
    public void Unsaved(int slot, BlockKind? kind = null)
    {
        unsaved.Add(slot);
        Drop(slot, kind);
    }

    public bool IsUnsaved(int slot)
    {
        return unsaved.Contains(slot);
    }

    public void Drop(int slot, BlockKind? kind = null)
    {
        foreach (var key in entries.Keys.Where(k => k.Slot == slot && (kind is null || k.Kind == kind)).ToList())
        {
            entries.Remove(key);
        }
    }

    // A slot with a save that never went out or was dropped: the pad comes back with its old flash data under the old
    // version, so none of the slot's copies (a read since may have cached the RAM) can be trusted.
    public void EndSession()
    {
        unsaved.UnionWith(entries.Where(e => e.Value.WrittenAt is not null).Select(e => e.Key.Slot));
        foreach (int slot in unsaved)
        {
            Drop(slot);
        }
        unsaved.Clear();
    }

    private sealed class CachedBlock(byte[] bytes, ushort version, bool backedUp)
    {
        public byte[] Bytes { get; set; } = bytes;
        public ushort Version { get; set; } = version;
        // Null: no save pending.
        public long? WrittenAt { get; set; }
        // The service backed these bytes up before its first write over them.
        public bool BackedUp { get; set; } = backedUp;
    }
}
