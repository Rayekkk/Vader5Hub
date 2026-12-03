namespace Vader.Core;

// Which Plug and Play instances belong to the Vader 5 Pro and which of them may be hidden.
public static class DevicePolicy
{
    // Cable and dongle both enumerate as 37D7:2401.
    private const string HardwareId = "VID_37D7&PID_2401";

    // USB\VID_37D7&PID_2401\<serial> is the composite root.
    private const string RootPrefix = @"USB\" + HardwareId + @"\";

    // Hiding MI_00 and its IG_xx children removes Steam's duplicate "XInput" pad; the HID interfaces
    // (MI_01 and up) carry the command channel and Steam's own driver, so they stay visible.
    private const string XInputFunction = @"MI_00\";
    private const string XInputChild = "IG_";

    // A pad has MI_00 plus one IG_ child per connection; more than this is not the pad's XInput side.
    private const int MaxHiddenInstances = 16;
    private const int MaxInstanceIdLength = 1024;

    public static bool IsVaderRoot(string instanceId)
    {
        return Valid(instanceId) && instanceId.StartsWith(RootPrefix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsXInputInstance(string instanceId)
    {
        if (!Valid(instanceId))
        {
            return false;
        }
        string? function = FunctionOf(instanceId, "USB") ?? FunctionOf(instanceId, "HID");
        return function is not null
            && (function.StartsWith(XInputFunction, StringComparison.OrdinalIgnoreCase)
                || function.StartsWith(XInputChild, StringComparison.OrdinalIgnoreCase));
    }

    // HidHide is only switched on when it holds no rules of other programs that would come into force with it.
    public static bool CanActivate(bool active, bool inverted, IEnumerable<string> blocked, string root, IReadOnlyList<string> instances)
    {
        return IsVaderRoot(root)
            && instances.Count is > 0 and <= MaxHiddenInstances
            && instances.All(IsXInputInstance)
            && !inverted
            && (active || !blocked.Except(instances, StringComparer.OrdinalIgnoreCase).Any());
    }

    // The part after "<bus>\VID_37D7&PID_2401&", e.g. "MI_00\A&1&0000"; null for another device or bus.
    private static string? FunctionOf(string instanceId, string bus)
    {
        string prefix = bus + @"\" + HardwareId + "&";
        return instanceId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? instanceId[prefix.Length..] : null;
    }

    private static bool Valid(string instanceId)
    {
        return !string.IsNullOrWhiteSpace(instanceId)
            && instanceId.Length < MaxInstanceIdLength
            && !instanceId.Any(char.IsControl);
    }
}
