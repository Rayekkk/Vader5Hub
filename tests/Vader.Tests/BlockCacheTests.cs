using Vader.Core.Blocks;
using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class BlockCacheTests
{
    private const BlockKind Profile = BlockKind.Profile;
    private const BlockKind Lights = BlockKind.Lights;
    private const BlockKind Macros = BlockKind.Macros;

    private static byte[] LoggedProfile()
    {
        return Blocks.Assemble(Blocks.Profile, Fixture("config-read-profile0.txt"), 0);
    }

    private static SlotVersions A1(int active, int slot, ushort version)
    {
        var versions = new ushort[SlotVersions.SlotCount];
        versions[slot] = version;
        return new SlotVersions((byte)active, versions);
    }

    [Fact]
    public void A_live_write_sends_only_what_differs_from_the_cached_block_including_earlier_writes()
    {
        var cache = new BlockCache();
        var profile = LoggedProfile();
        cache.Put(0, Profile, 0x358F, profile);
        var desired = (byte[])profile.Clone();
        desired[150] ^= 1;
        Assert.Equal(2, BlockWrites.Changes(Blocks.Profile, 0, cache.Get(0, Profile, 0x358F), desired).Count);
        cache.Wrote(0, Profile, desired, 1000);

        var next = (byte[])desired.Clone();
        next[151] ^= 1;
        var second = BlockWrites.Changes(Blocks.Profile, 0, cache.Get(0, Profile, 0x358F), next);
        Assert.Equal(2, second.Count);
        // The first change is not undone.
        Assert.Equal(desired[150], second[1][5 + 150 - 140]);
        Assert.Empty(BlockWrites.Changes(Blocks.Profile, 0, cache.Get(0, Profile, 0x358F), desired));
        Assert.Null(cache.Get(0, Profile, 0x1111));
    }

    [Fact]
    public void A_burst_of_live_writes_gives_one_save_per_block_250_ms_after_its_last_write()
    {
        var cache = new BlockCache();
        cache.Put(0, Profile, 5, LoggedProfile());
        cache.Put(0, Lights, 5, new byte[320]);
        Assert.Null(cache.DueAt());
        Assert.Null(cache.Due(99_000));
        foreach (long t in new long[] { 1000, 1100, 1200 })
        {
            cache.Wrote(0, Profile, LoggedProfile(), t);
        }
        cache.Wrote(0, Lights, new byte[320], 1050);

        Assert.Equal(1300L, cache.DueAt());
        Assert.Null(cache.Due(1299));
        Assert.Equal((0, Lights), cache.Due(1300));
        Assert.True(cache.Saved(0, Lights, 5, 6));
        Assert.Null(cache.Due(1449));
        Assert.Equal((0, Profile), cache.Due(1450));
        // The profile follows the new version and is still pending.
        Assert.NotNull(cache.Get(0, Profile, 6));
        Assert.True(cache.Pending(0, Profile));
        Assert.False(cache.Pending(0, Lights));
        Assert.True(cache.Saved(0, Profile, 6, 7));
        Assert.Null(cache.Due(long.MaxValue));
        cache.Wrote(0, Lights, new byte[320], 2000);
        Assert.Equal((0, Lights), cache.Due(long.MaxValue));
    }

    [Fact]
    public void A_write_is_refused_for_another_slot_and_reported_as_changed_elsewhere_when_the_version_moved()
    {
        var cache = new BlockCache();
        Assert.Equal(WriteCheck.ChangedElsewhere, cache.Check(1, Lights, A1(1, 1, 0x1234)));
        cache.Put(1, Lights, 0x1234, new byte[320]);
        Assert.Equal(WriteCheck.Write, cache.Check(1, Lights, A1(1, 1, 0x1234)));
        Assert.Equal(WriteCheck.NotActive, cache.Check(1, Lights, A1(0, 1, 0x1234)));
        // 5 is not folded into slot 1.
        Assert.Equal(WriteCheck.NotActive, cache.Check(1, Lights, A1(5, 1, 0x1234)));
        Assert.Equal(WriteCheck.ChangedElsewhere, cache.Check(1, Lights, A1(1, 1, 0x4321)));
        Assert.Equal(WriteCheck.ChangedElsewhere, cache.Check(1, Profile, A1(1, 1, 0x1234)));
    }

    [Fact]
    public void A_slot_switch_before_the_save_drops_the_slot_and_a_version_that_stays_drops_the_block()
    {
        var cache = new BlockCache();
        cache.Put(2, Profile, 9, LoggedProfile());
        cache.Put(2, Lights, 9, new byte[320]);
        cache.Put(0, Lights, 3, new byte[320]);
        Assert.Equal(SaveCheck.Nothing, cache.BeforeSave(2, Profile, A1(2, 2, 9)));
        cache.Wrote(2, Profile, LoggedProfile(), 100);
        Assert.Equal(SaveCheck.SlotChanged, cache.BeforeSave(2, Profile, A1(0, 2, 9)));
        Assert.Null(cache.Get(2, Profile, 9));
        Assert.Null(cache.Get(2, Lights, 9));
        Assert.NotNull(cache.Get(0, Lights, 3));
        Assert.Null(cache.Due(long.MaxValue));

        cache.Put(2, Profile, 9, LoggedProfile());
        cache.Wrote(2, Profile, LoggedProfile(), 100);
        Assert.Equal(SaveCheck.ChangedElsewhere, cache.BeforeSave(2, Profile, A1(2, 2, 10)));
        Assert.Null(cache.Get(2, Profile, 9));

        cache.Put(2, Profile, 9, LoggedProfile());
        cache.Wrote(2, Profile, LoggedProfile(), 100);
        Assert.Equal(SaveCheck.Send, cache.BeforeSave(2, Profile, A1(2, 2, 9)));
        Assert.False(cache.Saved(2, Profile, 9, 9));
        Assert.Null(cache.Get(2, Profile, 9));
    }

    [Fact]
    public void A_session_ending_with_a_save_pending_drops_that_slot_only()
    {
        var cache = new BlockCache();
        cache.Put(0, Profile, 1, LoggedProfile());
        cache.Put(0, Lights, 1, new byte[320]);
        cache.Put(3, Macros, 2, new byte[1620]);
        cache.Wrote(0, Lights, new byte[320], 500);

        cache.EndSession();

        Assert.Null(cache.Get(0, Lights, 1));
        Assert.Null(cache.Get(0, Profile, 1));
        Assert.NotNull(cache.Get(3, Macros, 2));
    }

    [Fact]
    public void An_unsaved_slot_is_read_again_next_session_even_after_a_read_of_its_RAM()
    {
        var cache = new BlockCache();
        cache.Put(1, Profile, 7, LoggedProfile());
        cache.Put(1, Lights, 7, new byte[320]);
        cache.Put(2, Lights, 4, new byte[320]);
        cache.Wrote(1, Profile, LoggedProfile(), 100);
        cache.Unsaved(1, Profile);
        Assert.True(cache.IsUnsaved(1));
        Assert.Null(cache.Get(1, Profile, 7));
        Assert.NotNull(cache.Get(1, Lights, 7));
        cache.Put(1, Profile, 7, LoggedProfile());
        Assert.NotNull(cache.Get(1, Profile, 7));

        cache.EndSession();
        Assert.Null(cache.Get(1, Profile, 7));
        Assert.Null(cache.Get(1, Lights, 7));
        Assert.NotNull(cache.Get(2, Lights, 4));
        Assert.False(cache.IsUnsaved(1));

        // A confirmed save clears the mark.
        cache.Put(1, Profile, 7, LoggedProfile());
        cache.Unsaved(1, Lights);
        cache.Rekey(1, 7, 8);
        cache.EndSession();
        Assert.NotNull(cache.Get(1, Profile, 8));
    }

    [Fact]
    public void A_torn_write_drops_the_slots_pending_saves()
    {
        var cache = new BlockCache();
        cache.Put(0, Profile, 3, LoggedProfile());
        cache.Put(0, Lights, 3, new byte[320]);
        cache.Wrote(0, Lights, new byte[320], 100);

        cache.Unsaved(0);

        Assert.Null(cache.Due(long.MaxValue));
        Assert.Null(cache.Get(0, Profile, 3));
        Assert.False(cache.Pending(0, Lights));
    }

    [Fact]
    public void A_block_is_backed_up_before_the_first_write_after_a_fresh_read_only()
    {
        var cache = new BlockCache();
        Assert.True(cache.TakeBackup(0, Profile));
        cache.Put(0, Profile, 5, LoggedProfile());
        Assert.True(cache.TakeBackup(0, Profile));
        cache.Wrote(0, Profile, LoggedProfile(), 100);
        Assert.False(cache.TakeBackup(0, Profile));
        cache.Rekey(0, 5, 6);
        Assert.False(cache.TakeBackup(0, Profile));
        cache.Put(0, Profile, 9, LoggedProfile());
        Assert.True(cache.TakeBackup(0, Profile));
        cache.Put(0, Macros, 9, new byte[1620], backedUp: true);
        Assert.False(cache.TakeBackup(0, Macros));
    }
}
