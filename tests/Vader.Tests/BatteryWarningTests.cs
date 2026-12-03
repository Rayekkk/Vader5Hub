using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Tests;

public sealed class BatteryWarningTests
{
    [Theory]
    [InlineData(1, false, PadConnection.Dongle, true)]
    [InlineData(0, false, PadConnection.Dongle, true)]
    [InlineData(2, false, PadConnection.Dongle, false)]
    [InlineData(1, true, PadConnection.Dongle, false)]
    [InlineData(1, false, PadConnection.Cable, false)]
    public void Twenty_percent_or_less_on_battery_is_low(int level, bool charging, PadConnection link, bool low)
    {
        Assert.Equal(low, BatteryWarning.IsLow(Status(level, charging, link)));
    }

    [Fact]
    public void The_tray_tells_once_per_drop_and_again_after_charging()
    {
        var warning = new BatteryWarning();

        Assert.True(warning.ShouldTell(Status(1)));
        Assert.False(warning.ShouldTell(Status(1)));
        Assert.False(warning.ShouldTell(null));
        Assert.False(warning.ShouldTell(Status(0)));
        Assert.False(warning.ShouldTell(Status(1, charging: true)));
        Assert.True(warning.ShouldTell(Status(1)));
    }

    private static BridgeStatus Status(int level, bool charging = false, PadConnection link = PadConnection.Dongle)
    {
        return BridgeStatus.NoPad(SteamMode.Auto) with { Connected = true, BatteryLevel = level, Charging = charging, Connection = link };
    }
}
