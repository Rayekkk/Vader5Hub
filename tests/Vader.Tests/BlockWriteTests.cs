using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class BlockWriteTests
{
    private static byte[] LoggedProfile()
    {
        return Blocks.Assemble(Blocks.Profile, Fixture("config-read-profile0.txt"), 0);
    }

    [Fact]
    public void A_profile_write_sends_only_changed_chunks_as_Space_Station_logged()
    {
        var current = LoggedProfile();
        var desired = (byte[])current.Clone();
        Assert.Empty(BlockWrites.Changes(Blocks.Profile, 0, current, desired));

        // Right motor strength, chunk 7 (140..159); Space Station's logged start frame.
        desired[153] = 0x33;
        var commands = BlockWrites.Changes(Blocks.Profile, 0, current, desired);
        Assert.Equal(2, commands.Count);
        Assert.Equal("5AA5A40600070114C6", HexOf(commands[0].AsSpan(0, 9)));
        Assert.Equal("5AA5A51700", HexOf(commands[1].AsSpan(0, 5)));
        Assert.Equal(HexOf(desired.AsSpan(140, 20)), HexOf(commands[1].AsSpan(5, 20)));
    }

    [Fact]
    public void Consecutive_changed_chunks_go_as_one_run_with_pack_indexes()
    {
        var current = LoggedProfile();
        var desired = (byte[])current.Clone();
        desired[153] ^= 1;
        desired[770] ^= 1;
        desired[785] ^= 1;

        var commands = BlockWrites.Changes(Blocks.Profile, 2, current, desired);

        Assert.Equal(5, commands.Count);
        Assert.Equal("A40602070114", HexOf(commands[0].AsSpan(2, 6)));
        Assert.Equal("A40602260214", HexOf(commands[2].AsSpan(2, 6)));
        Assert.Equal(0, commands[3][4]);
        Assert.Equal(1, commands[4][4]);
    }

    [Fact]
    public void Wrong_slot_size_format_or_a_macro_blob_macroblob_did_not_build_are_refused()
    {
        var current = LoggedProfile();
        var other = (byte[])current.Clone();
        other[0] ^= 1;
        Assert.Throws<ArgumentOutOfRangeException>(() => BlockWrites.Changes(Blocks.Profile, 4, current, current));
        Assert.Throws<ArgumentException>(() => BlockWrites.Changes(Blocks.Profile, 0, current, other));
        Assert.Throws<ArgumentException>(() => BlockWrites.Changes(Blocks.Profile, 0, current, current.AsSpan(1)));
        var macros = new byte[Blocks.Macros.Length];
        Assert.Throws<ArgumentException>(() => BlockWrites.Changes(Blocks.Macros, 0, macros, macros));
    }

    [Fact]
    public void Lights_use_their_own_commands()
    {
        var current = Blocks.Assemble(Blocks.Lights, Fixture("rgb-read-profile0.txt"), 0);
        var desired = (byte[])current.Clone();
        desired[300] ^= 1;

        var commands = BlockWrites.Changes(Blocks.Lights, 0, current, desired);

        Assert.Equal("A80600" + "0F0114", HexOf(commands[0].AsSpan(2, 6)));
        Assert.Equal(Commands.WriteLightsPack, commands[1][2]);
    }

    [Fact]
    public void Saves_switch_and_version()
    {
        var save = BlockWrites.SaveNewVersion(0x1234, new Random(1));
        Assert.Equal(Commands.SaveNewVersion, save[2]);
        Assert.Equal(4, save[3]);
        Assert.NotEqual(0x1234, save[4] | save[5] << 8);
        Assert.Equal("5AA5AA043412F4", HexOf(BlockWrites.SaveSameVersion(0x1234).AsSpan(0, 7)));
        Assert.Equal("5AA5A20300A5", HexOf(BlockWrites.Switch(0).AsSpan(0, 6)));
        Assert.Throws<ArgumentOutOfRangeException>(() => BlockWrites.Switch(4));
    }

    [Fact]
    public void The_title_reads_and_writes_ten_UTF16_units()
    {
        var profile = LoggedProfile();
        Assert.Equal("配置1", ProfileTitle.Read(profile));
        Assert.Equal(0xFFFF, BlockWrites.DataVersion(profile));
        var before = (byte[])profile.Clone();

        ProfileTitle.Write(profile, "Vader");
        Assert.Equal("Vader", ProfileTitle.Read(profile));
        // Chunks 38 and 39 only.
        var changed = Enumerable.Range(0, profile.Length).Where(i => profile[i] != before[i]).ToList();
        Assert.All(changed, i => Assert.InRange(i, 760, 799));

        ProfileTitle.Write(profile, "ABCDEFGHIJKL");
        Assert.Equal("ABCDEFGHIJ", ProfileTitle.Read(profile));
        ProfileTitle.Write(profile, "ABCDEFGHI😀");
        Assert.Equal("ABCDEFGHI", ProfileTitle.Read(profile));
        // Flydigi's own name of the slot and an empty one are not the user's; the window and the tray show "Profile N".
        Assert.True(ProfileTitle.IsDefault("配置1", 0));
        Assert.True(ProfileTitle.IsDefault("", 3));
        Assert.False(ProfileTitle.IsDefault("配置1", 1));
        Assert.False(ProfileTitle.IsDefault("FPS", 1));
    }

    [Fact]
    public void The_read_back_check_ignores_only_a_profiles_data_version()
    {
        var a = LoggedProfile();
        var b = (byte[])a.Clone();
        b[225] = 0x12;
        b[226] = 0x34;
        Assert.Equal(0x3412, BlockWrites.DataVersion(b));
        Assert.True(BlockWrites.Matches(Blocks.Profile, a, b));
        b[300] ^= 1;
        Assert.False(BlockWrites.Matches(Blocks.Profile, a, b));
        Assert.False(BlockWrites.Matches(Blocks.Profile, a, a.AsSpan(1)));
    }
}
