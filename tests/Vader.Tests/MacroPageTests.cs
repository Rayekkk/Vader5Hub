using Vader.App.ViewModels;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.Tests;

public sealed class MacroPageTests
{
    private const int M1 = 18;

    [Fact]
    public void Nothing_reaches_the_pad_before_apply_and_apply_writes_the_macros_then_binds_the_key()
    {
        var (connection, shell, macros) = Open();

        macros.NewCommand.Execute(null);
        macros.AddStepCommand.Execute(null);

        Assert.True(macros.Dirty);
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);
        macros.ApplyCommand.Execute(null);

        MacroSet stored = MacroBlob.Parse(connection.Stored[BlockKind.Macros]);
        Macro macro = Assert.Single(stored.Macros);
        Assert.Equal((M1, MacroTrigger.Once), (macro.Key, macro.Trigger));
        Assert.Equal([new MacroAction(0, 4, MacroEvent.Press), new MacroAction(60, 4, MacroEvent.Release)], macro.Actions);
        Assert.True(new ProfileBlock(connection.Stored[BlockKind.Profile]).KeyIsMacro(M1));
        Assert.Equal([BlockKind.Macros, BlockKind.Profile], connection.Sent.Where(r => r.Kind == RequestKind.WriteBlock).Select(r => r.Block!.Value));
        Assert.False(macros.Dirty);
        Assert.Equal(macros.Texts.Saved, macros.Note);
    }

    [Fact]
    public void Deleting_a_macro_frees_its_key_in_the_key_map()
    {
        var (connection, shell, macros) = Open(withMacroOnM1: true);
        Assert.Equal("M1", Assert.Single(macros.Macros).KeyName);

        macros.DeleteCommand.Execute(null);
        macros.ApplyCommand.Execute(null);

        Assert.Empty(MacroBlob.Parse(connection.Stored[BlockKind.Macros]).Macros);
        var keys = new ProfileBlock(connection.Stored[BlockKind.Profile]);
        Assert.False(keys.KeyIsMacro(M1));
        Assert.Equal(M1, keys.KeyTarget(M1));
    }

    [Fact]
    public void A_recording_from_the_pad_becomes_the_selected_macros_steps()
    {
        var (connection, _, macros) = Open();
        macros.NewCommand.Execute(null);

        macros.ToggleRecordCommand.Execute(null);
        Assert.Equal((int)InputFeed.Full, connection.Sent.Last(r => r.Kind == RequestKind.WatchInput).Value);
        connection.Feed(At(0, PadButtons.None));
        connection.Feed(At(100, PadButtons.B));
        connection.Feed(At(140, PadButtons.None));
        macros.ToggleRecordCommand.Execute(null);

        Assert.Equal((int)InputFeed.Off, connection.Sent.Last(r => r.Kind == RequestKind.WatchInput).Value);
        StepItem step = Assert.Single(macros.Selected!.Steps);
        Assert.Equal(new MacroStep(StepKind.Hold, 5, 0, 40), step.Step);
    }

    [Fact]
    public void A_macro_the_pad_cannot_play_is_named_and_not_applied()
    {
        var (connection, _, macros) = Open();
        macros.NewCommand.Execute(null);
        macros.AddStepCommand.Execute(null);

        macros.Selected!.Steps[0].DelayMs = 9000;
        macros.ApplyCommand.Execute(null);

        Assert.Equal(macros.Texts.Problems[MacroProblem.StepTooLong], macros.Problem);
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.WriteBlock);
    }

    [Fact]
    public void Leaving_the_page_keeps_unapplied_edits_and_ends_a_recording()
    {
        var (connection, shell, macros) = Open();
        macros.NewCommand.Execute(null);
        macros.ToggleRecordCommand.Execute(null);

        shell.Page = ShellPage.Buttons;
        shell.Page = ShellPage.Macros;

        Assert.False(macros.Recording);
        Assert.Single(macros.Macros);
        Assert.True(macros.Dirty);
    }

    [Fact]
    public void A_refused_apply_keeps_the_draft_and_writes_no_key_map()
    {
        var (connection, _, macros) = Open();
        macros.NewCommand.Execute(null);
        macros.AddStepCommand.Execute(null);
        connection.NextWrites.Enqueue(ResultKind.Stale);

        macros.ApplyCommand.Execute(null);

        Assert.True(macros.Dirty);
        Assert.Single(macros.Macros);
        Assert.True(macros.Loaded);
        Assert.Empty(MacroBlob.Parse(connection.Stored[BlockKind.Macros]).Macros);
        Assert.DoesNotContain(connection.Sent, r => r is { Kind: RequestKind.WriteBlock, Block: BlockKind.Profile });
    }

    [Fact]
    public void A_key_map_write_that_fails_leaves_the_draft_unapplied()
    {
        var (connection, _, macros) = Open();
        macros.NewCommand.Execute(null);
        macros.AddStepCommand.Execute(null);
        connection.NextWrites.Enqueue(ResultKind.Ok);
        connection.NextWrites.Enqueue(ResultKind.Busy);

        macros.ApplyCommand.Execute(null);

        Assert.True(macros.Dirty);
        Assert.Equal(macros.Texts.NotBound, macros.Note);
    }

    // Byte 3 of the first macro's header is its trigger, byte 3 of its first action the event.
    [Theory]
    [InlineData(24 + 3, 0)]
    [InlineData(24 + 3, 9)]
    [InlineData(24 + 32 + 3, (int)MacroEvent.Hold)]
    public void Macros_the_editor_cannot_show_as_stored_are_left_alone(int index, int value)
    {
        var (connection, shell) = EditorTests.Open();
        byte[] blob = MacroBlob.Build(new MacroSet(MacroSet.FactoryVersion, [OnM1()]));
        blob[index] = (byte)value;
        connection.Stored[BlockKind.Macros] = blob;

        shell.Page = ShellPage.Macros;
        MacrosViewModel macros = shell.Editors.Macros;

        Assert.False(macros.Loaded);
        Assert.Empty(macros.Macros);
        Assert.Equal(macros.Texts.Unreadable, macros.Problem);
    }

    [Fact]
    public void A_key_that_leaves_macro_on_the_buttons_page_loses_its_macro_on_apply()
    {
        var (connection, shell, macros) = Open(withMacroOnM1: true);
        shell.Page = ShellPage.Buttons;

        shell.Editors.Buttons.Paddles.Single(r => r.Name == "M1").KindIndex = (int)KeyKind.Pad;
        shell.Page = ShellPage.Macros;

        Assert.Empty(macros.Macros);
        Assert.True(macros.Dirty);
        macros.ApplyCommand.Execute(null);
        Assert.Empty(MacroBlob.Parse(connection.Stored[BlockKind.Macros]).Macros);
    }

    [Fact]
    public void Applying_a_macro_removes_the_trays_key_on_that_key()
    {
        var (_, shell, macros) = Open();
        shell.Editors.Pc.Bind(1, M1, new Vader.Core.PcSide.PcBinding(M1, Vader.Core.PcSide.PcTarget.Key, 0x41));
        macros.NewCommand.Execute(null);
        macros.AddStepCommand.Execute(null);

        macros.ApplyCommand.Execute(null);

        Assert.Empty(shell.Editors.Pc.Profile(1).Bindings);
    }

    [Fact]
    public void A_recording_goes_to_the_macro_it_started_on()
    {
        var (connection, _, macros) = Open(withMacroOnM1: true);
        MacroItem first = macros.Macros[0];
        macros.NewCommand.Execute(null);
        MacroItem second = macros.Selected!;

        macros.ToggleRecordCommand.Execute(null);
        macros.Selected = first;
        connection.Feed(At(0, PadButtons.None));
        connection.Feed(At(100, PadButtons.B));
        connection.Feed(At(140, PadButtons.None));
        macros.ToggleRecordCommand.Execute(null);

        Assert.Single(second.Steps);
        Assert.Equal(2, MacroSteps.ActionCount(first.Steps.Select(s => s.Step)));
    }

    [Fact]
    public void A_macro_made_again_on_a_key_that_left_macro_stays_when_another_key_leaves()
    {
        const int m2 = 19;
        var (connection, shell) = EditorTests.Open();
        Macro onM2 = OnM1() with { Key = m2 };
        connection.Stored[BlockKind.Macros] = MacroBlob.Build(new MacroSet(MacroSet.FactoryVersion, [OnM1(), onM2]));
        var keys = new ProfileBlock(connection.Stored[BlockKind.Profile]);
        keys.SetKeyMacro(M1);
        keys.SetKeyMacro(m2);
        MacrosViewModel macros = shell.Editors.Macros;
        shell.Page = ShellPage.Buttons;
        KeyRow m1Row = shell.Editors.Buttons.Paddles.Single(r => r.Name == "M1");

        m1Row.KindIndex = (int)KeyKind.Pad;
        shell.Page = ShellPage.Macros;
        shell.Page = ShellPage.Buttons;
        m1Row.KindIndex = (int)KeyKind.Macro;
        shell.Page = ShellPage.Buttons;
        shell.Editors.Buttons.Paddles.Single(r => r.Name == "M2").KindIndex = (int)KeyKind.Pad;
        shell.Page = ShellPage.Macros;

        Assert.Equal([M1], macros.Macros.Select(m => (int)m.Key));
    }

    private static Macro OnM1()
    {
        return new Macro(M1, MacroTrigger.Once, 50, [new(0, 4, MacroEvent.Press), new(60, 4, MacroEvent.Release)]);
    }

    private static (FakeConnection, ShellViewModel, MacrosViewModel) Open(bool withMacroOnM1 = false)
    {
        var (connection, shell) = EditorTests.Open();
        Macro[] stored = withMacroOnM1 ? [OnM1()] : [];
        connection.Stored[BlockKind.Macros] = MacroBlob.Build(new MacroSet(MacroSet.FactoryVersion, stored));
        if (withMacroOnM1)
        {
            new ProfileBlock(connection.Stored[BlockKind.Profile]).SetKeyMacro(M1);
        }
        shell.Page = ShellPage.Macros;
        return (connection, shell, shell.Editors.Macros);
    }

    private static InputSnapshot At(int ms, PadButtons buttons)
    {
        return new InputSnapshot(new InputReport { Buttons = buttons }, 500, ms * 1000L, Paced: false);
    }
}
