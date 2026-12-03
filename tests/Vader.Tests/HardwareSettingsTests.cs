using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class HardwareSettingsTests
{
    // Space Station's log of a real pad.
    private static readonly HardwareSettings Logged = HardwareSettings.Parse(Hex("5A-A5-03-01-00-FB-72-01-00-0F-00-02-11"));

    [Fact]
    public void The_0x03_reply_decodes_switches_sleep_precision_and_sensitivity()
    {
        Assert.Equal("5AA5030205", HexOf(HardwareSettings.Read().AsSpan(0, 5)));
        Assert.False(Logged.IsUsable(HardwareToggle.MotionDebounce));
        Assert.True(Logged.IsUsable(HardwareToggle.StickRebound));
        Assert.True(Logged.IsOn(HardwareToggle.StickDebounce));
        Assert.True(Logged.IsOn(HardwareToggle.StickAutoCalibration));
        Assert.False(Logged.IsOn(HardwareToggle.StatusBarAlwaysOn));
        Assert.True(Logged.IsUsable(HardwareToggle.ScreenOff));
        Assert.False(Logged.IsUsable(HardwareToggle.Audio));
        Assert.Equal(15, Logged.SleepMinutes);
        Assert.Equal(10, HardwareSettings.PrecisionBits(Logged.StickPrecision));
        Assert.Equal(17, Logged.StickSensitivity);
        Assert.Equal(HardwareSettings.Parse(Hex("00-5A-A5-03-01-00-FB-72-01-00-0F-00-02-11")), Logged);
        Assert.Throws<ArgumentException>(() => HardwareSettings.Parse(Hex("5A-A5-10-01")));
    }

    [Fact]
    public void Values_read_as_the_requests_take_them()
    {
        Assert.Equal(15, Logged.Value(HardwareSetting.Sleep));
        Assert.Equal(2, Logged.Value(HardwareSetting.StickPrecision));
        Assert.Equal(1, Logged.Value(HardwareSetting.StickRebound));
        Assert.Equal(0, Logged.Value(HardwareSetting.FastSwap));
        Assert.Equal(0, Logged.Value(HardwareSetting.TurboSwitch));
    }

    [Fact]
    public void Requests_match_Space_Station()
    {
        Assert.Equal("5AA5130405011D", HexOf(HardwareSettings.Request(HardwareSetting.StickDebounce, 1).AsSpan(0, 7)));
        Assert.Equal("5AA5130407011F", HexOf(HardwareSettings.Request(HardwareSetting.StickRebound, 1).AsSpan(0, 7)));
        Assert.Equal("5AA51304010119", HexOf(HardwareSettings.Request(HardwareSetting.FastSwap, 1).AsSpan(0, 7)));
        Assert.Equal("5AA51304010018", HexOf(HardwareSettings.Request(HardwareSetting.FastSwap, 0).AsSpan(0, 7)));
        Assert.Equal("5AA5130404011C", HexOf(HardwareSettings.Request(HardwareSetting.TurboSwitch, 1).AsSpan(0, 7)));
        Assert.Equal("5AA51503021A", HexOf(HardwareSettings.Request(HardwareSetting.StickPrecision, 2).AsSpan(0, 6)));
        Assert.Equal("5AA51603112A", HexOf(HardwareSettings.Request(HardwareSetting.StickSensitivity, 17).AsSpan(0, 6)));
        Assert.Equal("5AA517030F29", HexOf(HardwareSettings.Request(HardwareSetting.Sleep, 15).AsSpan(0, 6)));
        Assert.Equal("5AA51703001A", HexOf(HardwareSettings.Request(HardwareSetting.Sleep, 0).AsSpan(0, 6)));
    }

    [Theory]
    [InlineData(HardwareSetting.Sleep, 7)]
    [InlineData(HardwareSetting.Sleep, 256)]
    [InlineData(HardwareSetting.Sleep, -1)]
    [InlineData(HardwareSetting.StickPrecision, 0)]
    [InlineData(HardwareSetting.StickPrecision, 6)]
    [InlineData(HardwareSetting.StickSensitivity, 15)]
    [InlineData(HardwareSetting.StickSensitivity, 273)]
    [InlineData(HardwareSetting.FastSwap, 2)]
    public void Values_this_bridge_does_not_send_build_nothing(HardwareSetting setting, int value)
    {
        Assert.Null(HardwareSettings.Request(setting, value));
    }
}
