using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class LightTests
{
    private static readonly Rgb Orange = new(0xFF, 0x50, 0x05);

    [Fact]
    public void The_factory_block_plays_its_stored_frames()
    {
        var factory = Lights.Parse(LoggedLights());
        Assert.Equal(LightMode.StoredFrames, factory.Mode);
        Assert.Equal(20, factory.Brightness);
    }

    [Fact]
    public void On_and_gradient_are_built_as_Space_Station_logged_them()
    {
        var factory = LoggedLights();
        // Logged 15:47:20.
        var on = Lights.Build(factory, new LightSettings(LightMode.On, 30, 9, [Rgb.Parse("FF5005")!.Value]));
        Assert.Equal("0003000000011E0A0500", HexOf(on.AsSpan(0, 10)));
        Assert.Equal(string.Concat(Enumerable.Repeat("FF5005", 10)), HexOf(on.AsSpan(20, 30)));
        Assert.All(on[50..], b => Assert.Equal(0, b));
        Assert.All(on[10..20], b => Assert.Equal(0xFF, b));

        // Logged 19:51:16.
        var gradient = Lights.Build(factory, new LightSettings(LightMode.Gradient, 50, 15, [new(0, 0, 0x64), new(0x64, 0, 0), new(0, 0x64, 0)]));
        Assert.Equal("00030000020F320A0300", HexOf(gradient.AsSpan(0, 10)));
        Assert.Equal("006400", HexOf(gradient.AsSpan(20 + 60, 3)));
        Assert.All(gradient[110..], b => Assert.Equal(0, b));
        var settings = Lights.Parse(gradient);
        Assert.Equal(LightMode.Gradient, settings.Mode);
        Assert.Equal(3, settings.Colors.Count);
        Assert.Equal("#640000", settings.Colors[1].ToString());

        // From the gradient, switching to On rewrites chunks 0..5 as one run, as in the logged stream.
        var commands = BlockWrites.Changes(Blocks.Lights, 0, gradient, on);
        Assert.Equal("5AA5A80600000614C8", HexOf(commands[0].AsSpan(0, 9)));
        Assert.Equal("5AA5A917000003000000011E0A0500", HexOf(commands[1].AsSpan(0, 15)));
        Assert.Equal(7, commands.Count);
        Assert.Equal("C5", HexOf(commands[6].AsSpan(25, 1)));
    }

    [Fact]
    public void Flow_breath_and_off_are_built_as_Space_Station_builds_them()
    {
        var factory = LoggedLights();
        var flow = Lights.Build(factory, new LightSettings(LightMode.Flow, 20, 4, []));
        // Loop end 9, the last frame.
        Assert.Equal("00030000090414" + "0A0100", HexOf(flow.AsSpan(0, 10)));
        Assert.Equal("008080", HexOf(flow.AsSpan(20, 3)));

        var breath = Lights.Build(factory, new LightSettings(LightMode.Breath, 50, 15, [new(1, 2, 3), new(4, 5, 6)]));
        Assert.Equal(3, breath[4]);
        Assert.Equal("010203", HexOf(breath.AsSpan(20, 3)));
        Assert.All(breath[50..80], b => Assert.Equal(0, b));
        Assert.Equal("040506", HexOf(breath.AsSpan(80, 3)));
        Assert.Equal(2, Lights.Parse(breath).Colors.Count);

        var off = Lights.Build(factory, new LightSettings(LightMode.Off, 50, 1, []));
        Assert.All(off[20..], b => Assert.Equal(0, b));
    }

    [Fact]
    public void Settings_outside_what_Space_Station_offers_are_refused()
    {
        var factory = LoggedLights();
        // Gradient needs two colours.
        Assert.Throws<ArgumentException>(() => Lights.Build(factory, new LightSettings(LightMode.Gradient, 50, 15, [new(1, 1, 1)])));
        Assert.Throws<ArgumentException>(() => Lights.Build(factory, new LightSettings(LightMode.StoredFrames, 50, 15, [])));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lights.Build(factory, new LightSettings(LightMode.On, 101, 1, [new(1, 1, 1)])));
    }

    [Fact]
    public void Brightness_and_period_change_only_their_byte()
    {
        var factory = LoggedLights();
        var now = Lights.Parse(factory);
        Assert.Empty(Changed(factory, Lights.Update(factory, now)));
        // The factory effect is kept.
        Assert.Equal([6], Changed(factory, Lights.Update(factory, now with { Brightness = 60 })));
        Assert.Equal([5], Changed(factory, Lights.Update(factory, now with { Period = 30 })));

        // Space Station's own rainbow keeps its loop end 10 when only the brightness moves.
        var flow = Lights.Build(factory, new LightSettings(LightMode.Flow, 20, 4, []));
        flow[4] = 10;
        Assert.Equal([6], Changed(flow, Lights.Update(flow, Lights.Parse(flow) with { Brightness = 56 })));
        // On has no period.
        var on = Lights.Build(factory, new LightSettings(LightMode.On, 30, 1, [Orange]));
        Assert.Equal([6], Changed(on, Lights.Update(on, Lights.Parse(on) with { Brightness = 31, Period = 50 })));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lights.Update(factory, now with { Brightness = 101 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Lights.Update(factory, now with { Period = 0 }));
    }

    [Fact]
    public void Another_effect_or_colour_rebuilds_the_frames()
    {
        var factory = LoggedLights();
        var gradient = new LightSettings(LightMode.Gradient, 50, 15, [new(1, 2, 3), new(4, 5, 6)]);
        Assert.Equal(Lights.Build(factory, gradient), Lights.Update(factory, gradient));
        var breath = Lights.Build(factory, new LightSettings(LightMode.Breath, 50, 15, [new(1, 2, 3)]));
        var other = new LightSettings(LightMode.Breath, 50, 15, [new(7, 8, 9)]);
        Assert.Equal(Lights.Build(breath, other), Lights.Update(breath, other));
    }

    [Fact]
    public void The_preview_plays_the_frames_the_pad_loops_through()
    {
        var factory = LoggedLights();
        var frames = Lights.LoopFrames(factory);
        Assert.Equal(10, frames.GetLength(0));
        Assert.Equal(10, frames.GetLength(1));
        Assert.Equal("#9F0060", frames[0, 0].ToString());
        Assert.Equal("#71008E", frames[1, 0].ToString());

        var breath = Lights.LoopFrames(Lights.Build(factory, new LightSettings(LightMode.Breath, 50, 15, [new(1, 2, 3), new(4, 5, 6)])));
        Assert.Equal(4, breath.GetLength(0));
        Assert.Equal("#010203", breath[0, 9].ToString());
        Assert.Equal(Rgb.Black, breath[1, 0]);
        Assert.Equal("#040506", breath[2, 0].ToString());
        Assert.Equal(1, Lights.LoopFrames(Lights.Build(factory, new LightSettings(LightMode.On, 30, 1, [new(1, 1, 1)]))).GetLength(0));

        // Space Station's loop end past the last frame.
        var flow = Lights.Build(factory, new LightSettings(LightMode.Flow, 20, 4, []));
        flow[4] = 10;
        Assert.Equal(10, Lights.LoopFrames(flow).GetLength(0));
    }

    [Fact]
    public void Colours_parse_from_six_hex_digits()
    {
        Assert.Null(Rgb.Parse("#FF50"));
        Assert.Null(Rgb.Parse("#GG5005"));
        Assert.Equal(Orange, Rgb.Parse(" ff5005 "));
        Assert.Equal("#FF5005", Orange.ToString());
    }
}
