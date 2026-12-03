using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class ReplyParserTests
{
    [Fact]
    public void Info_gives_connection_battery_and_both_firmware_versions()
    {
        // Logged by Space Station: cable while charging (before and after a firmware update), then the receiver.
        var cable = PadInfo.Parse(Hex("5A-A5-01-01-00-82-01-00000000-13-45-01-00-71-50-0000-3518-0000-0000-0000-1026-1F-00-41"));
        Assert.Equal(new PadInfo(0x82, PadConnection.Cable, 0x13, BatteryState.Charging, 3, 0x7150, 0), cable);
        var updated = PadInfo.Parse(Hex("5A-A5-01-01-00-82-01-00000000-15-45-01-00-71-54-0000-3518-0000-0000-0000-1026-1F-00-47"));
        Assert.Equal(new PadInfo(0x82, PadConnection.Cable, 0x15, BatteryState.Charging, 5, 0x7154, 0), updated);
        var dongle = PadInfo.Parse(Hex("5A-A5-01-01-00-82-02-00000000-05-45-01-00-71-54-0467-3518-0000-0000-0000-1026-1F-00-38"));
        Assert.Equal(new PadInfo(0x82, PadConnection.Dongle, 0x05, BatteryState.Discharging, 5, 0x7154, 0x0467), dongle);
        Assert.Equal("0467", PadInfo.FirmwareText(dongle.ReceiverFirmware));
        Assert.True(dongle.IsKnownDevice);
    }

    [Fact]
    public void Info_edge_values()
    {
        Assert.Equal(PadConnection.Bluetooth, PadInfo.Parse(Hex("5A-A5-01-01-00-82-03")).Connection);
        Assert.Equal(PadConnection.Unknown, PadInfo.Parse(Hex("5A-A5-01-01-00-82-07")).Connection);
        Assert.Null(PadInfo.Parse(Hex("5A-A5-01-01-00-82-02-00000000-0C")).BatteryLevel);
        Assert.Equal(BatteryState.Full, PadInfo.Parse(Hex("5A-A5-01-01-00-82-02-00000000-25")).Battery);
        Assert.Equal(BatteryState.Unknown, PadInfo.Parse(Hex("5A-A5-01-01-00-82-02-00000000-35")).Battery);
        Assert.True(PadInfo.Parse(Hex("5A-A5-01-01-00-90")).IsKnownDevice);
        Assert.False(PadInfo.Parse(Hex("5A-A5-01-01-00-12")).IsKnownDevice);
        Assert.Equal(0x82, PadInfo.Parse([0, .. Hex("5A-A5-01-01-00-82")]).DeviceId);
        Assert.Throws<ArgumentException>(() => PadInfo.Parse(Hex("5A-A5-10-01-00-82")));
        Assert.Throws<ArgumentException>(() => PadInfo.Parse(Hex("5A-A5-01-01-00-82").AsSpan(0, 18)));
    }

    [Fact]
    public void Status_gives_the_five_flags_and_the_owner()
    {
        var idle = PadStatus.Parse(Hex("5A-A5-10-01-00-01-00-00-00-00"));
        Assert.Equal(new PadStatus(true, false, false, false, false, ""), idle);
        var allowed = PadStatus.Parse(Hex("5A-A5-10-01-00-01-00-00-00-01"));
        Assert.True(allowed.XInput);
        Assert.True(allowed.ThirdParty);
        // Steam (SDL) acquired the pad: it stops reporting over XInput.
        var steam = PadStatus.Parse(Hex("5A-A5-10-01-00-00-01-00-00-01-53-44-4C"));
        Assert.Equal(new PadStatus(false, true, false, false, true, "SDL"), steam);
        var keyboardMouse = PadStatus.Parse(Hex("5A-A5-10-01-00-00-00-01-01-00"));
        Assert.True(keyboardMouse.Keyboard);
        Assert.True(keyboardMouse.Mouse);
        Assert.Throws<ArgumentException>(() => PadStatus.Parse(Hex("5A-A5-01-01-00-01")));
    }

    [Fact]
    public void Versions_keep_the_raw_active_value()
    {
        var reply = SlotVersions.Parse(Hex("5A-A5-A1-01-00-02-8F-35-FF-FF-34-12-00-01"));
        Assert.Equal(2, reply.ActiveRaw);
        Assert.Equal(2, reply.ActiveSlot);
        Assert.Equal(new ushort[] { 0x358F, 0xFFFF, 0x1234, 0x0100 }, reply.Versions);
        // 4..7 may be a second bank; nothing folds them into 0..3.
        var bank = SlotVersions.Parse(Hex("5A-A5-A1-01-00-05"));
        Assert.Equal(5, bank.ActiveRaw);
        Assert.Null(bank.ActiveSlot);
        Assert.Equal(0xFF, SlotVersions.Parse(Hex("5A-A5-A1-01-00-FF")).ActiveRaw);
        Assert.Throws<ArgumentException>(() => SlotVersions.Parse(Hex("5A-A5-A3-01-00-00")));
    }
}
