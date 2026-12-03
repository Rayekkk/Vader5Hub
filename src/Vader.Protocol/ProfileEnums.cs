namespace Vader.Protocol;

// Which stick, trigger or motor of a pair; the right one's block follows the left one's.
public enum Side
{
    Left = 0,
    Right = 1,
}

// The curve type byte of a stick.
public enum StickCurve
{
    Default = 0,
    Quick = 1,
    Slow = 2,
    Custom = 3,
}

// Byte [1] of a key map entry.
public enum TurboMode
{
    Off = 0,
    Hold = 1,
    Toggle = 2,
}

// Byte 137. Mouse is moved by Space Station's PC side, not by the pad.
public enum GyroMode
{
    Off = 0,
    LeftStick = 1,
    RightStick = 2,
    Mouse = 3,
}
