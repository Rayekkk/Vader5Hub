namespace Vader.Protocol;

// The limits Space Station keeps for protocol 3.2. The firmware's own limits are not known, so nothing
// outside these is ever written.
public static class MacroLimits
{
    public const int MaxMacros = 10;
    public const int MaxActions = 256;
    public const int MaxActionsPerMacro = 64;
    public const int MaxStepMs = 8000;
    public const int MaxIntervalMs = 8000;
    // Times are u16 milliseconds from the macro's start.
    public const int MaxLengthMs = ushort.MaxValue;
    // The key map has 32 entries; buttons a macro can press are 0..15.
    private const int KeyCount = 32;
    private const int PressableKeys = 16;

    public static MacroProblem Find(MacroSet set)
    {
        if (set.Macros.Count > MaxMacros)
        {
            return MacroProblem.TooManyMacros;
        }
        if (set.Macros.Sum(m => m.Actions.Count) > MaxActions)
        {
            return MacroProblem.TooManyActions;
        }
        if (set.Macros.DistinctBy(m => m.Key).Count() != set.Macros.Count)
        {
            return MacroProblem.TwoMacrosOnOneKey;
        }
        return set.Macros.Select(Find).FirstOrDefault(p => p != MacroProblem.None);
    }

    public static MacroProblem Find(Macro macro)
    {
        if (macro.Key >= KeyCount || macro.Trigger is not (MacroTrigger.Once or MacroTrigger.WhileHeld or MacroTrigger.Toggle))
        {
            return MacroProblem.UnknownTrigger;
        }
        if (macro.IntervalMs is < 0 or > MaxIntervalMs)
        {
            return MacroProblem.IntervalOutOfRange;
        }
        if (macro.Actions.Count > MaxActionsPerMacro)
        {
            return MacroProblem.TooManyActions;
        }
        if (macro.Actions.Any(a => !Known(a)))
        {
            return MacroProblem.UnknownAction;
        }
        MacroProblem timing = Timing(macro.Actions);
        return timing != MacroProblem.None ? timing : Pairing(macro.Actions);
    }

    private static bool Known(MacroAction action)
    {
        return action.Event switch
        {
            MacroEvent.Press or MacroEvent.Release => action.Key < PressableKeys,
            MacroEvent.LeftStick or MacroEvent.RightStick => Enum.IsDefined((StickPosition)action.Key),
            _ => false,
        };
    }

    private static MacroProblem Timing(IReadOnlyList<MacroAction> actions)
    {
        int previous = 0;
        foreach (MacroAction action in actions)
        {
            if (action.AtMs < previous)
            {
                return MacroProblem.OutOfOrder;
            }
            if (action.AtMs - previous > MaxStepMs)
            {
                return MacroProblem.StepTooLong;
            }
            if (action.AtMs > MaxLengthMs)
            {
                return MacroProblem.TooLong;
            }
            previous = action.AtMs;
        }
        return MacroProblem.None;
    }

    // Space Station refuses a macro that leaves a button pressed or presses it twice without a release.
    private static MacroProblem Pairing(IReadOnlyList<MacroAction> actions)
    {
        var down = new HashSet<byte>();
        foreach (MacroAction action in actions.Where(a => a.Event is MacroEvent.Press or MacroEvent.Release))
        {
            bool changed = action.Event == MacroEvent.Press ? down.Add(action.Key) : down.Remove(action.Key);
            if (!changed)
            {
                return MacroProblem.UnpairedPress;
            }
        }
        return down.Count == 0 ? MacroProblem.None : MacroProblem.UnpairedPress;
    }
}
