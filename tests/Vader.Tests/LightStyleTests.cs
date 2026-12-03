using Vader.Protocol;

namespace Vader.Tests;

public sealed class LightStyleTests
{
    private static readonly Rgb Red = new(255, 0, 0);
    private static readonly Rgb Blue = new(0, 0, 255);

    [Fact]
    public void Frames_are_written_as_mode_7_looping_all_ten_and_the_rest_of_the_block_is_kept()
    {
        byte[] logged = TestData.LoggedLights();
        Rgb[,] frames = LightStyles.Frames(LightStyle.Solid, [Blue], reverse: false);

        byte[] blob = Lights.WithFrames(logged, frames, brightness: 40, period: 7);

        Assert.Equal([0, 3, 0, 0, 9, 7, 40, 10, 7], blob[..9]);
        Assert.Equal(logged[9..20], blob[9..20]);
        Assert.Equal(frames, Lights.StoredFrames(blob));
        Assert.Equal(LightMode.StoredFrames, Lights.Parse(blob).Mode);
    }

    [Fact]
    public void Flow_moves_the_loop_one_led_a_frame_to_the_right_and_reverse_to_the_left()
    {
        Rgb[,] forward = LightStyles.Frames(LightStyle.Flow, [Red, Blue], reverse: false);
        Rgb[,] back = LightStyles.Frames(LightStyle.Flow, [Red, Blue], reverse: true);

        // LED 0 is the left end; what LED 0 shows in frame 0, LED 1 shows in frame 1.
        Assert.Equal(forward[0, 0], forward[1, 1]);
        Assert.Equal(back[0, 1], back[1, 0]);
        Assert.Equal(Red, forward[0, 0]);
        Assert.Equal(Blue, forward[0, 5]);
    }

    [Fact]
    public void Gradient_runs_from_the_first_colour_to_the_last_and_does_not_move()
    {
        Rgb[,] frames = LightStyles.Frames(LightStyle.Gradient, [Red, Blue], reverse: false);

        Assert.Equal(Red, frames[0, 0]);
        Assert.Equal(Blue, frames[0, 9]);
        Assert.Equal(frames[0, 4], frames[7, 4]);
    }

    [Fact]
    public void Breath_with_one_colour_rises_from_black_to_the_colour_and_falls_again()
    {
        Rgb[,] frames = LightStyles.Frames(LightStyle.Breath, [Red], reverse: false);

        Assert.Equal(Rgb.Black, frames[0, 3]);
        Assert.Equal(Red, frames[5, 3]);
        Assert.True(frames[8, 3].R < frames[6, 3].R);
    }

    [Fact]
    public void A_style_without_colours_is_refused_but_the_rainbow_needs_none()
    {
        Assert.Throws<ArgumentException>(() => LightStyles.Frames(LightStyle.Solid, [], reverse: false));
        Assert.Equal(new Rgb(255, 0, 0), LightStyles.Frames(LightStyle.Rainbow, [], reverse: false)[0, 0]);
    }
}
