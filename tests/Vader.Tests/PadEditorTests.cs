using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;
using Vader.Service;

namespace Vader.Tests;

public sealed class PadEditorTests : IDisposable
{
    private const ushort Firmware = 0x7154;
    private readonly FakeBlockPad pad = new();
    private readonly MemoryBackups backups = new();
    private readonly ListLog log = new();
    private readonly LiveWrites writes;
    private readonly PadEditor editor;
    private long now = 1000;

    public PadEditorTests()
    {
        writes = new LiveWrites(new BlockCache(), backups, new Random(1), () => now, () => new DateTime(2026, 12, 2, 23, 0, 0).AddMilliseconds(now - 1000), log);
        editor = new PadEditor(writes, backups, log);
    }

    [Fact]
    public async Task A_block_read_is_cached_under_its_slot_version()
    {
        PadReply first = await HandleAsync(Read(2, BlockKind.Profile));
        pad.Sent.Clear();
        PadReply second = await HandleAsync(Read(2, BlockKind.Profile));

        Assert.Equal(ResultKind.Ok, second.Result);
        Assert.Equal(first.Data!.Bytes, second.Data!.Bytes);
        Assert.Equal((ushort)0x1002, second.Data.Version);
        Assert.Equal([Commands.ReadVersions], pad.Sent);
    }

    [Fact]
    public async Task Lights_of_a_slot_that_is_not_active_are_not_read()
    {
        PadReply reply = await HandleAsync(Read(3, BlockKind.Lights));

        // An A7 would make slot 3 active.
        Assert.Equal(ResultKind.NotActive, reply.Result);
        Assert.DoesNotContain(Commands.ReadLights, pad.Sent);
        Assert.Equal(1, pad.Active);
    }

    [Fact]
    public async Task Reading_another_slots_profile_saves_first_and_switches_the_pad_back()
    {
        byte[] desired = await ReadProfileAsync(1);
        desired[153] ^= 1;
        Assert.Equal(ResultKind.Ok, (await HandleAsync(Write(1, desired))).Result);
        pad.Sent.Clear();

        PadReply reply = await HandleAsync(Read(3, BlockKind.Profile));

        // The read made slot 3 active, as the window's name reads did after an install.
        Assert.Equal(ResultKind.Ok, reply.Result);
        Assert.Equal(1, pad.Active);
        int save = pad.Sent.IndexOf(Commands.SaveNewVersion);
        Assert.True(save >= 0 && save < pad.Sent.IndexOf(Commands.ReadProfile));
        Assert.True(pad.Sent.IndexOf(Commands.ReadProfile) < pad.Sent.IndexOf(Commands.SwitchSlot));
        Assert.Contains(log.Lines, l => l.Contains("switched back to slot 1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Nothing_but_the_slot_versions_is_read_from_a_pad_on_the_5_0_line()
    {
        // There 0xA7 01 xx saves to flash, so a lights read of slot 1 would be a write.
        foreach (BlockKind kind in Enum.GetValues<BlockKind>())
        {
            Assert.Equal(ResultKind.UnsupportedFirmware, (await editor.HandleAsync(pad, Read(1, kind), 0x7221, default)).Result);
        }
        Assert.Equal(ResultKind.UnsupportedFirmware, (await editor.HandleAsync(pad, new Request(IpcProtocol.Version, 0, RequestKind.ReadHardware), 0x7221, default)).Result);
        Assert.Equal(ResultKind.Ok, (await editor.HandleAsync(pad, new Request(IpcProtocol.Version, 0, RequestKind.ReadSlots), 0x7221, default)).Result);
        Assert.Equal([Commands.ReadVersions], pad.Sent);
    }

    [Fact]
    public async Task A_live_write_backs_up_sends_the_change_and_saves_250_ms_after_the_last_write()
    {
        byte[] desired = await ReadProfileAsync(1);
        desired[153] ^= 1;
        pad.Sent.Clear();

        Assert.Equal(ResultKind.Ok, (await HandleAsync(Write(1, desired))).Result);
        Assert.Equal([Commands.ReadVersions, Commands.WriteProfileStart, Commands.WriteProfilePack], pad.Sent);
        Assert.Equal(desired, pad.Block(1, BlockKind.Profile));
        Assert.Equal(["2026-12-02_23-00-00-profile1.bin"], backups.Files.Keys);

        desired[154] ^= 1;
        now += 100;
        Assert.Equal(ResultKind.Ok, (await HandleAsync(Write(1, desired))).Result);
        // One backup per session of writes.
        Assert.Single(backups.Files);
        await SaveAsync(now + 249);
        Assert.Equal((ushort)0x1001, pad.Version(1));
        await SaveAsync(now + 250);
        Assert.NotEqual((ushort)0x1001, pad.Version(1));
        Assert.Null(writes.DueAt);
    }

    [Fact]
    public async Task A_slot_another_program_saved_is_answered_stale_with_its_new_content()
    {
        byte[] desired = await ReadProfileAsync(1);
        byte[] theirs = (byte[])desired.Clone();
        theirs[300] ^= 1;
        pad.SaveElsewhere(1, theirs);
        desired[153] ^= 1;

        PadReply reply = await HandleAsync(Write(1, desired));

        Assert.Equal(ResultKind.Stale, reply.Result);
        Assert.Equal(theirs, reply.Data!.Bytes);
        Assert.Equal(theirs, pad.Block(1, BlockKind.Profile));
    }

    [Fact]
    public async Task A_torn_write_is_never_saved_and_the_same_block_sent_again_writes_the_rest()
    {
        byte[] desired = await ReadProfileAsync(1);
        desired[153] ^= 1;
        desired[500] ^= 1;
        pad.AcksLeft = 2;

        Assert.Equal(ResultKind.NoReply, (await HandleAsync(Write(1, desired))).Result);
        await SaveAsync(now + 1000);
        Assert.DoesNotContain(Commands.SaveNewVersion, pad.Sent);
        Assert.Contains(log.Lines, l => l.Contains("torn", StringComparison.Ordinal));
        Assert.NotEqual(desired, pad.Block(1, BlockKind.Profile));

        // The window sends the block again; the service compares it with the pad's RAM.
        pad.AcksLeft = null;
        Assert.Equal(ResultKind.Ok, (await HandleAsync(Write(1, desired))).Result);
        Assert.Equal(desired, pad.Block(1, BlockKind.Profile));
        await SaveAsync(now + 1000);
        Assert.Contains(Commands.SaveNewVersion, pad.Sent);
    }

    [Fact]
    public async Task Nothing_is_written_to_unmapped_firmware_or_without_a_backup()
    {
        byte[] desired = await ReadProfileAsync(1);
        desired[153] ^= 1;
        pad.Sent.Clear();
        Assert.Equal(ResultKind.UnsupportedFirmware, (await editor.HandleAsync(pad, Write(1, desired), 0x7221, default)).Result);
        Assert.Empty(pad.Sent);

        backups.Fails = true;
        Assert.Equal(ResultKind.BackupFailed, (await HandleAsync(Write(1, desired))).Result);
        Assert.DoesNotContain(Commands.WriteProfileStart, pad.Sent);
        backups.Fails = false;
        // The block is read again and backed up before the next try.
        Assert.Equal(ResultKind.Stale, (await HandleAsync(Write(1, desired))).Result);
        Assert.Equal(ResultKind.Ok, (await HandleAsync(Write(1, desired))).Result);
        Assert.Single(backups.Files);
    }

    [Fact]
    public async Task Switching_slot_saves_the_pending_write_first()
    {
        byte[] desired = await ReadProfileAsync(1);
        desired[153] ^= 1;
        Assert.Equal(ResultKind.Ok, (await HandleAsync(Write(1, desired))).Result);
        pad.Sent.Clear();

        PadReply reply = await HandleAsync(new Request(IpcProtocol.Version, 1, RequestKind.SwitchSlot, Slot: 2));

        Assert.Equal(ResultKind.Ok, reply.Result);
        Assert.Equal(2, reply.Data!.Slots!.ActiveSlot);
        int save = pad.Sent.IndexOf(Commands.SaveNewVersion);
        Assert.True(save >= 0 && save < pad.Sent.IndexOf(Commands.SwitchSlot));
        Assert.NotEqual((ushort)0x1001, pad.Version(1));
    }

    [Fact]
    public async Task A_hardware_change_is_checked_by_reading_it_back()
    {
        PadReply sleep = await HandleAsync(Hardware(HardwareSetting.Sleep, 60));
        Assert.Equal(ResultKind.Ok, sleep.Result);
        Assert.Equal(60, sleep.Data!.Hardware!.SleepMinutes);

        Assert.Equal(ResultKind.Ok, (await HandleAsync(Hardware(HardwareSetting.FastSwap, 1))).Result);
        // The fake ignores 0x15, so the read-back does not show it.
        Assert.Equal(ResultKind.Mismatch, (await HandleAsync(Hardware(HardwareSetting.StickPrecision, 3))).Result);
        Assert.Equal(ResultKind.BadRequest, (await HandleAsync(Hardware(HardwareSetting.Sleep, 7))).Result);
    }

    [Fact]
    public async Task A_backup_is_restored_saved_and_read_back()
    {
        byte[] original = await ReadProfileAsync(1);
        byte[] changed = (byte[])original.Clone();
        changed[153] ^= 1;
        Assert.Equal(ResultKind.Ok, (await HandleAsync(Write(1, changed))).Result);
        await SaveAsync(now + 1000);

        PadReply listed = await HandleAsync(new Request(IpcProtocol.Version, 1, RequestKind.ListBackups));
        string stamp = listed.Data!.Backups!.Single().Time.ToString(BlockBackups.TimeFormat, System.Globalization.CultureInfo.InvariantCulture);
        PadReply restored = await HandleAsync(new Request(IpcProtocol.Version, 1, RequestKind.RestoreBackup, Slot: 1, Block: BlockKind.Profile, Stamp: stamp));

        Assert.Equal(ResultKind.Ok, restored.Result);
        Assert.True(BlockWrites.Matches(Blocks.Profile, original, pad.Block(1, BlockKind.Profile)));
        // What the restore replaced is backed up too.
        Assert.Equal(2, backups.Files.Count);
    }

    public void Dispose()
    {
        pad.Dispose();
    }

    private Task<PadReply> HandleAsync(Request request)
    {
        return editor.HandleAsync(pad, request, Firmware, default);
    }

    private Task SaveAsync(long at)
    {
        now = at;
        return writes.SaveDueAsync(pad, editor, default);
    }

    private async Task<byte[]> ReadProfileAsync(int slot)
    {
        return (byte[])(await HandleAsync(Read(slot, BlockKind.Profile))).Data!.Bytes!.Clone();
    }

    private static Request Read(int slot, BlockKind kind)
    {
        return new Request(IpcProtocol.Version, 1, RequestKind.ReadBlock, Slot: slot, Block: kind);
    }

    private static Request Write(int slot, byte[] data)
    {
        return new Request(IpcProtocol.Version, 1, RequestKind.WriteBlock, Slot: slot, Block: BlockKind.Profile, Data: (byte[])data.Clone());
    }

    private static Request Hardware(HardwareSetting setting, int value)
    {
        return new Request(IpcProtocol.Version, 1, RequestKind.ChangeHardware, Setting: setting, Value: value);
    }
}
