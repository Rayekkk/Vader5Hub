using System.Text;
using System.Text.Json.Nodes;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Tests;

public sealed class FirmwareCheckTests
{
    [Fact]
    public void The_request_carries_the_model_and_the_versions_as_space_station_writes_them()
    {
        JsonNode body = JsonNode.Parse(FirmwareCheck.Request(0x82, "4.2.3.1", "7154", "0467"))!;

        Assert.Equal("f5", (string?)body["device_code"]);
        Assert.Equal(130, (int?)body["device_id"]);
        Assert.Equal(("7.1.5.4", "0.4.6.7", "4.2.3.1"), ((string?)body["main_chip"], (string?)body["dongle_chip"], (string?)body["app_version"]));
        Assert.Null(JsonNode.Parse(FirmwareCheck.Request(0x82, null, "7154", null))!["dongle_chip"]);
        Assert.Null(JsonNode.Parse(FirmwareCheck.Request(0x82, null, "7154", "0000"))!["dongle_chip"]);
    }

    [Theory]
    [InlineData("{\"code\":500,\"data\":{\"chip_list\":{}}}")]
    [InlineData("{\"code\":200,\"data\":{}}")]
    [InlineData("{\"code\":200,\"data\":{\"chip_list\":[]}}")]
    [InlineData("<html>")]
    public void An_answer_space_station_would_refuse_is_none(string json)
    {
        Assert.Null(FirmwareCheck.Parse(Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public void The_servers_answer_for_the_owners_pad_means_up_to_date()
    {
        // The answer to 7.1.5.4 / 0.4.6.7 on 2026-12-03, without an account.
        const string Recorded = "{\"code\":0,\"message\":\"OK\",\"data\":{\"device_code\":\"f5\",\"chip_list\":{\"dongle_chip\":null,\"main_chip\":null}}}";

        FirmwareAnswer answer = FirmwareCheck.Parse(Encoding.UTF8.GetBytes(Recorded))!;

        Assert.Equal(new FirmwareAnswer(null, null), answer);
        Assert.False(FirmwareCheck.Differs(answer.Pad, "7154"));
    }

    [Fact]
    public void The_servers_offer_for_an_older_pad_names_the_version_and_its_notes()
    {
        // The answer to a pad reported as 7.1.5.0 on 2026-12-03.
        const string Recorded = "{\"code\":0,\"message\":\"OK\",\"data\":{\"device_code\":\"f5\",\"chip_list\":{\"dongle_chip\":null,\"main_chip\":{\"version\":\"7.1.5.4\",\"url\":\"http:\\/\\/api-web.cdn.flydigi.com\\/devicefirmwares\\/2026\\/08\\/13\\/F5_Gamepad_MH2113_V7154_DFU_20260612.bin\",\"info\":\"Fix some known issues\",\"min_app_version\":\"0\",\"is_push\":0}}}}";

        FirmwareAnswer answer = FirmwareCheck.Parse(Encoding.UTF8.GetBytes(Recorded))!;

        Assert.Equal("7.1.5.4", answer.Pad!.Version);
        Assert.Equal(["Fix some known issues"], answer.Pad.Notes);
        Assert.Null(answer.Receiver);
        Assert.True(FirmwareCheck.Differs(answer.Pad, "7150"));
        Assert.False(FirmwareCheck.OtherLine(answer.Pad.Version));
    }

    [Fact]
    public void An_answer_gives_each_chips_version_and_notes()
    {
        FirmwareAnswer answer = FirmwareCheck.Parse(Answer("7.1.5.6", "0.4.6.7", "Fix A\r\n\r\n Fix B "))!;

        Assert.Equal("7.1.5.6", answer.Pad!.Version);
        Assert.Equal(["Fix A", "Fix B"], answer.Pad.Notes);
        Assert.True(FirmwareCheck.Differs(answer.Pad, "7154"));
        Assert.False(FirmwareCheck.Differs(answer.Receiver, "0467"));
        Assert.False(FirmwareCheck.OtherLine("7.1.5.6"));
        Assert.True(FirmwareCheck.OtherLine("7.2.2.1"));
    }

    [Fact]
    public async Task Nothing_goes_to_the_server_before_the_click_and_a_newer_pad_firmware_is_offered_through_space_station()
    {
        var (connection, shell) = EditorTests.Open();
        var server = new FakeServer(Answer("7.1.5.6", "0.4.6.7", "Fix A"));
        var app = new FakeSpaceStation();
        FirmwareViewModel firmware = Open(connection, server, app);
        Assert.Equal(0, server.Asked);
        Assert.Equal("Pad 7.1.5.4 · odbiornik 0.4.6.7", firmware.Installed);

        await firmware.CheckCommand.ExecuteAsync(null);

        Assert.Equal((1, FirmwareResult.Update), (server.Asked, firmware.Result));
        Assert.Contains("7.1.5.6", firmware.Title, StringComparison.Ordinal);
        Assert.Equal(["Fix A"], firmware.Notes);
        Assert.Equal("4.2.3.1", (string?)JsonNode.Parse(server.Last!)!["app_version"]);
        await firmware.OpenSpaceStationCommand.ExecuteAsync(null);
        Assert.Equal(1, connection.Sent.Last(r => r.Kind == RequestKind.SetSpaceStation).Value);
        Assert.True(app.Launched);
        _ = shell;
    }

    [Theory]
    [InlineData("7.1.5.4", "0.4.6.7", FirmwareResult.UpToDate)]
    [InlineData("7.2.2.1", "0.4.8.3", FirmwareResult.OtherLine)]
    [InlineData("7.1.5.4", "0.4.7.0", FirmwareResult.Update)]
    public async Task The_answer_decides_the_card(string pad, string receiver, FirmwareResult expected)
    {
        var (connection, _) = EditorTests.Open();
        FirmwareViewModel firmware = Open(connection, new FakeServer(Answer(pad, receiver, "")), new FakeSpaceStation());

        await firmware.CheckCommand.ExecuteAsync(null);

        Assert.Equal(expected, firmware.Result);
    }

    [Fact]
    public async Task No_connection_says_so_and_no_space_station_is_not_started()
    {
        var (connection, _) = EditorTests.Open();
        FirmwareViewModel firmware = Open(connection, new FakeServer(null), new NoSpaceStationApp());

        await firmware.CheckCommand.ExecuteAsync(null);
        await firmware.OpenSpaceStationCommand.ExecuteAsync(null);

        Assert.Equal(FirmwareResult.Failed, firmware.Result);
        Assert.Equal(SupportTexts.Polish.NoSpaceStation, firmware.Message);
        Assert.DoesNotContain(connection.Sent, r => r.Kind == RequestKind.SetSpaceStation);
    }

    private static FirmwareViewModel Open(FakeConnection connection, IFirmwareServer server, ISpaceStationApp app)
    {
        var shell = new ShellViewModel(connection, UiTexts.Polish, null, now: () => EditorTests.Now, support: new SupportServices(server, app, new NoDiagnostics()));
        return shell.Hardware.Firmware;
    }

    private static byte[] Answer(string pad, string receiver, string notes)
    {
        var chips = new JsonObject
        {
            ["main_chip"] = new JsonObject { ["version"] = pad, ["url"] = "https://example.invalid/a.ufw", ["info"] = notes, ["is_push"] = true },
            ["dongle_chip"] = new JsonObject { ["version"] = receiver, ["info"] = "" },
        };
        return Encoding.UTF8.GetBytes(new JsonObject { ["code"] = 200, ["data"] = new JsonObject { ["chip_list"] = chips } }.ToJsonString());
    }

    private sealed class FakeServer(byte[]? answer) : IFirmwareServer
    {
        public int Asked { get; private set; }

        public byte[]? Last { get; private set; }

        public Task<byte[]> AskAsync(byte[] request, CancellationToken cancel)
        {
            Asked++;
            Last = request;
            return answer is null ? throw new HttpRequestException("offline") : Task.FromResult(answer);
        }
    }

    private sealed class FakeSpaceStation : ISpaceStationApp
    {
        public bool Launched { get; private set; }

        public string? Version => "4.2.3.1";

        public bool Launch()
        {
            Launched = true;
            return true;
        }
    }
}
