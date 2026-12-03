using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class ProfileBlockTests
{
    [Fact]
    public void Profile_fields_decode_from_the_pads_profile_0()
    {
        var profile = new ProfileBlock(LoggedProfile());
        Assert.Equal(5, profile.StickDeadzone(Side.Left));
        Assert.Equal(5, profile.StickDeadzone(Side.Right));
        Assert.Equal(0, profile.StickEdge(Side.Left));
        Assert.Equal(0, profile.StickEdge(Side.Right));
        Assert.Equal(0, profile.TriggerStart(Side.Left));
        Assert.Equal(255, profile.TriggerEnd(Side.Right));
        Assert.True(profile.RumbleOn);
        Assert.Equal(50, profile.VibrationStrength);
        Assert.Equal("配置1", profile.Title);
        Assert.Equal(0xFFFF, profile.DataVersion);
        Assert.Throws<ArgumentException>(() => new ProfileBlock(new byte[839]));
        var old = LoggedProfile();
        old[1] = 2;
        Assert.Throws<ArgumentException>(() => new ProfileBlock(old));
    }

    [Fact]
    public void Edits_change_only_their_own_bytes_and_stay_in_range()
    {
        var original = LoggedProfile();
        var profile = new ProfileBlock((byte[])original.Clone());
        profile.SetTriggerRange(Side.Left, 10, 240);
        profile.SetVibrationStrength(80);
        profile.SetRumbleOn(false);
        profile.SetTitle("Vader");

        Assert.Equal(10, profile.TriggerStart(Side.Left));
        Assert.Equal(240, profile.TriggerEnd(Side.Left));
        // A type 3 curve, 0 up to start and full from end.
        Assert.Equal("03000A00F0FFFF", HexOf(profile.Bytes.AsSpan(123, 7)));
        Assert.Equal(80, profile.VibrationStrength);
        Assert.Equal(80, profile.Bytes[149]);
        Assert.False(profile.RumbleOn);
        Assert.Equal("Vader", profile.Title);
        int[] touched = [.. Enumerable.Range(123, 7), 149, 153, 145, .. Enumerable.Range(770, 20)];
        Assert.All(Changed(original, profile.Bytes), i => Assert.Contains(i, touched));

        Assert.Throws<ArgumentOutOfRangeException>(() => profile.SetStick(Side.Left, StickCurve.Default, 51, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => profile.SetVibrationStrength(101));
        Assert.Throws<ArgumentOutOfRangeException>(() => profile.SetTriggerRange(Side.Left, 200, 250));
        Assert.Throws<ArgumentOutOfRangeException>(() => profile.SetStick(Side.Left, StickCurve.Default, 0, -1));
        profile.SetTitle("ABCDEFGHIJKL");
        Assert.Equal("ABCDEFGHIJ", profile.Title);
    }

    [Fact]
    public void Stick_curves_are_written_as_Space_Station_writes_them_with_the_9_sampled_points()
    {
        // The pad's factory samples are Space Station's curve for dead zone 5 and P1 = 64.
        Assert.Equal("2D3A4754616E7B8996", HexOf(StickCurves.Points(5, 0, (64, 64), (127, 127))));
        var factory = new ProfileBlock(LoggedProfile());
        Assert.Equal(StickCurve.Default, factory.StickCurveOf(Side.Left));
        Assert.Equal(5, factory.StickDeadzone(Side.Left));
        Assert.Equal(0, factory.StickEdge(Side.Right));

        var p = factory.Copy();
        p.SetStick(Side.Left, StickCurve.Default, 0, 0);
        AssertStick("000040407F7F7F", "00323F4B5864717D8A960000", p, Side.Left);
        p.SetStick(Side.Left, StickCurve.Quick, 0, 0);
        AssertStick("010040607F7F7F", "013245586B7E848A90960000", p, Side.Left);
        p.SetStick(Side.Left, StickCurve.Slow, 0, 0);
        AssertStick("020040207F7F7F", "0232383F454B5E7183960000", p, Side.Left);
        p.SetStick(Side.Left, StickCurve.Quick, 5, 0);
        AssertStick("030543607F7F7F", "032A3E526579838990960000", p, Side.Left);
        p.SetStick(Side.Right, StickCurve.Default, 10, 10);
        AssertStick("030A46407F7F7F", "03263545546474839396000A", p, Side.Right);

        // Read back as presets with their dead zones; nothing else in the profile moved.
        Assert.Equal(StickCurve.Quick, p.StickCurveOf(Side.Left));
        Assert.Equal(5, p.StickDeadzone(Side.Left));
        Assert.Equal(StickCurve.Default, p.StickCurveOf(Side.Right));
        Assert.Equal(10, p.StickDeadzone(Side.Right));
        Assert.Equal(10, p.StickEdge(Side.Right));
        int[] touched = [.. Enumerable.Range(109, 14), .. Enumerable.Range(790, 24)];
        Assert.All(Changed(factory.Bytes, p.Bytes), i => Assert.Contains(i, touched));
        // Shape kept.
        Assert.Equal(0, p.Bytes[800]);
    }

    [Fact]
    public void A_curve_the_presets_cannot_make_keeps_its_points()
    {
        var factory = new ProfileBlock(LoggedProfile());
        var custom = factory.Copy();
        custom.Bytes[112] = 80;
        Assert.Equal(StickCurve.Custom, custom.StickCurveOf(Side.Left));
        Assert.Throws<ArgumentException>(() => factory.Copy().SetStick(Side.Left, StickCurve.Custom, 5, 0));
        // Only the dead zone and the samples change.
        custom.SetStick(Side.Left, StickCurve.Custom, 8, 0);
        Assert.Equal("03083F507F7F7F", HexOf(custom.Bytes.AsSpan(109, 7)));
    }

    [Fact]
    public void Stick_shape_changes_only_800_and_812_as_in_the_circularity_example()
    {
        var factory = LoggedProfile();
        var p = new ProfileBlock((byte[])factory.Clone());
        Assert.Equal(0, p.StickShape(Side.Left));
        p.SetStickShape(Side.Left, 1);
        p.SetStickShape(Side.Right, 1);

        var commands = BlockWrites.Changes(Blocks.Profile, 0, factory, p.Bytes);

        Assert.Equal(2, commands.Count);
        Assert.Equal("5AA5A40600280114E7", HexOf(commands[0].AsSpan(0, 9)));
        Assert.Equal("5AA5A51700" + "010000" + "2D3A4754616E7B899601" + "00FFFFFFFFFFFF23", HexOf(commands[1].AsSpan(0, 26)));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetStickShape(Side.Left, 2));
        Assert.Equal([-5, 8, 21, 34, 47, 60, 73, 87, 100], new ProfileBlock(factory).StickOutput(Side.Left));
        Assert.False(p.StickCentreIsKeyboard(Side.Left));
        p.Bytes[110] = 127;
        Assert.True(p.StickCentreIsKeyboard(Side.Left));
    }

    [Fact]
    public void Trigger_start_and_end_stay_64_apart_pushed_by_the_one_that_moved()
    {
        Assert.Equal((10, 200), ProfileBlock.KeepTriggerGap(10, 200, true));
        Assert.Equal((150, 214), ProfileBlock.KeepTriggerGap(150, 200, true));
        Assert.Equal((191, 255), ProfileBlock.KeepTriggerGap(250, 255, true));
        Assert.Equal((36, 100), ProfileBlock.KeepTriggerGap(50, 100, false));
        Assert.Equal((0, 64), ProfileBlock.KeepTriggerGap(10, 20, false));
        foreach (var (s, e, moved) in new[] { (0, 64, true), (191, 200, true), (100, 64, false), (0, 255, false) })
        {
            var (start, end) = ProfileBlock.KeepTriggerGap(s, e, moved);
            Assert.True(end - start >= 64 && start >= 0 && end <= 255);
        }
    }

    [Fact]
    public void A_full_trigger_range_is_the_factory_block_and_Space_Station_ranges_still_read()
    {
        var p = new ProfileBlock(LoggedProfile());
        p.SetTriggerRange(Side.Right, 64, 255);
        Assert.Equal("03004000FFFFFF", HexOf(p.Bytes.AsSpan(130, 7)));
        p.SetTriggerRange(Side.Right, 0, 255);
        Assert.Equal("00000000FFFFFF", HexOf(p.Bytes.AsSpan(130, 7)));
        Convert.FromHexString("000A0A0AF0F0F0").CopyTo(p.Bytes, 123);
        Assert.Equal(10, p.TriggerStart(Side.Left));
        Assert.Equal(240, p.TriggerEnd(Side.Left));
    }

    private static void AssertStick(string block, string extension, ProfileBlock p, Side side)
    {
        Assert.Equal(block, HexOf(p.Bytes.AsSpan(109 + 7 * (int)side, 7)));
        Assert.Equal(extension, HexOf(p.Bytes.AsSpan(790 + 12 * (int)side, 12)));
    }
}
