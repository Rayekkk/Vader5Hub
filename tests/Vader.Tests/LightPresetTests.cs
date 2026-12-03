using System.Text;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.Tests;

public sealed class LightPresetTests
{
    [Fact]
    public void An_effect_survives_a_round_trip_and_a_damaged_entry_is_left_out()
    {
        Rgb[,] frames = LightStyles.Frames(LightStyle.Rainbow, [], reverse: false);
        var good = LightPreset.From("Tęcza", frames, 40, 6);
        var list = new LightPresetList([good, good with { Frames = ["XYZ"] }, good with { Name = " " }, good with { Period = 0 }]);

        LightPresetList read = LightPresetList.Parse(list.ToJson());

        Assert.Equal(frames, Assert.Single(read.Items).ToFrames());
        Assert.Equal(("Tęcza", 40, 6), (read.Items[0].Name, read.Items[0].Brightness, read.Items[0].Period));
        Assert.Empty(LightPresetList.Parse(Encoding.UTF8.GetBytes("{ nope")).Items);
    }

    [Fact]
    public void Saving_marks_the_effect_on_the_pad_and_a_change_on_that_profile_can_be_saved_back()
    {
        var store = new MemoryLightPresets();
        var (connection, shell) = EditorTests.Open(lights: new LightServices(store, new NoColorPicker()));
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;
        LightPresetsViewModel presets = lights.Presets;

        presets.SaveNewCommand.Execute(null);
        PresetItem saved = Assert.Single(presets.Items);
        Assert.Equal("Mój efekt 1", Assert.Single(store.Stored.Items).Name);
        Assert.True(saved.OnPad);
        Assert.True(saved.Renaming);

        lights.Custom.PaintCommand.Execute(lights.Custom.Frames[0].Cells[0]);
        Assert.False(saved.OnPad);
        Assert.True(saved.Edited);
        presets.SaveChangesCommand.Execute(saved);

        Assert.Equal(Lights.StoredFrames(connection.Stored[BlockKind.Lights]), store.Stored.Items[0].ToFrames());
        Assert.True(saved.OnPad);
        Assert.False(saved.Edited);
    }

    [Fact]
    public void Loading_writes_the_effect_as_stored_frames_and_deleting_removes_it_from_the_file()
    {
        Rgb[,] frames = LightStyles.Frames(LightStyle.Breath, [new Rgb(0, 0xFF, 0)], reverse: false);
        var store = new MemoryLightPresets(new LightPresetList([LightPreset.From("Zielony", frames, 70, 3)]));
        var (connection, shell) = EditorTests.Open(lights: new LightServices(store, new NoColorPicker()));
        shell.Page = ShellPage.Lights;
        LightPresetsViewModel presets = shell.Editors.Lights.Presets;
        PresetItem item = Assert.Single(presets.Items);
        Assert.False(item.OnPad);

        presets.LoadCommand.Execute(item);

        byte[] stored = connection.Stored[BlockKind.Lights];
        Assert.Equal((LightMode.StoredFrames, 70, 3), (Lights.Parse(stored).Mode, Lights.Parse(stored).Brightness, Lights.Parse(stored).Period));
        Assert.Equal(frames, Lights.StoredFrames(stored));
        Assert.True(item.OnPad);
        presets.RenameCommand.Execute(item);
        item.Name = "";
        presets.RenameCommand.Execute(item);
        Assert.Equal("Bez nazwy", store.Stored.Items[0].Name);
        presets.DeleteCommand.Execute(item);
        Assert.Empty(store.Stored.Items);
        Assert.True(presets.None);
    }

    [Fact]
    public void Loading_an_effect_made_from_a_pattern_shows_its_pattern_colours_and_direction_again()
    {
        var store = new MemoryLightPresets();
        var (connection, shell) = EditorTests.Open(lights: new LightServices(store, new NoColorPicker()));
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;
        CustomLightsViewModel custom = lights.Custom;
        custom.PatternIndex = 1;
        custom.Colours.AddCommand.Execute(null);
        custom.DirectionIndex = 1;
        Rgb[] colours = [.. custom.Colours.Colors.Select(c => c.Color)];
        lights.Presets.SaveNewCommand.Execute(null);
        Assert.Equal((1, true), (store.Stored.Items[0].Pattern, store.Stored.Items[0].Left));

        custom.PaintCommand.Execute(custom.Frames[0].Cells[0]);
        custom.Colours.RemoveCommand.Execute(null);
        Assert.Equal(0, custom.PatternIndex);
        lights.Presets.LoadCommand.Execute(lights.Presets.Items[0]);

        Assert.Equal((1, 1), (custom.PatternIndex, custom.DirectionIndex));
        Assert.Equal(colours, custom.Colours.Colors.Select(c => c.Color));
        Assert.Equal(LightStyles.Frames(LightStyle.Flow, colours, reverse: true), Lights.StoredFrames(connection.Stored[BlockKind.Lights]));
        Assert.True(lights.Presets.Items[0].OnPad);
    }

    [Fact]
    public void A_window_opened_on_a_saved_pattern_effect_shows_its_pattern_without_a_click()
    {
        Rgb[] colours = [new(0xFF, 0, 0), new(0, 0xFF, 0)];
        Rgb[,] frames = LightStyles.Frames(LightStyle.Flow, colours, reverse: false);
        var saved = LightPreset.From("Zielono-czerwony", frames, 30, 5) with { Pattern = 1, Colors = [.. colours.Select(LightPreset.Hex)] };
        var (connection, shell) = EditorTests.Open(lights: new LightServices(new MemoryLightPresets(new LightPresetList([saved])), new NoColorPicker()));
        connection.Stored[BlockKind.Lights] = Lights.WithFrames(TestData.LoggedLights(), frames, 30, 5);

        shell.Page = ShellPage.Lights;

        CustomLightsViewModel custom = shell.Editors.Lights.Custom;
        Assert.Equal(1, custom.PatternIndex);
        Assert.Equal(colours, custom.Colours.Colors.Select(c => c.Color));
        Assert.True(shell.Editors.Lights.Presets.Items[0].OnPad);
    }

    [Fact]
    public void A_pattern_that_cannot_be_shown_again_reads_as_hand_painted_with_its_frames()
    {
        var preset = LightPreset.From("Fala", LightStyles.Frames(LightStyle.Rainbow, [], reverse: false), 50, 4);
        var list = new LightPresetList([preset with { Pattern = 9, Colors = ["FF0000"], Left = true }, preset with { Pattern = 1, Colors = ["F00"] }]);

        LightPresetList read = LightPresetList.Parse(list.ToJson());

        Assert.All(read.Items, p => Assert.Equal((0, null, false), (p.Pattern, p.Colors, p.Left)));
        Assert.Equal(2, read.Items.Count);
    }
}
