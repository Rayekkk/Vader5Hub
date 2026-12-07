using System.Text;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Tests;

public class IpcMessageTests
{
    [Fact]
    public async Task Frames_round_trip_and_end_cleanly()
    {
        using var stream = new MemoryStream();
        await Framing.WriteAsync(stream, "abc"u8.ToArray(), CancellationToken.None);
        await Framing.WriteAsync(stream, Array.Empty<byte>(), CancellationToken.None);
        stream.Position = 0;
        Assert.Equal("abc"u8.ToArray(), await Framing.ReadAsync(stream, CancellationToken.None));
        Assert.Empty((await Framing.ReadAsync(stream, CancellationToken.None))!);
        Assert.Null(await Framing.ReadAsync(stream, CancellationToken.None));
    }

    [Fact]
    public async Task A_broken_frame_throws()
    {
        using var tooLong = new MemoryStream(BitConverter.GetBytes(IpcProtocol.MaxFrameBytes + 1));
        await Assert.ThrowsAsync<InvalidDataException>(() => Framing.ReadAsync(tooLong, CancellationToken.None));
        using var cutHeader = new MemoryStream([1, 0]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => Framing.ReadAsync(cutHeader, CancellationToken.None));
        using var cutPayload = new MemoryStream([5, 0, 0, 0, 1, 2]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => Framing.ReadAsync(cutPayload, CancellationToken.None));
        using var sink = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentException>(() => Framing.WriteAsync(sink, new byte[IpcProtocol.MaxFrameBytes + 1], CancellationToken.None));
    }

    [Theory]
    [InlineData(RequestKind.GetStatus, null)]
    [InlineData(RequestKind.SetSteamMode, SteamMode.Auto)]
    [InlineData(RequestKind.SetSteamMode, SteamMode.Always)]
    [InlineData(RequestKind.SetSteamMode, SteamMode.Never)]
    public void Every_request_kind_round_trips(RequestKind kind, SteamMode? mode)
    {
        var request = new Request(IpcProtocol.Version, 42, kind, mode);
        DecodedRequest decoded = MessageCodec.DecodeRequest(MessageCodec.Encode(request));
        Assert.Equal(request, decoded.Request);
        Assert.Equal(42, decoded.Id);
    }

    [Fact]
    public void Status_round_trips_with_every_field()
    {
        var status = new BridgeStatus(true, PadConnection.Dongle, 4, true, "7.1.5.4", "4.6.7", SteamMode.Always,
            true, true, true, AttentionCode.SteamMissed, IpcProtocol.Version, ActiveSlot: 2, SpaceStation: SpaceStationStart.Disabled, DeviceId: 0x82);
        ServerMessage? decoded = MessageCodec.DecodeServerMessage(MessageCodec.Encode(ServerMessage.Push(status)));
        Assert.Equal(ServerMessage.Push(status), decoded);
        string json = Encoding.UTF8.GetString(MessageCodec.Encode(ServerMessage.Push(status)));
        Assert.Contains("\"attention\":\"steam-missed\"", json, StringComparison.Ordinal);
        Assert.Contains("\"steamMode\":\"Always\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Another_version_is_answered_with_its_id()
    {
        DecodedRequest decoded = MessageCodec.DecodeRequest("""{"version":99,"id":7,"kind":"Teleport"}"""u8.ToArray());
        Assert.Null(decoded.Request);
        Assert.Equal(7, decoded.Id);
        Assert.Equal(ResultKind.UnsupportedVersion, decoded.Failure);

        ServerMessage? fromNewer = MessageCodec.DecodeServerMessage("""{"version":5,"id":3,"kind":"Hologram"}"""u8.ToArray());
        Assert.NotNull(fromNewer);
        Assert.Equal(ResultKind.UnsupportedVersion, fromNewer.Result);
        Assert.Equal(5, fromNewer.Version);
        Assert.Equal(3, fromNewer.Id);
        Assert.Null(fromNewer.Status);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"version":4,"id":5,"kind":"Teleport"}""")]
    [InlineData("""{"version":4,"id":5,"kind":"SetSteamMode"}""")]
    [InlineData("""{"version":4,"id":5,"kind":"SetSteamMode","mode":7}""")]
    [InlineData("""{"version":4,"id":5,"kind":99}""")]
    [InlineData("""{"version":4,"id":5,"kind":"ReadBlock","slot":4,"block":"Profile"}""")]
    [InlineData("""{"version":4,"id":5,"kind":"ReadBlock","slot":0,"block":7}""")]
    [InlineData("""{"version":4,"id":5,"kind":"WriteBlock","slot":0,"block":"Lights","data":"AAAA"}""")]
    [InlineData("""{"version":4,"id":5,"kind":"ChangeHardware","setting":"Sleep"}""")]
    [InlineData("""{"version":4,"id":5,"kind":"RestoreBackup","slot":0,"block":"Profile","stamp":"..\x"}""")]
    public void A_malformed_request_is_refused(string json)
    {
        DecodedRequest decoded = MessageCodec.DecodeRequest(Encoding.UTF8.GetBytes(json));
        Assert.Null(decoded.Request);
        Assert.Equal(ResultKind.BadRequest, decoded.Failure);
    }

    [Fact]
    public void Settings_fall_back_to_auto()
    {
        Assert.Equal(SteamMode.Auto, ServiceSettings.Parse("garbage"u8.ToArray()).SteamMode);
        Assert.Equal(SteamMode.Auto, ServiceSettings.Parse("""{"steamMode":7}"""u8.ToArray()).SteamMode);
        Assert.Equal(SteamMode.Auto, ServiceSettings.Parse("{}"u8.ToArray()).SteamMode);
        Assert.Equal(SteamMode.Auto, ServiceSettings.Parse("null"u8.ToArray()).SteamMode);
        byte[] never = new ServiceSettings(SteamMode.Never).ToJson();
        Assert.Equal(SteamMode.Never, ServiceSettings.Parse(never).SteamMode);
    }

    [Fact]
    public void Leaving_the_dock_to_another_program_is_kept_and_older_files_keep_the_dock()
    {
        byte[] released = new ServiceSettings(SteamMode.Never, DockReleased: true).ToJson();

        Assert.True(ServiceSettings.Parse(released).DockReleased);
        Assert.False(ServiceSettings.Parse("""{"steamMode":"Auto"}"""u8.ToArray()).DockReleased);
    }
}
