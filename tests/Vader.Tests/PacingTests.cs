using Vader.Protocol;

namespace Vader.Tests;

public class PacingTests
{
    [Fact]
    public void Commands_keep_the_minimum_gap()
    {
        Assert.Equal(Pacing.MinimumGapMs, Pacing.WaitBeforeSendMs(0));
        Assert.Equal(12, Pacing.WaitBeforeSendMs(10));
        Assert.Equal(0, Pacing.WaitBeforeSendMs(Pacing.MinimumGapMs));
        Assert.Equal(0, Pacing.WaitBeforeSendMs(long.MaxValue));
    }

    [Fact]
    public void Only_a_quick_identical_repeat_is_separated()
    {
        var a3 = Blocks.ReadRequest(Blocks.Profile, 0);
        var a7 = Blocks.ReadRequest(Blocks.Lights, 0);
        Assert.True(Pacing.NeedsSeparator(a3, a3, 100));
        Assert.False(Pacing.NeedsSeparator(a3, a3, Pacing.RepeatWindowMs));
        Assert.False(Pacing.NeedsSeparator(a7, a3, 100));
        Assert.False(Pacing.NeedsSeparator([], a3, 100));
        // A status query is the separator itself.
        Assert.False(Pacing.NeedsSeparator(Commands.Status(), Commands.Status(), 100));
    }
}
