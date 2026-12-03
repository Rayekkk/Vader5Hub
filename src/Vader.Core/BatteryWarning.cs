using Vader.Core.Ipc;

namespace Vader.Core;

// A warning at 20 % or less. The level is 0–5 in steps of 20 %, so 20 % is level 1. On the
// cable the pad runs and charges, so there is nothing to warn about.
public sealed class BatteryWarning
{
    public const int LowLevel = 1;

    private bool told;

    public static bool IsLow(BridgeStatus? s)
    {
        return s is { Connected: true, Charging: false, BatteryLevel: <= LowLevel } && s.Connection != PadConnection.Cable;
    }

    // True once per drop to the low level: again only after the pad charged or showed more than 20 %. A pad that drops
    // off the dongle and comes back still low is not announced twice.
    public bool ShouldTell(BridgeStatus? s)
    {
        if (IsLow(s))
        {
            bool first = !told;
            told = true;
            return first;
        }
        if (s is { Connected: true })
        {
            told = false;
        }
        return false;
    }
}
