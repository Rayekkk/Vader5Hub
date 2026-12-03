using Vader.Core;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Service;

// Serves the clients' pad requests on the session's open channel, one at a time from the session loop: block reads
// through the cache, live writes, slot switches and the hardware settings. Saves are LiveWrites' job.
internal sealed class PadEditor(LiveWrites writes, IBackupStore backups, ILog log)
{
    // Space Station's 500 ms per try; one try here, the client decides about retrying.
    public const int ReplyTimeoutMs = 500;
    // Measured on a real pad: 42 or 16 packets well within 3 s, 83 macro packets within 5 s.
    private const int BlockReadTimeoutMs = 3000;
    private const int MacroReadTimeoutMs = 5000;

    private BlockCache Cache => writes.Cache;

    // The slots as the last 0xA1 reply on this channel showed them.
    public SlotVersions? Slots { get; private set; }

    public void EndSession()
    {
        Slots = null;
    }

    public async Task<PadReply> HandleAsync(IPadLink link, Request request, ushort? firmware, CancellationToken stop)
    {
        return request.Kind switch
        {
            RequestKind.ReadSlots => await ReadSlotsAsync(link, stop).ConfigureAwait(false),
            RequestKind.ReadBlock when !Editable(firmware) => new PadReply(ResultKind.UnsupportedFirmware),
            RequestKind.ReadBlock => await ReadBlockAsync(link, request.Slot!.Value, request.Block!.Value, stop).ConfigureAwait(false),
            RequestKind.WriteBlock when !Editable(firmware) => new PadReply(ResultKind.UnsupportedFirmware),
            RequestKind.WriteBlock => await writes.WriteAsync(link, request, this, stop).ConfigureAwait(false),
            RequestKind.SwitchSlot => await SwitchAsync(link, request.Slot!.Value, stop).ConfigureAwait(false),
            RequestKind.ReadHardware when !Editable(firmware) => new PadReply(ResultKind.UnsupportedFirmware),
            RequestKind.ReadHardware => await ReadHardwareAsync(link, stop).ConfigureAwait(false),
            RequestKind.ChangeHardware when !Editable(firmware) => new PadReply(ResultKind.UnsupportedFirmware),
            RequestKind.ChangeHardware => await ChangeHardwareAsync(link, request.Setting!.Value, request.Value!.Value, stop).ConfigureAwait(false),
            RequestKind.ListBackups => new PadReply(ResultKind.Ok, new PadData(Backups: BlockBackups.Find(backups.List()))),
            RequestKind.RestoreBackup when !Editable(firmware) => new PadReply(ResultKind.UnsupportedFirmware),
            RequestKind.RestoreBackup => await writes.RestoreAsync(link, request, this, stop).ConfigureAwait(false),
            _ => new PadReply(ResultKind.BadRequest),
        };
    }

    // Firmware 7.2.x gives the block commands other meanings (0xA7 01 xx saves to flash there), so
    // outside 7.1.4.1–7.1.x nothing but 0xA1 and 0xA2, which kept theirs, is sent for the stored data.
    public static bool Editable(ushort? firmware)
    {
        return firmware is >= EditLimits.MinimumFirmware and < EditLimits.FirstUnmappedFirmware;
    }

    public async Task<SlotVersions?> VersionsAsync(IPadLink link, CancellationToken stop)
    {
        byte[]? reply = await link.RequestAsync(Commands.Versions(), ReplyTimeoutMs, stop).ConfigureAwait(false);
        if (reply is null)
        {
            return null;
        }
        try
        {
            Slots = SlotVersions.Parse(reply);
            return Slots;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // A block read from the pad, bypassing the cache, and cached under the slot's version. Null when it did not arrive.
    public async Task<byte[]?> ReadFreshAsync(IPadLink link, int slot, BlockKind kind, ushort version, CancellationToken stop)
    {
        BlockLayout layout = Blocks.Layout(kind);
        int timeout = kind == BlockKind.Macros ? MacroReadTimeoutMs : BlockReadTimeoutMs;
        byte[][]? packets = await link.RequestPacketsAsync(Blocks.ReadRequest(layout, slot), timeout, stop).ConfigureAwait(false);
        if (packets is null)
        {
            return null;
        }
        try
        {
            byte[] bytes = Blocks.Assemble(layout, packets, slot);
            Cache.Put(slot, kind, version, bytes);
            return bytes;
        }
        catch (InvalidDataException ex)
        {
            log.Write($"{kind} of slot {slot} not assembled: {ex.Message}");
            return null;
        }
    }

    private async Task<PadReply> ReadSlotsAsync(IPadLink link, CancellationToken stop)
    {
        SlotVersions? slots = await VersionsAsync(link, stop).ConfigureAwait(false);
        return slots is null ? PadReply.NoReply : new PadReply(ResultKind.Ok, new PadData(Slots: slots));
    }

    private async Task<PadReply> ReadBlockAsync(IPadLink link, int slot, BlockKind kind, CancellationToken stop)
    {
        SlotVersions? slots = await VersionsAsync(link, stop).ConfigureAwait(false);
        if (slots is null)
        {
            return PadReply.NoReply;
        }
        // Reading a slot's lights makes it the active slot.
        if (kind == BlockKind.Lights && slots.ActiveSlot != slot)
        {
            return new PadReply(ResultKind.NotActive, new PadData(Slots: slots));
        }
        ushort version = slots.Versions[slot];
        byte[]? bytes = Cache.Get(slot, kind, version);
        if (bytes is null)
        {
            // Reading another slot's profile makes that slot active. Pending saves belong to the active
            // slot, so they go first, and the pad is switched back after the read.
            int? active = slots.ActiveSlot != slot ? slots.ActiveSlot : null;
            if (active is not null)
            {
                await writes.FlushAsync(link, this, stop).ConfigureAwait(false);
            }
            bytes = await ReadFreshAsync(link, slot, kind, version, stop).ConfigureAwait(false);
            if (active is { } back)
            {
                await SwitchBackAsync(link, back, slot, stop).ConfigureAwait(false);
            }
        }
        return bytes is null ? PadReply.NoReply : new PadReply(ResultKind.Ok, new PadData(bytes, version, slots));
    }

    private async Task SwitchBackAsync(IPadLink link, int active, int read, CancellationToken stop)
    {
        SlotVersions? after = await VersionsAsync(link, stop).ConfigureAwait(false);
        if (after is null || after.ActiveSlot == active)
        {
            return;
        }
        bool back = await link.RequestAsync(BlockWrites.Switch(active), ReplyTimeoutMs, stop).ConfigureAwait(false) is not null;
        _ = await VersionsAsync(link, stop).ConfigureAwait(false);
        log.Write(back ? $"reading slot {read} made it active; switched back to slot {active}" : $"reading slot {read} made it active; switching back to slot {active} got no reply");
    }

    // Pending saves go out first: they belong to the slot being left (a save stores the active slot).
    private async Task<PadReply> SwitchAsync(IPadLink link, int slot, CancellationToken stop)
    {
        await writes.FlushAsync(link, this, stop).ConfigureAwait(false);
        if (await link.RequestAsync(BlockWrites.Switch(slot), ReplyTimeoutMs, stop).ConfigureAwait(false) is null)
        {
            return PadReply.NoReply;
        }
        SlotVersions? slots = await VersionsAsync(link, stop).ConfigureAwait(false);
        if (slots is null)
        {
            return PadReply.NoReply;
        }
        log.Write($"switched to slot {slot}, pad reports {slots.ActiveRaw}");
        return new PadReply(slots.ActiveSlot == slot ? ResultKind.Ok : ResultKind.Mismatch, new PadData(Slots: slots));
    }

    private static async Task<PadReply> ReadHardwareAsync(IPadLink link, CancellationToken stop)
    {
        HardwareSettings? hardware = await HardwareAsync(link, stop).ConfigureAwait(false);
        return hardware is null ? PadReply.NoReply : new PadReply(ResultKind.Ok, new PadData(Hardware: hardware));
    }

    // One setter, then 0x03 shows whether the pad took it.
    private async Task<PadReply> ChangeHardwareAsync(IPadLink link, HardwareSetting setting, int value, CancellationToken stop)
    {
        if (HardwareSettings.Request(setting, value) is not { } frame)
        {
            return new PadReply(ResultKind.BadRequest);
        }
        if (await link.RequestAsync(frame, ReplyTimeoutMs, stop).ConfigureAwait(false) is null)
        {
            return PadReply.NoReply;
        }
        HardwareSettings? after = await HardwareAsync(link, stop).ConfigureAwait(false);
        if (after is null)
        {
            return PadReply.NoReply;
        }
        bool took = after.Value(setting) == value;
        log.Write($"hardware {setting} = {value}: {(took ? "applied" : "not shown by the pad")}");
        return new PadReply(took ? ResultKind.Ok : ResultKind.Mismatch, new PadData(Hardware: after));
    }

    private static async Task<HardwareSettings?> HardwareAsync(IPadLink link, CancellationToken stop)
    {
        byte[]? reply = await link.RequestAsync(HardwareSettings.Read(), ReplyTimeoutMs, stop).ConfigureAwait(false);
        if (reply is null)
        {
            return null;
        }
        try
        {
            return HardwareSettings.Parse(reply);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
