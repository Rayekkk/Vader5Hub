using Vader.Protocol;
using static Vader.Tests.TestData;

namespace Vader.Tests;

public class BlockTests
{
    [Fact]
    public void Read_requests_match_Space_Station()
    {
        Assert.Equal("5AA5A3040014BB", HexOf(Blocks.ReadRequest(Blocks.Profile, 0).AsSpan(0, 7)));
        Assert.Equal("5AA5A7040014BF", HexOf(Blocks.ReadRequest(Blocks.Lights, 0).AsSpan(0, 7)));
        Assert.Equal("5AA5AC040014C4", HexOf(Blocks.ReadRequest(Blocks.Macros, 0).AsSpan(0, 7)));
        Assert.Equal("5AA5AC040314C7", HexOf(Blocks.ReadRequest(Blocks.Macros, 3).AsSpan(0, 7)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Blocks.ReadRequest(Blocks.Profile, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => Blocks.ReadRequest(Blocks.Profile, -1));
    }

    [Fact]
    public void A_profile_is_42_packets_assembled_in_order()
    {
        var packets = Fixture("config-read-profile0.txt");
        Assert.Equal(42, packets.Length);
        Assert.All(packets, p => Assert.True(Blocks.IsPacket(p)));
        var profile = Blocks.Assemble(Blocks.Profile, packets, 0);
        Assert.Equal(840, profile.Length);
        // Format minor 2, major 3.
        Assert.Equal("02034D2004", HexOf(profile.AsSpan(0, 5)));
        Assert.Equal(packets[41][6], profile[41 * 20]);
        Assert.Throws<InvalidDataException>(() => Blocks.Assemble(Blocks.Profile, packets, 1));
        Assert.Throws<InvalidDataException>(() => Blocks.Assemble(Blocks.Profile, packets[..41], 0));
        Assert.Throws<InvalidDataException>(() => Blocks.Assemble(Blocks.Profile, [.. packets[1..], packets[0]], 0));
    }

    [Fact]
    public void Packets_with_a_report_ID_assemble_the_same()
    {
        var packets = Fixture("config-read-profile0.txt");
        var withId = packets.Select(p => (byte[])[0, .. p]).ToArray();
        Assert.Equal(Blocks.Assemble(Blocks.Profile, packets, 0), Blocks.Assemble(Blocks.Profile, withId, 0));
    }

    [Fact]
    public void The_lights_are_16_packets_and_not_a_profile()
    {
        var packets = Fixture("rgb-read-profile0.txt");
        var lights = Blocks.Assemble(Blocks.Lights, packets, 0);
        Assert.Equal(320, lights.Length);
        Assert.Equal("0003", HexOf(lights.AsSpan(0, 2)));
        Assert.Throws<InvalidDataException>(() => Blocks.Assemble(Blocks.Profile, packets, 0));
    }

    [Fact]
    public void The_macro_blob_drops_the_device_only_tail()
    {
        var packets = Fixture("macro-read-profile0.txt");
        Assert.Equal(83, packets.Length);
        var macros = Blocks.Assemble(Blocks.Macros, packets, 0);
        Assert.Equal(1620, macros.Length);
        // The factory blob: version 256, no macros, offsets 00 00 then FF.
        Assert.Equal("00010000" + new string('0', 40) + "FFFF", HexOf(macros.AsSpan(0, 26)));
        Assert.All(macros[24..], b => Assert.Equal(0xFF, b));
        Assert.Throws<InvalidDataException>(() => Blocks.Assemble(Blocks.Macros, packets[..82], 0));
    }

    [Fact]
    public void Layouts_are_found_by_kind()
    {
        Assert.Same(Blocks.Profile, Blocks.Layout(BlockKind.Profile));
        Assert.Same(Blocks.Lights, Blocks.Layout(BlockKind.Lights));
        Assert.Same(Blocks.Macros, Blocks.Layout(BlockKind.Macros));
        Assert.False(Blocks.IsPacket(Hex("5A-A5-A3-00-00")));
        Assert.False(Blocks.IsPacket(Hex("5A-A5-A3-02-02")));
    }
}
