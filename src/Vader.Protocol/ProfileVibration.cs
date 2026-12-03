namespace Vader.Protocol;

// Grip vibration, [145] 00 on / FF off, then per motor (146 left, 150 right) on, min, max, strength %.
// Trigger vibration, [154] 00 on / 01 off, then per trigger a Linear block (155 left, 169 right) of type,
// min level, max level, filter, min start, scale, min time, and a Micro block nobody edits.
public sealed partial class ProfileBlock
{
    private const int RumbleIndex = 145;
    private const byte RumbleOff = 0xFF;
    private const int LeftMotorStrengthIndex = 149;
    private const int RightMotorStrengthIndex = 153;
    private const int StrengthMax = 100;

    private const int TriggerRumbleIndex = 154;
    private const byte TriggerRumbleOff = 1;
    private const int LeftLinearIndex = 155;
    private const int RightLinearIndex = 169;
    private const int LinearMinLevel = 1;
    private const int LinearMaxLevel = 2;
    private const int LinearFilter = 3;
    private const int LinearScale = 5;
    private const int LevelPercentMax = 100;
    private const int FilterMax = 255;

    public bool RumbleOn => Bytes[RumbleIndex] == 0;

    public void SetRumbleOn(bool on)
    {
        Bytes[RumbleIndex] = on ? (byte)0 : RumbleOff;
    }

    // One strength for both grip motors, as Space Station sets it.
    public int VibrationStrength => Math.Max(Bytes[LeftMotorStrengthIndex], Bytes[RightMotorStrengthIndex]);

    public void SetVibrationStrength(int percent)
    {
        byte strength = Percent(percent, StrengthMax);
        Bytes[LeftMotorStrengthIndex] = strength;
        Bytes[RightMotorStrengthIndex] = strength;
    }

    // Trigger fields are read from the left trigger and written to both, as Space Station does; type, min start,
    // min time and the Micro block are kept.
    public bool TriggerRumbleOn => Bytes[TriggerRumbleIndex] == 0;

    public void SetTriggerRumbleOn(bool on)
    {
        Bytes[TriggerRumbleIndex] = on ? (byte)0 : TriggerRumbleOff;
    }

    public int TriggerRumbleLevel => Bytes[LeftLinearIndex + LinearScale];

    public void SetTriggerRumbleLevel(int level)
    {
        SetBothTriggers(LinearScale, InRange(level, 1, LevelPercentMax));
    }

    public int TriggerRumbleShield => Bytes[LeftLinearIndex + LinearFilter];

    public void SetTriggerRumbleShield(int shield)
    {
        SetBothTriggers(LinearFilter, InRange(shield, 1, FilterMax));
    }

    public int TriggerRumbleMin => RumblePercent(Bytes[LeftLinearIndex + LinearMinLevel]);

    public int TriggerRumbleMax => RumblePercent(Bytes[LeftLinearIndex + LinearMaxLevel]);

    public void SetTriggerRumbleRange(int min, int max)
    {
        if (min > max)
        {
            throw new ArgumentOutOfRangeException(nameof(min), "The weakest level is above the strongest.");
        }
        SetBothTriggers(LinearMinLevel, RumbleByte(InRange(min, 1, LevelPercentMax)));
        SetBothTriggers(LinearMaxLevel, RumbleByte(InRange(max, 1, LevelPercentMax)));
    }

    // Levels are stored as percent x 255 / 100. Shown rounded up and stored rounded down, as Space Station
    // does, so its own values survive a round trip.
    public static int RumblePercent(byte level)
    {
        return (level * 100 + 254) / 255;
    }

    public static byte RumbleByte(int percent)
    {
        return (byte)(percent * 255 / 100);
    }

    private void SetBothTriggers(int field, byte value)
    {
        Bytes[LeftLinearIndex + field] = value;
        Bytes[RightLinearIndex + field] = value;
    }
}
