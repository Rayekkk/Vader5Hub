using Vader.Protocol;

namespace Vader.App.ViewModels;

public enum StepKind
{
    // A button pressed and released: two actions on the pad.
    Hold,
    Press,
    Release,
    LeftStick,
    RightStick,
}

// One row of the macro editor. DelayMs counts from the end of the previous step; a Hold lasts HoldMs.
public sealed record MacroStep(StepKind Kind, byte Key, int DelayMs, int HoldMs = 0);

// Space Station's editor model: a Press directly followed by the same key's Release is one
// Hold step; everything else is one action per step.
public static class MacroSteps
{
    public const int DefaultDelayMs = 20;
    public const int DefaultHoldMs = 60;

    public static IReadOnlyList<MacroStep> FromActions(IReadOnlyList<MacroAction> actions)
    {
        var steps = new List<MacroStep>();
        int previous = 0;
        for (int i = 0; i < actions.Count; i++)
        {
            MacroAction action = actions[i];
            int delay = action.AtMs - previous;
            if (action.Event == MacroEvent.Press && i + 1 < actions.Count && actions[i + 1] is { Event: MacroEvent.Release } next && next.Key == action.Key)
            {
                steps.Add(new MacroStep(StepKind.Hold, action.Key, delay, next.AtMs - action.AtMs));
                previous = next.AtMs;
                i++;
                continue;
            }
            steps.Add(new MacroStep(KindOf(action.Event), action.Key, delay));
            previous = action.AtMs;
        }
        return steps;
    }

    public static IReadOnlyList<MacroAction> ToActions(IEnumerable<MacroStep> steps)
    {
        var actions = new List<MacroAction>();
        int at = 0;
        foreach (MacroStep step in steps)
        {
            at += step.DelayMs;
            if (step.Kind == StepKind.Hold)
            {
                actions.Add(new MacroAction(at, step.Key, MacroEvent.Press));
                at += step.HoldMs;
                actions.Add(new MacroAction(at, step.Key, MacroEvent.Release));
                continue;
            }
            actions.Add(new MacroAction(at, step.Key, EventOf(step.Kind)));
        }
        return actions;
    }

    // How many of the pad's action places the steps take.
    public static int ActionCount(IEnumerable<MacroStep> steps)
    {
        return steps.Sum(s => s.Kind == StepKind.Hold ? 2 : 1);
    }

    public static int LengthMs(IEnumerable<MacroStep> steps)
    {
        return steps.Sum(s => s.DelayMs + s.HoldMs);
    }

    private static StepKind KindOf(MacroEvent action)
    {
        return action switch
        {
            MacroEvent.Press => StepKind.Press,
            MacroEvent.Release => StepKind.Release,
            MacroEvent.LeftStick => StepKind.LeftStick,
            MacroEvent.RightStick => StepKind.RightStick,
            // Never written by Space Station; shown as a press so the macro stays readable.
            _ => StepKind.Press,
        };
    }

    private static MacroEvent EventOf(StepKind kind)
    {
        return kind switch
        {
            StepKind.Release => MacroEvent.Release,
            StepKind.LeftStick => MacroEvent.LeftStick,
            StepKind.RightStick => MacroEvent.RightStick,
            _ => MacroEvent.Press,
        };
    }
}
