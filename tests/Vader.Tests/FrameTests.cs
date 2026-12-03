using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class FrameTests
{
    [Fact]
    public void Queries_match_the_frames_Space_Station_writes()
    {
        // Logged WriteData frames, without the report ID the device layer prepends.
        Assert.Equal("5AA5010203", HexOf(Commands.Info().AsSpan(0, 5)));
        Assert.Equal("5AA5100212", HexOf(Commands.Status().AsSpan(0, 5)));
        Assert.Equal("5AA5A102A3", HexOf(Commands.Versions().AsSpan(0, 5)));
        Assert.Equal(Frame.Length, Commands.Status().Length);
        Assert.Equal(5, Frame.UsedLength(Commands.Status()));
    }

    [Fact]
    public void Set_status_leaves_unset_flags_at_FF()
    {
        // The third-party frames; the acks echo the checksum 0x15 / 0x14.
        Assert.Equal("5AA51107FFFFFFFF0115", HexOf(Commands.SetStatusFlags(thirdParty: true).AsSpan(0, 10)));
        Assert.Equal("5AA51107FFFFFFFF0014", HexOf(Commands.SetStatusFlags(thirdParty: false).AsSpan(0, 10)));
        Assert.Equal("5AA51107FF01FFFFFF", HexOf(Commands.SetStatusFlags(rawData: true).AsSpan(0, 9)));
        Assert.Equal("5AA5110700FFFFFFFF", HexOf(Commands.SetStatusFlags(xinput: false).AsSpan(0, 9)));
        Assert.All(Commands.SetStatusFlags(thirdParty: true)[10..], b => Assert.Equal(0, b));
    }

    [Theory]
    [InlineData(0x1F)]
    [InlineData(0xF0)]
    [InlineData(0xFA)]
    [InlineData(0xFD)]
    [InlineData(0xFE)]
    public void Dangerous_commands_are_refused(byte command)
    {
        Assert.True(Frame.IsForbidden(command));
        Assert.Throws<ArgumentException>(() => Frame.Build(command));
    }

    [Fact]
    public void A_payload_must_fit_the_frame()
    {
        // padctl's 27-byte 0x11 form fills the 32-byte frame exactly.
        var full = Frame.Build(0x11, new byte[Frame.MaxPayload]);
        Assert.Equal(Frame.Length, Frame.UsedLength(full));
        Assert.Throws<ArgumentException>(() => Frame.Build(0x11, new byte[Frame.MaxPayload + 1]));
    }

    [Fact]
    public void The_checksum_is_the_byte_sum_from_the_command()
    {
        var frame = Frame.Build(0xA3, 3, 20);
        Assert.Equal("5AA5A3040314BE", HexOf(frame.AsSpan(0, 7)));
        Assert.Equal(0x00, Frame.Sum([0x80, 0x80]));
    }

    [Fact]
    public void A_reply_is_matched_by_command_with_or_without_the_report_ID()
    {
        var ack = Hex("5A-A5-10-01-00-01-00-00-00-00");
        Assert.False(Frame.MatchReply(ack, 0x10).IsEmpty);
        Assert.False(Frame.MatchReply([0, .. ack], 0x10).IsEmpty);
        Assert.Equal(ack.Length, Frame.MatchReply([0, .. ack], 0x10).Length);
        Assert.True(Frame.MatchReply(ack, 0x11).IsEmpty);
        Assert.True(Frame.MatchReply(Hex("5A-A5-EF-00"), 0x10).IsEmpty);
        Assert.True(Frame.MatchReply([0x5A, 0xA5, 0x10], 0x10).IsEmpty);
    }

    [Fact]
    public void Info_checksums_follow_F011()
    {
        // Logged by Space Station: the cable reply sums normally; over the dongle [17..18] are left out.
        var cable = Hex("5A-A5-01-01-00-82-01-00000000-13-45-01-00-71-50-0000-3518-0000-0000-0000-1026-1F-00-41");
        var dongle = Hex("5A-A5-01-01-00-82-02-00000000-05-45-01-00-71-54-0467-3518-0000-0000-0000-1026-1F-00-38");
        Assert.Equal(ReplyChecksum.Valid, Frame.CheckReply(cable));
        Assert.Equal(ReplyChecksum.ValidWithoutReceiverBytes, Frame.CheckReply(dongle));
        Assert.Equal(ReplyChecksum.TooShort, Frame.CheckReply(dongle.AsSpan(0, 31)));
    }

    [Fact]
    public void Block_replies_carry_valid_checksums()
    {
        foreach (var name in new[] { "config-read-profile0.txt", "rgb-read-profile0.txt", "macro-read-profile0.txt" })
        {
            Assert.All(Fixture(name), packet => Assert.Equal(ReplyChecksum.Valid, Frame.CheckReply(packet)));
        }
    }

    [Fact]
    public void Requiring_the_checksum_drops_bad_replies_but_never_0x01()
    {
        var packet = Fixture("config-read-profile0.txt")[0];
        Assert.False(Frame.MatchReply(packet, 0xA3, requireChecksum: true).IsEmpty);
        packet[31] ^= 1;
        Assert.True(Frame.MatchReply(packet, 0xA3, requireChecksum: true).IsEmpty);
        Assert.False(Frame.MatchReply(packet, 0xA3).IsEmpty);
        var info = Hex("5A-A5-01-01-00-82-02-00000000-05-45-01-00-71-54-0467-3518-0000-0000-0000-1026-1F-00-00");
        Assert.Equal(ReplyChecksum.Invalid, Frame.CheckReply(info));
        Assert.False(Frame.MatchReply(info, 0x01, requireChecksum: true).IsEmpty);
    }
}
