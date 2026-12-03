using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// Turns the pad's full-rate input into macro actions the pad can play: presses and releases
// of keys 0..15 and the 8-way direction of each stick. Time starts at the first change; a key held when recording
// starts is ignored until pressed again, and whatever is still held at the end is released there.
public sealed class MacroRecorder
{
    // Half of a stick's travel counts as pushed in a direction.
    private const int StickThreshold = 16384;
    private const int PlayableKeys = 16;
    private const long MicrosPerMs = 1000;

    private readonly List<MacroAction> actions = [];
    private readonly HashSet<byte> down = [];
    private PadButtons heldAtStart;
    private bool primed;
    private long startUs;
    private long lastUs;
    private StickPosition left = StickPosition.Center;
    private StickPosition right = StickPosition.Center;

    public IReadOnlyList<MacroAction> Actions => actions;

    // True once the actions reach the per-macro limit or the longest time the pad stores.
    public bool Full { get; private set; }

    public void Add(InputSnapshot snapshot)
    {
        InputReport report = snapshot.Report;
        if (!primed)
        {
            primed = true;
            heldAtStart = report.Buttons;
            left = Direction(report.LeftX, report.LeftY);
            right = Direction(report.RightX, report.RightY);
            return;
        }
        lastUs = snapshot.AtUs;
        for (byte key = 0; key < PlayableKeys; key++)
        {
            Key(key, report.Buttons.HasFlag((PadButtons)(1u << key)));
        }
        Stick(ref left, Direction(report.LeftX, report.LeftY), MacroEvent.LeftStick);
        Stick(ref right, Direction(report.RightX, report.RightY), MacroEvent.RightStick);
    }

    // The recording with every held key released and both sticks back in the centre.
    public IReadOnlyList<MacroAction> Finish()
    {
        foreach (byte key in down.Order().ToList())
        {
            _ = down.Remove(key);
            _ = Record(key, MacroEvent.Release, opens: false);
        }
        Stick(ref left, StickPosition.Center, MacroEvent.LeftStick);
        Stick(ref right, StickPosition.Center, MacroEvent.RightStick);
        return actions;
    }

    // Stick positions A1..A8 run clockwise from up. Positive Y is up, as in XInput.
    // shortcut: the Y sign is not yet checked against the pad's EF stream; flip here if a recorded "up" plays down.
    public static StickPosition Direction(short x, short y)
    {
        if ((long)x * x + (long)y * y < (long)StickThreshold * StickThreshold)
        {
            return StickPosition.Center;
        }
        double clockwiseFromUp = Math.Atan2(x, y) * 180 / Math.PI;
        int sector = (int)Math.Round((clockwiseFromUp + 360) % 360 / 45) % 8;
        return (StickPosition)((int)StickPosition.Up + sector);
    }

    private void Key(byte key, bool pressed)
    {
        var flag = (PadButtons)(1u << key);
        if (!pressed)
        {
            heldAtStart &= ~flag;
            if (down.Remove(key))
            {
                _ = Record(key, MacroEvent.Release, opens: false);
            }
            return;
        }
        if (!heldAtStart.HasFlag(flag) && down.Add(key) && !Record(key, MacroEvent.Press, opens: true))
        {
            _ = down.Remove(key);
        }
    }

    private void Stick(ref StickPosition shown, StickPosition now, MacroEvent stick)
    {
        if (now == shown)
        {
            return;
        }
        StickPosition was = shown;
        shown = now;
        // Only a return to the centre closes; a move to another direction still needs its own return.
        if (!Record((byte)now, stick, opens: now != StickPosition.Center))
        {
            shown = was;
        }
    }

    // An action that opens something (a press, a stick leaving the centre) needs room for what closes it too, so a
    // full recording still ends with every key released.
    private bool Record(byte key, MacroEvent action, bool opens)
    {
        int open = down.Count + (left == StickPosition.Center ? 0 : 1) + (right == StickPosition.Center ? 0 : 1);
        int previous = actions.Count == 0 ? 0 : actions[^1].AtMs;
        if (opens && (Full || actions.Count + 1 + open > MacroLimits.MaxActionsPerMacro || previous >= MacroLimits.MaxLengthMs - MacroLimits.MaxStepMs))
        {
            Full = true;
            return false;
        }
        if (actions.Count == 0)
        {
            startUs = lastUs;
        }
        // Space Station clamps a recorded pause to the longest step it stores. The service's clock restarts with its
        // input watch, so time can go back; closing actions after the last opening one stop at the longest macro.
        long pause = Math.Clamp((lastUs - startUs) / MicrosPerMs - previous, 0, MacroLimits.MaxStepMs);
        int at = (int)Math.Min(previous + pause, MacroLimits.MaxLengthMs);
        startUs = lastUs - at * MicrosPerMs;
        actions.Add(new MacroAction(at, key, action));
        return true;
    }
}
