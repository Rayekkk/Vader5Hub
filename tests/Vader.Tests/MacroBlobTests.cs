using Vader.Protocol;

namespace Vader.Tests;

public sealed class MacroBlobTests
{
    private const byte A = 4;
    private const byte B = 5;
    private const byte M1 = 0x12;
    private const byte M2 = 0x13;

    // M1 holds A for 60 ms once; M2 loops a combo with a left-stick flick while held.
    private static readonly MacroSet Example = new(MacroSet.FactoryVersion,
    [
        new Macro(M1, MacroTrigger.Once, 50, [new(0, A, MacroEvent.Press), new(60, A, MacroEvent.Release)]),
        new Macro(M2, MacroTrigger.WhileHeld, 100,
        [
            new(0, A, MacroEvent.Press), new(20, A, MacroEvent.Release), new(50, B, MacroEvent.Press),
            new(90, B, MacroEvent.Release), new(100, (byte)StickPosition.Up, MacroEvent.LeftStick),
            new(180, (byte)StickPosition.Center, MacroEvent.LeftStick),
        ], "combo"),
    ]);

    private const string ExampleHex =
        "000102000000" + "0A00" + "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF"
        + "120200013200" + "FFFFFFFFFFFF" + "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF"
        + "00000401" + "3C000400"
        + "130600026400" + "FFFFFFFFFFFF" + "636F6D626F" + "FFFFFFFFFFFFFFFFFFFFFFFFFFFFFF"
        + "00000401" + "14000400" + "32000501" + "5A000500" + "6400A102" + "B400A002";

    [Fact]
    public void The_documented_example_builds_to_its_bytes_and_reads_back_the_same()
    {
        byte[] blob = MacroBlob.Build(Example);

        Assert.Equal(MacroBlob.Length, blob.Length);
        Assert.Equal(ExampleHex, TestData.HexOf(blob.AsSpan(0, ExampleHex.Length / 2)));
        Assert.All(blob[(ExampleHex.Length / 2)..], b => Assert.Equal(0xFF, b));
        MacroSet read = MacroBlob.Parse(blob);
        Assert.Equal(Example.Version, read.Version);
        Assert.Equal(2, read.Macros.Count);
        for (int k = 0; k < 2; k++)
        {
            Assert.Equal(Example.Macros[k] with { Actions = [] }, read.Macros[k] with { Actions = [] });
            Assert.Equal(Example.Macros[k].Actions, read.Macros[k].Actions);
        }
    }

    [Theory]
    [InlineData("macro-read-profile0.txt", 0)]
    [InlineData("macros-slot1-cable.txt", 1)]
    public void The_owners_recorded_slots_hold_no_macros(string fixture, int slot)
    {
        byte[] blob = Blocks.Assemble(Blocks.Macros, TestData.Fixture(fixture), slot);

        MacroSet set = MacroBlob.Parse(blob);

        Assert.Equal(MacroSet.FactoryVersion, set.Version);
        Assert.Empty(set.Macros);
        // The backup of this blob must be writable back.
        Assert.True(MacroBlob.IsCanonical(blob));
        blob[^1] = 0;
        Assert.False(MacroBlob.IsCanonical(blob));
    }

    [Fact]
    public void An_offset_past_the_blob_skips_that_macro_instead_of_throwing()
    {
        byte[] blob = MacroBlob.Build(Example);
        blob[6] = 0xFF;
        blob[7] = 0xFF;

        MacroSet set = MacroBlob.Parse(blob);

        Assert.Single(set.Macros);
        Assert.Equal(M1, set.Macros[0].Key);
    }

    [Fact]
    public void A_name_is_cut_to_twenty_bytes_without_splitting_a_character()
    {
        var macro = new Macro(M1, MacroTrigger.Once, 0, [], "ąąąąąąąąąąą");

        MacroSet read = MacroBlob.Parse(MacroBlob.Build(new MacroSet(MacroSet.FactoryVersion, [macro])));

        Assert.Equal("ąąąąąąąąąą", read.Macros[0].Name);
    }

    [Fact]
    public void A_press_without_its_release_is_refused()
    {
        var open = new Macro(M1, MacroTrigger.Once, 0, [new(0, A, MacroEvent.Press)]);
        var twice = new Macro(M1, MacroTrigger.Once, 0, [new(0, A, MacroEvent.Press), new(5, A, MacroEvent.Press), new(9, A, MacroEvent.Release)]);

        Assert.Equal(MacroProblem.UnpairedPress, MacroLimits.Find(open));
        Assert.Equal(MacroProblem.UnpairedPress, MacroLimits.Find(twice));
        Assert.Throws<ArgumentException>(() => MacroBlob.Build(new MacroSet(MacroSet.FactoryVersion, [open])));
    }

    [Fact]
    public void Limits_follow_space_station()
    {
        MacroAction[] pair = [new(0, A, MacroEvent.Press), new(10, A, MacroEvent.Release)];
        var eleven = Enumerable.Range(0, 11).Select(k => new Macro((byte)k, MacroTrigger.Once, 0, pair)).ToArray();
        var longStep = new Macro(M1, MacroTrigger.Once, 0, [new(0, A, MacroEvent.Press), new(8001, A, MacroEvent.Release)]);
        var backwards = new Macro(M1, MacroTrigger.Once, 0, [new(10, A, MacroEvent.Press), new(5, A, MacroEvent.Release)]);
        var hold = new Macro(M1, MacroTrigger.Once, 0, [new(0, A, MacroEvent.Hold)]);

        Assert.Equal(MacroProblem.TooManyMacros, MacroLimits.Find(new MacroSet(0, eleven)));
        Assert.Equal(MacroProblem.TwoMacrosOnOneKey, MacroLimits.Find(new MacroSet(0, [eleven[0], eleven[0]])));
        Assert.Equal(MacroProblem.StepTooLong, MacroLimits.Find(longStep));
        Assert.Equal(MacroProblem.OutOfOrder, MacroLimits.Find(backwards));
        Assert.Equal(MacroProblem.UnknownAction, MacroLimits.Find(hold));
        Assert.Equal(MacroProblem.UnknownTrigger, MacroLimits.Find(eleven[0] with { Trigger = MacroTrigger.None }));
        Assert.Equal(MacroProblem.None, MacroLimits.Find(Example));
    }

    [Fact]
    public void A_built_blob_is_written_as_the_chunks_it_changes_and_anything_else_is_refused()
    {
        byte[] empty = Blocks.Assemble(Blocks.Macros, TestData.Fixture("macros-slot1-cable.txt"), 1);
        byte[] one = MacroBlob.Build(Example with { Macros = [Example.Macros[0]] });

        IReadOnlyList<byte[]> frames = BlockWrites.Changes(Blocks.Macros, 1, empty, one);

        // As for slot 0, here slot 1: one start over chunks 0..3, four packs.
        Assert.Equal("5AA5AD06010004", TestData.HexOf(frames[0].AsSpan(0, 7)));
        Assert.Equal(5, frames.Count);
        byte[] odd = (byte[])one.Clone();
        odd[100] = 0x00;
        Assert.Throws<ArgumentException>(() => BlockWrites.Changes(Blocks.Macros, 1, empty, odd));
    }
}
