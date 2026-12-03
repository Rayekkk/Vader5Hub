using Vader.App.ViewModels;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Tests;

public sealed class MacroEditingTests
{
    private const byte A = 4;
    private const byte B = 5;

    [Fact]
    public void A_press_and_its_release_read_as_one_hold_step_and_write_back_the_same_actions()
    {
        MacroAction[] actions =
        [
            new(0, A, MacroEvent.Press), new(20, A, MacroEvent.Release), new(50, B, MacroEvent.Press),
            new(90, B, MacroEvent.Release), new(100, (byte)StickPosition.Up, MacroEvent.LeftStick),
            new(180, (byte)StickPosition.Center, MacroEvent.LeftStick),
        ];

        IReadOnlyList<MacroStep> steps = MacroSteps.FromActions(actions);

        Assert.Equal(
        [
            new MacroStep(StepKind.Hold, A, 0, 20), new MacroStep(StepKind.Hold, B, 30, 40),
            new MacroStep(StepKind.LeftStick, (byte)StickPosition.Up, 10), new MacroStep(StepKind.LeftStick, (byte)StickPosition.Center, 80),
        ], steps);
        Assert.Equal(actions, MacroSteps.ToActions(steps));
        Assert.Equal(6, MacroSteps.ActionCount(steps));
        Assert.Equal(180, MacroSteps.LengthMs(steps));
    }

    [Fact]
    public void Overlapping_presses_stay_separate_steps()
    {
        MacroAction[] actions = [new(0, A, MacroEvent.Press), new(10, B, MacroEvent.Press), new(30, A, MacroEvent.Release), new(35, B, MacroEvent.Release)];

        IReadOnlyList<MacroStep> steps = MacroSteps.FromActions(actions);

        Assert.Equal([StepKind.Press, StepKind.Press, StepKind.Release, StepKind.Release], steps.Select(s => s.Kind));
        Assert.Equal(actions, MacroSteps.ToActions(steps));
    }

    [Fact]
    public void Recording_starts_at_the_first_change_ignores_keys_held_before_and_releases_what_is_still_held()
    {
        var recorder = new MacroRecorder();
        recorder.Add(At(0, PadButtons.X));
        recorder.Add(At(5, PadButtons.X | PadButtons.A));
        recorder.Add(At(65, PadButtons.X));
        recorder.Add(At(80, PadButtons.None));
        recorder.Add(At(100, PadButtons.B));
        recorder.Add(At(130, PadButtons.B, leftY: 30000));

        IReadOnlyList<MacroAction> actions = recorder.Finish();

        Assert.Equal(
        [
            new MacroAction(0, A, MacroEvent.Press), new MacroAction(60, A, MacroEvent.Release),
            new MacroAction(95, B, MacroEvent.Press), new MacroAction(125, (byte)StickPosition.Up, MacroEvent.LeftStick),
            new MacroAction(125, B, MacroEvent.Release), new MacroAction(125, (byte)StickPosition.Center, MacroEvent.LeftStick),
        ], actions);
        Assert.Equal(MacroProblem.None, MacroLimits.Find(new Macro(18, MacroTrigger.Once, 0, actions)));
    }

    [Fact]
    public void A_long_pause_is_cut_to_the_longest_step_and_paddles_are_not_recorded()
    {
        var recorder = new MacroRecorder();
        recorder.Add(At(0, PadButtons.None));
        recorder.Add(At(10, PadButtons.A | PadButtons.M1));
        recorder.Add(At(20_000, PadButtons.None));

        Assert.Equal([new MacroAction(0, A, MacroEvent.Press), new MacroAction(8000, A, MacroEvent.Release)], recorder.Finish());
    }

    [Fact]
    public void A_full_recording_keeps_room_to_release_every_held_key()
    {
        var recorder = new MacroRecorder();
        recorder.Add(At(0, PadButtons.None));
        for (int i = 0; i < 40; i++)
        {
            recorder.Add(At(10 + 20 * i, PadButtons.A));
            recorder.Add(At(20 + 20 * i, PadButtons.A | PadButtons.B));
        }

        IReadOnlyList<MacroAction> actions = recorder.Finish();

        Assert.True(recorder.Full);
        Assert.True(actions.Count <= MacroLimits.MaxActionsPerMacro);
        Assert.Equal(MacroProblem.None, MacroLimits.Find(new Macro(18, MacroTrigger.Once, 0, actions)));
    }

    [Fact]
    public void A_stick_turning_between_directions_keeps_room_to_return_to_the_centre()
    {
        var recorder = new MacroRecorder();
        recorder.Add(At(0, PadButtons.None));
        for (int i = 0; i < 100; i++)
        {
            recorder.Add(At(10 + 10 * i, PadButtons.None, leftY: 30000, leftX: (short)(i % 2 == 0 ? 0 : 30000)));
        }

        IReadOnlyList<MacroAction> actions = recorder.Finish();

        Assert.True(recorder.Full);
        Assert.Equal(MacroProblem.None, MacroLimits.Find(new Macro(18, MacroTrigger.Once, 0, actions)));
        Assert.Equal((byte)StickPosition.Center, actions[^1].Key);
    }

    [Fact]
    public void Time_that_goes_back_and_releases_past_the_longest_macro_stay_playable()
    {
        var recorder = new MacroRecorder();
        recorder.Add(At(0, PadButtons.None));
        recorder.Add(At(10, PadButtons.A));
        recorder.Add(At(5, PadButtons.A | PadButtons.B));
        for (int ms = 8000; ms < 70_000; ms += 8000)
        {
            recorder.Add(At(ms, PadButtons.A | PadButtons.B, leftY: (short)(ms / 8000 % 2 == 0 ? 0 : 30000)));
        }
        recorder.Add(At(200_000, PadButtons.None));

        IReadOnlyList<MacroAction> actions = recorder.Finish();

        Assert.Equal(MacroProblem.None, MacroLimits.Find(new Macro(18, MacroTrigger.Once, 0, actions)));
    }

    [Theory]
    [InlineData(0, 30000, StickPosition.Up)]
    [InlineData(30000, 30000, StickPosition.UpRight)]
    [InlineData(30000, 0, StickPosition.Right)]
    [InlineData(0, -30000, StickPosition.Down)]
    [InlineData(-30000, 0, StickPosition.Left)]
    [InlineData(-30000, 30000, StickPosition.UpLeft)]
    [InlineData(8000, 8000, StickPosition.Center)]
    public void Stick_directions_run_clockwise_from_up(short x, short y, StickPosition expected)
    {
        Assert.Equal(expected, MacroRecorder.Direction(x, y));
    }

    private static InputSnapshot At(int ms, PadButtons buttons, short leftY = 0, short leftX = 0)
    {
        return new InputSnapshot(new InputReport { Buttons = buttons, LeftX = leftX, LeftY = leftY }, 500, ms * 1000L, Paced: false);
    }
}
