using Vader.Protocol;

namespace Vader.App.ViewModels;

// How the Macros page's draft meets the pad: which pad sets the editor may change, and the key map that goes with it.
internal static class MacroSync
{
    // The editor rewrites every macro on Apply, so it opens only a set it shows exactly as stored: a trigger or event
    // it has no row for (a torn write or another program) would be changed without the user asking.
    public static bool Showable(MacroSet stored)
    {
        return stored.Macros.All(m => m.Trigger is MacroTrigger.Once or MacroTrigger.WhileHeld or MacroTrigger.Toggle);
    }

    public static bool Same(MacroSet stored, IEnumerable<Macro> shown)
    {
        return stored.Macros.SequenceEqual(shown, Comparer.Instance);
    }

    // A macro key's entry is 0x20; a key whose macro is gone gets its own mapping back.
    public static void BindKeys(ProfileBlock keyMap, IReadOnlySet<int> keys)
    {
        foreach (int key in ProfileBlock.MappableKeys)
        {
            if (keys.Contains(key))
            {
                keyMap.SetKeyMacro(key);
            }
            else if (keyMap.KeyIsMacro(key))
            {
                keyMap.ResetKey(key);
            }
        }
    }

    private sealed class Comparer : IEqualityComparer<Macro>
    {
        public static readonly Comparer Instance = new();

        public bool Equals(Macro? a, Macro? b)
        {
            return a is not null && b is not null && a.Key == b.Key && a.Trigger == b.Trigger && a.IntervalMs == b.IntervalMs
                && a.Name == b.Name && a.Actions.SequenceEqual(b.Actions);
        }

        public int GetHashCode(Macro macro)
        {
            return macro.Key;
        }
    }
}
