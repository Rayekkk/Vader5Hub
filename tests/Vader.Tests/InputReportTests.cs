using Vader.Protocol;

namespace Vader.Tests;

// Synthetic 0xEF reports built from the pad's report layout.
public class InputReportTests
{
    private static byte[] Report(Action<byte[]>? fill = null)
    {
        var r = new byte[32];
        r[0] = 0x5A;
        r[1] = 0xA5;
        r[2] = 0xEF;
        fill?.Invoke(r);
        return r;
    }

    private static void Put(byte[] r, int at, short value)
    {
        r[at] = (byte)value;
        r[at + 1] = (byte)(value >> 8);
    }

    [Theory]
    [InlineData(11, 0x01, PadButtons.Up)]
    [InlineData(11, 0x10, PadButtons.A)]
    [InlineData(11, 0x40, PadButtons.Select)]
    [InlineData(11, 0x80, PadButtons.X)]
    [InlineData(12, 0x01, PadButtons.Y)]
    [InlineData(12, 0x10, PadButtons.LT)]
    [InlineData(12, 0x80, PadButtons.R3)]
    [InlineData(13, 0x01, PadButtons.C)]
    [InlineData(13, 0x02, PadButtons.Z)]
    [InlineData(13, 0x04, PadButtons.M1)]
    [InlineData(13, 0x08, PadButtons.M2)]
    [InlineData(13, 0x10, PadButtons.M3)]
    [InlineData(13, 0x20, PadButtons.M4)]
    [InlineData(13, 0x40, PadButtons.LM)]
    [InlineData(13, 0x80, PadButtons.RM)]
    [InlineData(14, 0x01, PadButtons.FN)]
    [InlineData(14, 0x02, PadButtons.Turbo)]
    [InlineData(14, 0x08, PadButtons.Home)]
    public void Each_button_is_its_bit(int index, byte mask, PadButtons button)
    {
        Assert.True(InputReport.TryParse(Report(r => r[index] = mask), out var input));
        Assert.Equal(button, input.Buttons);
    }

    [Fact]
    public void Button_bits_are_Space_Station_key_ids()
    {
        // M1-M4 = 18-21, LM 22, RM 23, Home 27.
        Assert.Equal(1u << 18, (uint)PadButtons.M1);
        Assert.Equal(1u << 21, (uint)PadButtons.M4);
        Assert.Equal(1u << 23, (uint)PadButtons.RM);
        Assert.Equal(1u << 27, (uint)PadButtons.Home);
    }

    [Fact]
    public void Sticks_triggers_gyro_accel_and_counter_decode()
    {
        var report = Report(r =>
        {
            Put(r, 3, -32768);
            Put(r, 5, 32767);
            Put(r, 7, 1);
            Put(r, 9, -1);
            r[15] = 0;
            r[16] = 255;
            Put(r, 17, 100);
            Put(r, 19, -200);
            Put(r, 21, 300);
            Put(r, 23, 0);
            Put(r, 25, 4096);
            Put(r, 27, -4096);
            r[29] = 0x7B;
        });
        Assert.True(InputReport.TryParse(report, out var input));
        Assert.Equal((short)-32768, input.LeftX);
        Assert.Equal((short)32767, input.LeftY);
        Assert.Equal((short)1, input.RightX);
        Assert.Equal((short)-1, input.RightY);
        Assert.Equal(0, input.LeftTrigger);
        Assert.Equal(255, input.RightTrigger);
        Assert.Equal(new Vector3(100, -200, 300), input.Gyro);
        Assert.Equal(new Vector3(0, 4096, -4096), input.Accel);
        Assert.Equal(0x7B, input.Counter);
        Assert.Equal(PadButtons.None, input.Buttons);
    }

    [Fact]
    public void The_cable_checksum_is_checked_and_the_report_ID_dropped()
    {
        var cable = Report(r => r[11] = 0x10);
        cable[31] = Frame.Sum(cable.AsSpan(2, 29));
        Assert.True(InputReport.TryParse([0, .. cable], out var input));
        Assert.True(input.ChecksumValid);
        // The dongle sends 0 instead of a sum.
        var dongle = Report(r => r[11] = 0x10);
        Assert.True(InputReport.TryParse(dongle, out var fromDongle));
        Assert.False(fromDongle.ChecksumValid);
        Assert.Equal(0, fromDongle.Checksum);
    }

    [Fact]
    public void Other_reports_are_not_input()
    {
        Assert.False(InputReport.TryParse(TestData.Hex("5A-A5-10-01-00-01"), out _));
        Assert.False(InputReport.TryParse(Report().AsSpan(0, 31), out _));
        Assert.False(InputReport.TryParse([], out _));
    }
}
