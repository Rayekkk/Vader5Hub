using Vader.App.ViewModels;
using Vader.Protocol;

namespace Vader.Tests;

public sealed class LightEditorTests
{
    private const int Rainbow = 0;
    private const int Breath = 1;
    private const int Gradient = 2;
    private const int Solid = 3;
    private const int Off = 4;
    private const int Custom = 5;
    private static readonly Rgb Red = new(0xFF, 0x00, 0x00);

    [Fact]
    public void The_factory_rainbow_shows_as_custom_frames_and_plays_on_the_pad_graphic_dimmed()
    {
        var (_, shell) = EditorTests.Open();
        LightsViewModel lights = shell.Editors.Lights;
        LightPreview preview = shell.Editors.Preview;

        Assert.True(lights.Loaded);
        Assert.Equal(Custom, lights.EffectIndex);
        Assert.Equal((20, 4), (lights.Brightness, lights.Period));
        Assert.NotNull(preview.Strip);
        Rgb[] first = preview.Strip;
        preview.Tick();
        Assert.NotEqual(first, preview.Strip);
        // A step lasts 100 ms × period.
        Assert.Equal(TimeSpan.FromMilliseconds(400), preview.Interval);
    }

    [Fact]
    public void Flydigi_effects_are_written_in_the_pads_own_modes_as_space_station_writes_them()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;

        lights.EffectIndex = Rainbow;
        Assert.Equal(Lights.Build(TestData.LoggedLights(), new LightSettings(LightMode.Flow, 20, 4, [])), connection.Stored[BlockKind.Lights]);
        lights.EffectIndex = Breath;
        Assert.Equal(LightMode.Breath, Lights.Parse(connection.Stored[BlockKind.Lights]).Mode);
        Assert.Equal(lights.Colours.Colors.Select(c => c.Color), Lights.Parse(connection.Stored[BlockKind.Lights]).Colors);
        Assert.True(lights.UsesTempo);
        Assert.False(lights.IsCustom);
    }

    [Fact]
    public void Solid_is_one_colour_picked_from_the_swatches_with_no_tempo_and_keeps_the_tempo_for_the_next_effect()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;

        lights.EffectIndex = Solid;
        lights.Colours.SetCommand.Execute(lights.Colours.Swatches[0]);

        LightSettings stored = Lights.Parse(connection.Stored[BlockKind.Lights]);
        Assert.Equal((LightMode.On, Red), (stored.Mode, stored.Colors.Single()));
        Assert.True(lights.Colours.Swatches[0].Selected);
        Assert.False(lights.UsesTempo);
        Assert.False(lights.Colours.UsesList);
        Assert.True(lights.Colours.UsesColor);
        // On stores period 1 (Lights.Build), which must not become the next effect's tempo.
        Assert.Equal(4, lights.Period);
        lights.EffectIndex = Breath;
        Assert.Equal(4, Lights.Parse(connection.Stored[BlockKind.Lights]).Period);
    }

    [Fact]
    public void Gradient_keeps_at_least_two_colours_and_breath_takes_up_to_five()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;
        lights.EffectIndex = Solid;

        lights.EffectIndex = Gradient;
        Assert.Equal(2, Lights.Parse(connection.Stored[BlockKind.Lights]).Colors.Count);
        lights.Colours.RemoveCommand.Execute(null);
        Assert.Equal(2, lights.Colours.Colors.Count);

        lights.EffectIndex = Breath;
        for (int i = 0; i < 5; i++)
        {
            lights.Colours.AddCommand.Execute(null);
        }
        Assert.Equal(Lights.MaxColors, Lights.Parse(connection.Stored[BlockKind.Lights]).Colors.Count);
        lights.Colours.RemoveCommand.Execute(null);
        Assert.Equal(4, Lights.Parse(connection.Stored[BlockKind.Lights]).Colors.Count);
    }

    [Fact]
    public void Painting_one_led_changes_only_that_led()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        CustomLightsViewModel custom = shell.Editors.Lights.Custom;
        byte[] before = connection.Stored[BlockKind.Lights];

        custom.PaintCommand.Execute(custom.Frames[2].Cells[7]);

        byte[] after = connection.Stored[BlockKind.Lights];
        // LED 7 of frame 2 is bytes 101..103; the rainbow's own green there may already be 0.
        Assert.All(TestData.Changed(before, after), i => Assert.InRange(i, 20 + 30 * 2 + 3 * 7, 20 + 30 * 2 + 3 * 7 + 2));
        Assert.Equal(Red, Lights.StoredFrames(after)[2, 7]);
        Assert.True(custom.Frames[2].Selected);
    }

    [Fact]
    public void Custom_starts_from_the_strip_as_it_lit_so_a_solid_colour_from_space_station_stays_lit_around_the_paint()
    {
        var (connection, shell) = EditorTests.Open();
        var blue = new Rgb(0, 0, 0xFF);
        connection.Stored[BlockKind.Lights] = Lights.Build(TestData.LoggedLights(), new LightSettings(LightMode.On, 50, 4, [blue]));
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;
        Assert.Equal(Solid, lights.EffectIndex);

        lights.EffectIndex = Custom;
        lights.Custom.PaintCommand.Execute(lights.Custom.Frames[0].Cells[0]);

        Rgb[,] frames = Lights.StoredFrames(connection.Stored[BlockKind.Lights]);
        Assert.Equal(LightMode.StoredFrames, Lights.Parse(connection.Stored[BlockKind.Lights]).Mode);
        Assert.Equal(Red, frames[0, 0]);
        Assert.Equal(blue, frames[0, 1]);
        Assert.Equal(blue, frames[6, 2]);
    }

    [Fact]
    public void A_colour_flow_is_set_without_painting_and_painting_over_it_stops_it_recalculating()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        CustomLightsViewModel custom = shell.Editors.Lights.Custom;
        LightColorsViewModel colours = custom.Colours;

        custom.PatternIndex = 1;
        colours.AddCommand.Execute(null);
        colours.SetCommand.Execute(colours.Swatches[0]);
        Rgb[] chosen = [.. colours.Colors.Select(c => c.Color)];
        Assert.Equal(3, chosen.Length);
        Assert.Equal(Red, chosen[2]);
        Assert.Equal(LightStyles.Frames(LightStyle.Flow, chosen, reverse: false), Lights.StoredFrames(connection.Stored[BlockKind.Lights]));
        custom.DirectionIndex = 1;
        Assert.Equal(LightStyles.Frames(LightStyle.Flow, chosen, reverse: true), Lights.StoredFrames(connection.Stored[BlockKind.Lights]));
        Assert.True(custom.UsesDirection);
        Assert.True(colours.UsesList);

        custom.PaintCommand.Execute(custom.Frames[0].Cells[0]);
        Assert.Equal(0, custom.PatternIndex);
        Assert.False(colours.UsesList);
        byte[] painted = connection.Stored[BlockKind.Lights];
        custom.DirectionIndex = 0;
        Assert.Equal(painted, connection.Stored[BlockKind.Lights]);
    }

    [Fact]
    public void A_frame_is_copied_over_the_next_one_and_clear_darkens_every_frame()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        CustomLightsViewModel custom = shell.Editors.Lights.Custom;
        Rgb[,] before = Lights.StoredFrames(connection.Stored[BlockKind.Lights]);

        custom.SelectFrameCommand.Execute(custom.Frames[9]);
        custom.CopyFrameCommand.Execute(null);
        Rgb[,] frames = Lights.StoredFrames(connection.Stored[BlockKind.Lights]);
        Assert.Equal(before[9, 3], frames[0, 3]);
        Assert.Equal(before[5, 3], frames[5, 3]);
        Assert.True(custom.Frames[0].Selected);

        custom.ClearCommand.Execute(null);
        Assert.All(Lights.StoredFrames(connection.Stored[BlockKind.Lights]).Cast<Rgb>(), led => Assert.Equal(Rgb.Black, led));
    }

    [Fact]
    public void Brightness_alone_changes_only_its_byte_and_off_darkens_the_pad_graphic_completely()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;
        byte[] before = connection.Stored[BlockKind.Lights];

        lights.Brightness = 60;
        Assert.Equal([6], TestData.Changed(before, connection.Stored[BlockKind.Lights]));

        lights.EffectIndex = Off;
        Assert.Equal(LightMode.Off, Lights.Parse(connection.Stored[BlockKind.Lights]).Mode);
        Assert.All(shell.Editors.Preview.Strip!, led => Assert.Equal(Rgb.Black, led));
        Assert.False(lights.UsesBrightness);
    }

    [Fact]
    public void The_tempo_slider_stops_only_at_stored_periods_and_shows_the_time_of_one_round()
    {
        var (connection, shell) = EditorTests.Open();
        shell.Page = ShellPage.Lights;
        LightsViewModel lights = shell.Editors.Lights;
        // The sample's period 4 over 10 frames: a round of 4 s, the stop third from the fast end.
        Assert.Equal((10, "4 s"), (lights.TempoIndex, lights.LoopTime));

        lights.TempoIndex = (int)LightsViewModel.TempoMax;
        Assert.Equal(1, Lights.Parse(connection.Stored[BlockKind.Lights]).Period);
        lights.TempoIndex = 0;
        Assert.Equal(100, Lights.Parse(connection.Stored[BlockKind.Lights]).Period);
        Assert.Equal("100 s", lights.LoopTime);
        // A period between two stops (one Space Station wrote) shows at the nearest stop with its own time.
        lights.Period = 7;
        Assert.Equal((7, "7 s"), (lights.TempoIndex, lights.LoopTime));
    }
}
