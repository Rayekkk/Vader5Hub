namespace Vader.Protocol;

// The in-pad gyro, 137..144. Each setter writes only its own bytes; the smoothing curve at 830..835 is
// never touched.
public sealed partial class ProfileBlock
{
    private const int GyroModeIndex = 137;
    private const int GyroKeyIndex = 138;
    // 0 click (toggles), 1 hold.
    private const int GyroHoldIndex = 139;
    // Dead zone compensation 0..100; Space Station calls it a small-movement boost.
    private const int GyroBoostIndex = 140;
    // Two sensitivity bytes: Space Station reads the larger and writes both.
    private const int GyroSensitivityIndex = 141;
    private const int GyroSensitivity2Index = 142;
    // 0 aiming, 1 steering.
    private const int GyroUseIndex = 143;
    // FF none; used only while held.
    private const int GyroKey2Index = 144;
    private const byte NoKey = 0xFF;
    // The recorded factory key 1 is 0x0C, LT.
    private const byte FactoryGyroKey = 12;
    private const int GyroPercentMax = 100;

    public GyroMode Gyro => (GyroMode)Bytes[GyroModeIndex];

    public int GyroKey => Bytes[GyroKeyIndex];

    public bool GyroHold => Bytes[GyroHoldIndex] == 1;

    public int GyroBoost => Bytes[GyroBoostIndex];

    public int GyroSensitivity => Math.Max(Bytes[GyroSensitivityIndex], Bytes[GyroSensitivity2Index]);

    public int? GyroKey2 => Bytes[GyroKey2Index] == NoKey ? null : Bytes[GyroKey2Index];

    // Mouse: the PC side moves the cursor (Vader.Agent), so the pad drives no stick; like Space Station it leaves no key 1,
    // the PC side keeps its own.
    public void SetGyro(GyroMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }
        Bytes[GyroModeIndex] = (byte)mode;
        if (mode == GyroMode.Mouse)
        {
            Bytes[GyroKeyIndex] = NoKey;
            return;
        }
        if (mode == GyroMode.Off)
        {
            // Use mode and keys stay as read, as Space Station leaves them.
            return;
        }
        // Space Station ties steering to the left stick and aiming to the right one.
        Bytes[GyroUseIndex] = mode == GyroMode.LeftStick ? (byte)1 : (byte)0;
        if (Bytes[GyroKeyIndex] == NoKey)
        {
            // Mouse mode leaves no key 1.
            Bytes[GyroKeyIndex] = FactoryGyroKey;
        }
    }

    // Entering hold clears key 2: in toggle mode the pad ignores it, so what it holds (Up from the factory) was never
    // chosen. Leaving hold keeps it, as Space Station does.
    public void SetGyroHold(bool hold)
    {
        if (hold && !GyroHold)
        {
            Bytes[GyroKey2Index] = NoKey;
        }
        Bytes[GyroHoldIndex] = hold ? (byte)1 : (byte)0;
    }

    public void SetGyroKey(int key)
    {
        Bytes[GyroKeyIndex] = MappableKey(key);
    }

    public void SetGyroKey2(int? key)
    {
        if (!GyroHold)
        {
            throw new InvalidOperationException("A second button works only while held.");
        }
        Bytes[GyroKey2Index] = key is null ? NoKey : MappableKey(key.Value);
    }

    public void SetGyroSensitivity(int value)
    {
        byte sensitivity = Percent(value, GyroPercentMax);
        Bytes[GyroSensitivityIndex] = sensitivity;
        Bytes[GyroSensitivity2Index] = sensitivity;
    }

    public void SetGyroBoost(int value)
    {
        Bytes[GyroBoostIndex] = Percent(value, GyroPercentMax);
    }

    private static byte MappableKey(int key)
    {
        if (!MappableKeys.Contains(key))
        {
            throw new ArgumentOutOfRangeException(nameof(key), "This button is not offered.");
        }
        return (byte)key;
    }
}
