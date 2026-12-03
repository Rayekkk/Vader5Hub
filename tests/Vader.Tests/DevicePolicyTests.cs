using Vader.Core;

namespace Vader.Tests;

public class DevicePolicyTests
{
    private const string Root = @"USB\VID_37D7&PID_2401\Flydigi_Vader_5_Pro";
    private const string Other = @"HID\OTHER\1";
    private static readonly string[] Own = [@"USB\VID_37D7&PID_2401&MI_00\A&1&0000", @"HID\VID_37D7&PID_2401&IG_00\B&1&0000"];

    [Theory]
    [InlineData(@"USB\VID_37D7&PID_2401\Flydigi_Vader_5_Pro", true)]
    [InlineData(@"usb\vid_37d7&pid_2401\X", true)]
    [InlineData(@"USB\VID_37D7&PID_2401&MI_00\A&1&0000", false)]
    [InlineData(@"HID\VID_37D7&PID_2401&MI_01\A&8E00ABE&0&0000", false)]
    [InlineData(@"USB\VID_37D7&PID_24010\X", false)]
    [InlineData(@"USB\VID_3537&PID_1004\0000959372F72EC3", false)]
    [InlineData("", false)]
    [InlineData("USB\\VID_37D7&PID_2401\\X\n", false)]
    public void Only_the_pad_usb_root_is_a_root(string instanceId, bool expected)
    {
        Assert.Equal(expected, DevicePolicy.IsVaderRoot(instanceId));
    }

    [Theory]
    [InlineData(@"USB\VID_37D7&PID_2401&MI_00\A&1&0000", true)]
    [InlineData(@"HID\VID_37D7&PID_2401&IG_00\B&250D7D7E&0&0000", true)]
    [InlineData(@"HID\VID_37D7&PID_2401&IG_02\B&3002696A&0&0000", true)]
    [InlineData(@"HID\VID_37D7&PID_2401&MI_01\A&1&0000", false)]
    [InlineData(@"HID\VID_37D7&PID_2401&MI_02\A&1&0000", false)]
    [InlineData(@"HID\VID_37D7&PID_2401&MI_03\A&1&0000", false)]
    [InlineData(@"USB\VID_37D7&PID_2401\Flydigi_Vader_5_Pro", false)]
    [InlineData(@"HID\VID_045E&PID_02FF&IG_00\8&219F9BE1&1&0000", false)]
    [InlineData(@"USB\VID_37D7&PID_2401&MI_001\X", false)]
    public void Only_the_xinput_function_is_hideable(string instanceId, bool expected)
    {
        Assert.Equal(expected, DevicePolicy.IsXInputInstance(instanceId));
    }

    [Fact]
    public void HidHide_is_switched_on_only_without_foreign_inactive_rules()
    {
        Assert.True(DevicePolicy.CanActivate(false, false, [], Root, Own));
        Assert.True(DevicePolicy.CanActivate(false, false, [Own[0]], Root, Own));
        Assert.False(DevicePolicy.CanActivate(false, false, [Other], Root, Own));
        Assert.True(DevicePolicy.CanActivate(true, false, [Other], Root, Own));
    }

    [Fact]
    public void Nothing_is_hidden_for_a_wrong_device_or_an_inverted_list()
    {
        Assert.False(DevicePolicy.CanActivate(true, true, [], Root, Own));
        Assert.False(DevicePolicy.CanActivate(true, false, [], Root, [@"HID\VID_37D7&PID_2401&MI_01\A&1&0000"]));
        Assert.False(DevicePolicy.CanActivate(true, false, [], @"USB\VID_3537&PID_1004\X", Own));
        Assert.False(DevicePolicy.CanActivate(true, false, [], Root, []));
    }
}
