using Vader.Core.Blocks;
using Vader.Protocol;

namespace Vader.Tests;

public class BlockBackupTests
{
    [Fact]
    public void Backups_are_grouped_by_time_newest_first_with_their_light_and_macro_files()
    {
        string dir = Path.Combine("C:", "s");
        var found = BlockBackups.Find([
            Path.Combine(dir, "2026-12-01_09-15-00-profile2.bin"),
            Path.Combine(dir, "2026-12-01_09-15-00-lights2.bin"),
            Path.Combine(dir, "2026-12-01_09-15-00-macros2.bin"),
            Path.Combine(dir, "2026-12-01_09-20-00-lights1.bin"),
            Path.Combine(dir, "profile1.bin"),
            Path.Combine(dir, "2026-02-30_09-20-00-lights1.bin"),
            Path.Combine(dir, "2026-12-01_09-15-00-rgb2.bin"),
        ]);

        Assert.Equal(2, found.Count);
        Assert.Equal(new DateTime(2026, 12, 1, 9, 20, 0), found[0].Time);
        // A lights-only change is listed too.
        Assert.Null(found[0].Slots.Single().Profile);
        Assert.Equal(1, found[0].Slots[0].Slot);
        var slot = found[1].Slots.Single();
        Assert.Equal(2, slot.Slot);
        Assert.Equal("2026-12-01_09-15-00-lights2.bin", Path.GetFileName(slot.Lights));
        Assert.Equal("2026-12-01_09-15-00-macros2.bin", Path.GetFileName(slot.Macros));
    }

    [Fact]
    public void A_backup_is_named_by_the_apps_time_only_when_it_is_well_formed()
    {
        var now = new DateTime(2026, 12, 2, 8, 0, 5);
        Assert.Equal("2026-12-01_09-15-00", BlockBackups.Stamp("2026-12-01_09-15-00", now));
        foreach (string? bad in new[] { null, "", "..\\x", "2026-12-01_09-15-00 ", "2026-13-01_09-15-00", "2026-12-01_9-15-00", "2026-12-01_09-15-00\\..\\a" })
        {
            Assert.Equal("2026-12-02_08-00-05", BlockBackups.Stamp(bad, now));
        }
    }

    [Fact]
    public void A_block_is_backed_up_once_per_slot_kind_and_stamp()
    {
        var now = new DateTime(2026, 12, 2, 10, 0, 0);
        var files = new HashSet<string>();
        string? first = BlockBackups.NewBackup("2026-12-02_09-00-00", now, BlockKind.Profile, 1, files.Contains);
        Assert.Equal("2026-12-02_09-00-00-profile1.bin", first);
        files.Add(first!);
        Assert.Null(BlockBackups.NewBackup("2026-12-02_09-00-00", now.AddMinutes(5), BlockKind.Profile, 1, files.Contains));
        Assert.Equal("2026-12-02_09-00-00-lights1.bin", BlockBackups.NewBackup("2026-12-02_09-00-00", now, BlockKind.Lights, 1, files.Contains));
        Assert.Equal("2026-12-02_09-00-00-profile2.bin", BlockBackups.NewBackup("2026-12-02_09-00-00", now, BlockKind.Profile, 2, files.Contains));
        Assert.Equal("2026-12-02_10-00-00-profile1.bin", BlockBackups.NewBackup("bad", now, BlockKind.Profile, 1, files.Contains));
    }
}
