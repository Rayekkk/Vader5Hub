using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.Tests;

public sealed class DockProtocolTests
{
    [Fact]
    public void Frames_carry_the_length_from_the_command_and_the_sum_of_command_length_and_payload()
    {
        Assert.Equal([0x5A, 0xA5, 0x01, 0x02, 0x03], DockCommands.Info());
        Assert.Equal([0x5A, 0xA5, 0x11, 0x03, 0x01, 0x15], DockCommands.SetOption(DockOption.SleepWhileCharging, true));
        Assert.Equal([0x5A, 0xA5, 0x19, 0x03, 0x00, 0x1C], DockCommands.SetOption(DockOption.BatteryAnimation, false));
    }

    [Theory]
    [InlineData(0xE0)]
    [InlineData(0xFE)]
    [InlineData(0xAF)]
    [InlineData(0x18)]
    public void Commands_outside_Space_Stations_own_set_are_refused(byte command)
    {
        Assert.Throws<ArgumentException>(() => DockFrame.Build(command));
    }

    [Fact]
    public void An_animation_is_a_six_byte_header_the_palette_and_162_LEDs_a_frame()
    {
        var frame = Enumerable.Repeat(new Rgb(1, 2, 3), DockLayout.Count).ToArray();
        var animation = new DockAnimation(DockMode.WaveGradient, 2, 50, DockDirection.Left, [new Rgb(9, 8, 7)], [frame, frame]);

        byte[] blob = animation.ToBlob();

        Assert.Equal(6 + 3 + 2 * 486, blob.Length);
        Assert.Equal([2, 2, 50, 7, 2, 1, 9, 8, 7, 1, 2, 3], blob[..12]);
    }

    [Fact]
    public void An_upload_starts_with_the_pack_count_and_sends_50_byte_packs()
    {
        var blob = Enumerable.Range(0, 120).Select(i => (byte)i).ToArray();

        var frames = DockAnimation.Upload(blob);

        Assert.Equal(4, frames.Count);
        Assert.Equal([0x5A, 0xA5, 0x61, 0x07, 0x0A, 0x00, 0x00, 0x00, 0x03], frames[0][..9]);
        Assert.Equal([0x62, 57, 0x00, 0x03, 0x00, 0x00, 50, 0, 1], frames[1][2..11]);
        Assert.Equal([0x00, 0x03, 0x00, 0x02, 20, 100], frames[3][4..10]);
        Assert.Equal(5 + 5 + 20, frames[3].Length);
    }

    [Fact]
    public void The_heartbeat_reply_gives_type_firmware_and_options()
    {
        var reply = new byte[32];
        reply[0] = 0x5A;
        reply[1] = 0xA5;
        reply[2] = 0x01;
        reply[6] = 1;
        reply[16] = 0x01;
        reply[17] = 0x23;
        reply[18] = 1;
        reply[21] = 1;

        var info = DockInfo.Parse(reply)!;

        Assert.Equal(1, info.DeviceType);
        Assert.Equal("0.1.2.3", info.Firmware);
        Assert.True(info[DockOption.SleepWhileCharging]);
        Assert.False(info[DockOption.LightingSync]);
        Assert.True(info[DockOption.BatteryAnimation]);
    }

    [Fact]
    public void The_led_read_gives_the_stored_effect_and_its_colours()
    {
        byte[] reply = [0x5A, 0xA5, 0x14, 0x0C, 7, 60, 2, 1, 2, 195, 32, 230, 22, 230, 249];

        var config = DockLedConfig.Parse(reply)!;

        Assert.Equal(DockMode.WaveGradient, config.Mode);
        Assert.Equal(60, config.Brightness);
        Assert.Equal(DockDirection.Right, config.Direction);
        Assert.Equal([new Rgb(195, 32, 230), new Rgb(22, 230, 249)], config.Colors);
    }

    [Fact]
    public void The_shipped_default_file_gives_its_effect_and_frames()
    {
        var color = Message((1, 10), (2, 20), (3, 30));
        var frame = Message((1, 100)).Concat(Enumerable.Repeat(Field(2, color), DockLayout.Count).SelectMany(b => b)).ToArray();
        var effect = Message((1, 2), (2, 3), (3, 80)).Concat(Field(7, frame)).Concat(Field(7, frame)).ToArray();
        var file = Field(1, [0]).Concat(Field(7, effect)).ToArray();

        var animation = DockDefaultFile.Parse(file)!;

        Assert.Equal(DockMode.Default, animation.Mode);
        Assert.Equal(3, animation.Period);
        Assert.Equal(80, animation.Brightness);
        Assert.Equal(2, animation.Frames.Count);
        Assert.Equal(new Rgb(10, 20, 30), animation.Frames[1][161]);
        Assert.Null(DockDefaultFile.Parse([0x3A, 0x7F]));
    }

    private static byte[] Message(params (int Number, int Value)[] fields)
    {
        return [.. fields.SelectMany(f => new[] { (byte)(f.Number << 3), (byte)f.Value })];
    }

    private static byte[] Field(int number, byte[] bytes)
    {
        var length = new List<byte>();
        int n = bytes.Length;
        while (n >= 0x80)
        {
            length.Add((byte)(n | 0x80));
            n >>= 7;
        }
        length.Add((byte)n);
        return [(byte)(number << 3 | 2), .. length, .. bytes];
    }
}
