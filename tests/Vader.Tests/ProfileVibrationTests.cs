using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class ProfileVibrationTests
{
    [Fact]
    public void Trigger_rumble_reads_Space_Stations_values_and_writes_each_field_to_both_triggers()
    {
        var original = LoggedProfile();
        var p = new ProfileBlock((byte[])original.Clone());
        Assert.True(p.TriggerRumbleOn);
        Assert.Equal(50, p.TriggerRumbleLevel);
        Assert.Equal(20, p.TriggerRumbleMin);
        Assert.Equal(45, p.TriggerRumbleMax);
        Assert.Equal(5, p.TriggerRumbleShield);
        // A round trip keeps the bytes.
        p.SetTriggerRumbleRange(20, 45);
        Assert.Equal(original, p.Bytes);

        p.SetTriggerRumbleLevel(80);
        p.SetTriggerRumbleShield(9);
        p.SetTriggerRumbleRange(10, 100);
        p.SetTriggerRumbleOn(false);

        Assert.Equal(1, p.Bytes[154]);
        Assert.Equal("0119FF09015000", HexOf(p.Bytes.AsSpan(155, 7)));
        Assert.Equal("0119FF09015000", HexOf(p.Bytes.AsSpan(169, 7)));
        // The Micro blocks are kept.
        Assert.Equal(original.AsSpan(162, 7), p.Bytes.AsSpan(162, 7));
        Assert.Equal(original.AsSpan(176, 7), p.Bytes.AsSpan(176, 7));
        Assert.All(Changed(original, p.Bytes), i => Assert.InRange(i, 154, 182));
        Assert.Equal(10, p.TriggerRumbleMin);
        Assert.Equal(100, p.TriggerRumbleMax);
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetTriggerRumbleRange(50, 40));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetTriggerRumbleRange(0, 40));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetTriggerRumbleLevel(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => p.SetTriggerRumbleShield(256));
    }

    [Fact]
    public void Every_rumble_percent_survives_the_byte_round_trip()
    {
        for (int percent = 1; percent <= 100; percent++)
        {
            Assert.Equal(percent, ProfileBlock.RumblePercent(ProfileBlock.RumbleByte(percent)));
        }
    }
}
