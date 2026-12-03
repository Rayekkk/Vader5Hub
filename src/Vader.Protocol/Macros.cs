namespace Vader.Protocol;

// Byte 3 of a macro's header, how its trigger key plays it.
public enum MacroTrigger
{
    None = 0,
    Once = 1,
    // Loops while the key is held, Interval apart.
    WhileHeld = 2,
    // The first press starts the loop, the next one stops it.
    Toggle = 3,
}

// Byte 3 of an action. Hold exists in Space Station's enum but is never written.
public enum MacroEvent
{
    Release = 0,
    Press = 1,
    LeftStick = 2,
    RightStick = 3,
    Hold = 5,
}

// What a macro played on the pad itself can press. Buttons are key ids 0..15; a stick action
// moves that stick to one of nine positions and holds it there until the next one.
public enum StickPosition
{
    Center = 0xA0,
    Up = 0xA1,
    UpRight = 0xA2,
    Right = 0xA3,
    DownRight = 0xA4,
    Down = 0xA5,
    DownLeft = 0xA6,
    Left = 0xA7,
    UpLeft = 0xA8,
}

// One step: Key is a button key id for Press/Release or a StickPosition for a stick event. AtMs counts from the
// macro's start, so the pad stores the sum of the delays, not the delays.
public readonly record struct MacroAction(int AtMs, byte Key, MacroEvent Event);

// Key is the trigger key id; the profile's key map must name it a macro too (0x20).
public sealed record Macro(byte Key, MacroTrigger Trigger, int IntervalMs, IReadOnlyList<MacroAction> Actions, string Name = "");

// A slot's whole macro blob. Version is what the pad sent and is written back unchanged (meaning unknown).
public sealed record MacroSet(int Version, IReadOnlyList<Macro> Macros)
{
    // What the pad holds when nothing was ever recorded.
    public const int FactoryVersion = 0x0100;

    public static MacroSet Empty { get; } = new(FactoryVersion, []);
}

// Why a macro set cannot be written; None when it can.
public enum MacroProblem
{
    None,
    TooManyMacros,
    TooManyActions,
    TwoMacrosOnOneKey,
    StepTooLong,
    TooLong,
    OutOfOrder,
    UnknownAction,
    UnpairedPress,
    IntervalOutOfRange,
    UnknownTrigger,
}
