namespace Vader.Protocol;

// The key map, 32 entries of 3 bytes from 13, indexed by key id (= bit in the raw report).
// Entry [0] is what the key sends, [1] the turbo mode, [2] turbo presses per second.
public sealed partial class ProfileBlock
{
    public const int KeyMapIndex = 13;
    private const int KeyEntryBytes = 3;
    // FF = the key itself, below 0x20 = that key, 0x20 = a macro named in the macro blob.
    private const byte KeyItself = 0xFF;
    private const byte FirstNonKey = 0x20;
    private const byte KeyMacro = 0x20;
    // Turbo when [2] > 0, at 1..30 presses per second.
    private const int TurboMinFrequency = 1;
    private const int TurboMaxFrequency = 30;

    // The keys Space Station lets the user remap, in its order.
    public static IReadOnlyList<int> MappableKeys { get; } = [4, 5, 7, 8, 0, 1, 2, 3, 10, 11, 12, 13, 14, 15, 6, 9, 16, 17, 18, 19, 20, 21, 22, 23];

    // Space Station's standard keys: what a key can be mapped to, and the only keys turbo can fire.
    public static IReadOnlyList<int> MappingTargets { get; } = [4, 5, 7, 8, 0, 1, 2, 3, 10, 11, 12, 13, 14, 15, 6, 9];

    // The key this one sends (itself when unmapped), also under turbo; null for a macro, a keyboard key (FE) or
    // anything else set elsewhere, which is kept.
    public int? KeyTarget(int key)
    {
        byte target = Bytes[KeyEntry(key)];
        if (target == KeyItself)
        {
            return key;
        }
        return target < FirstNonKey ? target : null;
    }

    public bool KeyIsMacro(int key)
    {
        return Bytes[KeyEntry(key)] == KeyMacro;
    }

    // A frequency of 0 reads as a plain mapping.
    public (TurboMode Mode, int Frequency)? KeyTurbo(int key)
    {
        int at = KeyEntry(key);
        byte mode = Bytes[at + 1];
        byte frequency = Bytes[at + 2];
        if (KeyTarget(key) is null || frequency == 0 || mode is not ((byte)TurboMode.Hold or (byte)TurboMode.Toggle))
        {
            return null;
        }
        return ((TurboMode)mode, frequency);
    }

    // A new target keeps the key's turbo while the target is a standard key.
    public void SetKeyTarget(int key, int target)
    {
        if (!MappableKeys.Contains(key) || (target != key && !MappingTargets.Contains(target)))
        {
            throw new ArgumentOutOfRangeException(nameof(target), "This mapping is not offered.");
        }
        WriteKey(key, target, MappingTargets.Contains(target) ? KeyTurbo(key) : null);
    }

    public void SetKeyTurbo(int key, TurboMode mode, int frequency)
    {
        if (!MappableKeys.Contains(key) || KeyTarget(key) is not { } target)
        {
            throw new InvalidOperationException("This key holds a mapping that is only kept.");
        }
        if (mode == TurboMode.Off)
        {
            WriteKey(key, target, null);
            return;
        }
        if (!Enum.IsDefined(mode) || !MappingTargets.Contains(target))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), "Turbo repeats a standard key.");
        }
        WriteKey(key, target, (mode, InRange(frequency, TurboMinFrequency, TurboMaxFrequency)));
    }

    // The key plays the macro the macro blob holds for it.
    public void SetKeyMacro(int key)
    {
        if (!MappableKeys.Contains(key))
        {
            throw new ArgumentOutOfRangeException(nameof(key));
        }
        int at = KeyEntry(key);
        Bytes[at] = KeyMacro;
        Bytes[at + 1] = 0;
        Bytes[at + 2] = 0;
    }

    // Back to the key itself without turbo, as the pad ships.
    public void ResetKey(int key)
    {
        if (!MappableKeys.Contains(key))
        {
            throw new ArgumentOutOfRangeException(nameof(key));
        }
        WriteKey(key, key, null);
    }

    // Space Station's key names; FN is "Menu" there.
    public static string KeyName(int key)
    {
        return key switch
        {
            0 => "Up",
            1 => "Right",
            2 => "Down",
            3 => "Left",
            4 => "A",
            5 => "B",
            6 => "Select",
            7 => "X",
            8 => "Y",
            9 => "Start",
            10 => "LB",
            11 => "RB",
            12 => "LT",
            13 => "RT",
            14 => "L3",
            15 => "R3",
            16 => "C",
            17 => "Z",
            18 => "M1",
            19 => "M2",
            20 => "M3",
            21 => "M4",
            22 => "LM",
            23 => "RM",
            24 => "Menu",
            25 => "Turbo",
            27 => "Home",
            _ => $"#{key}",
        };
    }

    private static int KeyEntry(int key)
    {
        return KeyMapIndex + KeyEntryBytes * key;
    }

    private void WriteKey(int key, int target, (TurboMode Mode, int Frequency)? turbo)
    {
        int at = KeyEntry(key);
        Bytes[at] = turbo is null && target == key ? KeyItself : (byte)target;
        Bytes[at + 1] = (byte)(turbo?.Mode ?? TurboMode.Off);
        Bytes[at + 2] = (byte)(turbo?.Frequency ?? 0);
    }
}
