using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class ProfileKeyTests
{
    [Fact]
    public void Button_mapping_reads_changes_and_restores_only_its_own_entry()
    {
        var original = LoggedProfile();
        var profile = new ProfileBlock((byte[])original.Clone());
        // Factory: every key sends itself.
        Assert.All(ProfileBlock.MappableKeys, key => Assert.Equal(key, profile.KeyTarget(key)));

        // M1 -> A.
        profile.SetKeyTarget(18, 4);
        Assert.Equal(4, profile.KeyTarget(18));
        Assert.Equal("040000", HexOf(profile.Bytes.AsSpan(13 + 3 * 18, 3)));
        Assert.All(Changed(original, profile.Bytes), i => Assert.InRange(i, 67, 69));
        profile.SetKeyTarget(18, 18);
        Assert.Equal("FF0000", HexOf(profile.Bytes.AsSpan(67, 3)));
        Assert.Throws<ArgumentOutOfRangeException>(() => profile.SetKeyTarget(27, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => profile.SetKeyTarget(4, 18));
        Assert.Throws<ArgumentOutOfRangeException>(() => profile.SetKeyTarget(25, 4));

        // A macro is kept, not edited.
        profile.Bytes[13 + 3 * 16] = 0x20;
        Assert.Null(profile.KeyTarget(16));
        Assert.True(profile.KeyIsMacro(16));
        Assert.Throws<InvalidOperationException>(() => profile.SetKeyTurbo(16, TurboMode.Toggle, 15));

        // Turbo set elsewhere; a frequency of 0 is a plain mapping.
        profile.Bytes[13 + 3 * 17] = 4;
        profile.Bytes[13 + 3 * 17 + 1] = 1;
        profile.Bytes[13 + 3 * 17 + 2] = 10;
        Assert.Equal(4, profile.KeyTarget(17));
        Assert.Equal((TurboMode.Hold, 10), profile.KeyTurbo(17));
        profile.Bytes[13 + 3 * 17 + 2] = 0;
        Assert.Null(profile.KeyTurbo(17));
        Assert.Equal("LM", ProfileBlock.KeyName(22));
        Assert.Equal("Home", ProfileBlock.KeyName(27));
    }

    [Fact]
    public void Turbo_entries_are_fired_key_mode_and_presses_per_second_only_on_standard_keys()
    {
        var original = LoggedProfile();
        var p = new ProfileBlock((byte[])original.Clone());
        string Entry(int key) => HexOf(p.Bytes.AsSpan(13 + 3 * key, 3));

        // Key map examples.
        p.SetKeyTurbo(4, TurboMode.Hold, 15);
        Assert.Equal("04010F", Entry(4));
        p.SetKeyTurbo(4, TurboMode.Toggle, 30);
        Assert.Equal("04021E", Entry(4));
        Assert.Equal((TurboMode.Toggle, 30), p.KeyTurbo(4));
        // A new standard target keeps turbo.
        p.SetKeyTarget(4, 5);
        Assert.Equal("05021E", Entry(4));
        p.SetKeyTurbo(4, TurboMode.Off, 0);
        Assert.Equal("050000", Entry(4));
        p.SetKeyTarget(4, 4);
        Assert.Equal("FF0000", Entry(4));

        // M1 fires X; back to itself drops turbo, and M1 itself is not a standard key.
        p.SetKeyTarget(18, 7);
        p.SetKeyTurbo(18, TurboMode.Toggle, 12);
        Assert.Equal("07020C", Entry(18));
        p.SetKeyTarget(18, 18);
        Assert.Equal("FF0000", Entry(18));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetKeyTurbo(18, TurboMode.Toggle, 12));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetKeyTurbo(4, TurboMode.Toggle, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetKeyTurbo(4, TurboMode.Toggle, 31));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetKeyTurbo(4, (TurboMode)3, 5));

        p.SetKeyTurbo(9, TurboMode.Hold, 5);
        p.ResetKey(9);
        Assert.Equal("FF0000", Entry(9));
        Assert.All(Changed(original, p.Bytes), i => Assert.True(i is >= 13 + 3 * 4 and <= 13 + 3 * 4 + 2 or >= 13 + 3 * 18 and <= 13 + 3 * 18 + 2));
    }
}
