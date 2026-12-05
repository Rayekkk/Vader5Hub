using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.Tests;

public sealed class DockEffectsTests
{
    private static readonly Rgb Purple = new(195, 32, 230);
    private static readonly Rgb Cyan = new(22, 230, 249);

    [Theory]
    [InlineData(DockMode.DiagonalFlow, 50)]
    [InlineData(DockMode.Gradient, 50)]
    [InlineData(DockMode.WaveGradient, 50)]
    [InlineData(DockMode.Rainbow, 50)]
    [InlineData(DockMode.Pulse, 50)]
    [InlineData(DockMode.Off, 1)]
    [InlineData(DockMode.Solid, 1)]
    public void Moving_effects_have_one_cycle_of_50_frames_and_still_ones_a_single_frame(DockMode mode, int frames)
    {
        var result = DockEffects.Frames(mode, [Purple, Cyan], DockDirection.Right);

        Assert.Equal(frames, result.Count);
        Assert.All(result, f => Assert.Equal(DockLayout.Count, f.Length));
    }

    [Fact]
    public void Breathing_a_full_channel_fades_in_20_steps_and_back_without_repeating_its_ends()
    {
        var frames = DockEffects.Frames(DockMode.Breathing, [new Rgb(0, 0, 255)], DockDirection.None);

        Assert.Equal(40, frames.Count);
        Assert.Equal(new Rgb(0, 0, 255), frames[0][0]);
        Assert.Equal(new Rgb(0, 0, 249), frames[1][0]);
        Assert.Equal(Rgb.Black, frames[20][0]);
        Assert.Equal(frames[1][0], frames[39][0]);
    }

    [Fact]
    public void The_solid_gradient_starts_red_and_moves_through_the_hues()
    {
        var frames = DockEffects.Frames(DockMode.Gradient, [], DockDirection.None);

        Assert.Equal(new Rgb(255, 0, 0), frames[0][0]);
        Assert.All(frames[0], c => Assert.Equal(frames[0][0], c));
        Assert.Equal(new Rgb(0, 255, 255), frames[25][100]);
    }

    [Fact]
    public void The_wave_runs_from_the_first_colour_on_the_start_side_to_the_second_on_the_far_side()
    {
        var right = DockEffects.Frames(DockMode.WaveGradient, [Purple, Cyan], DockDirection.Right);
        var left = DockEffects.Frames(DockMode.WaveGradient, [Purple, Cyan], DockDirection.Left);
        // At the crest of the wave the colour is unscaled. Flowing left, the start side is the right end.
        var leftEndFlowingRight = right.Select(f => f[0]).MaxBy(c => c.R + c.G + c.B);
        var leftEndFlowingLeft = left.Select(f => f[0]).MaxBy(c => c.R + c.G + c.B);
        Assert.InRange(leftEndFlowingRight.R, Purple.R - 3, Purple.R);
        Assert.InRange(leftEndFlowingLeft.R, Cyan.R - 3, Cyan.R);
    }

    [Fact]
    public void The_pulse_dims_the_colour_by_distance_and_never_brightens_it()
    {
        var frames = DockEffects.Frames(DockMode.Pulse, [Purple], DockDirection.None);

        Assert.All(frames.SelectMany(f => f), c => Assert.True(c.R <= Purple.R && c.G <= Purple.G && c.B <= Purple.B));
        Assert.Contains(frames.SelectMany(f => f), c => c == Purple);
    }
}
