using Vader.Core;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Service;
using SessionTimings = Vader.Core.Session.SessionTimings;

namespace Vader.Tests;

public sealed class SessionRunnerTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("vader-runner-").FullName;
    private readonly FakePad pad = new();
    private readonly FakeDevices devices = new();
    private readonly FakeHiding hiding = new();
    private readonly ListLog log = new();
    private readonly MemoryBackups backups = new();
    private long now = 1000;
    private bool padSettled;

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
    }

    [Fact]
    public async Task Auto_with_Steam_running_switches_third_party_on_then_hides_and_reports()
    {
        Steam(true);
        using SessionRunner runner = Runner();

        // The owner shows on the next 0x10, a second after the first.
        for (int i = 0; i < 12; i++)
        {
            await SettleAsync(runner);
        }

        // 0x11 waits for the 0x01 reply, so old firmware is never switched on.
        Assert.Equal(["info", "status", "on"], pad.Sent.Take(3));
        Assert.True(hiding.Held);
        BridgeStatus status = runner.Status;
        Assert.True(status.Connected);
        Assert.Equal(PadConnection.Dongle, status.Connection);
        Assert.Equal(4, status.BatteryLevel);
        Assert.Equal("7154", status.PadFirmware);
        Assert.Equal("0467", status.ReceiverFirmware);
        Assert.True(status.SteamRunning);
        Assert.True(status.SteamOwnsPad);
        Assert.True(status.XInputHidden);
        Assert.Equal(AttentionCode.None, status.Attention);
    }

    [Fact]
    public async Task Nothing_is_sent_until_2_s_after_the_pad_appears()
    {
        Steam(true);
        using SessionRunner runner = Runner();

        for (long start = now; now - start < SessionTimings.SdlSettleMs - 100; now += 100)
        {
            await runner.StepAsync(CancellationToken.None);
        }
        Assert.Equal(0, pad.Opens);
        Assert.Empty(pad.Sent);

        now += 200;
        await runner.StepAsync(CancellationToken.None);
        Assert.Equal(1, pad.Opens);
    }

    [Fact]
    public async Task Pad_requests_get_no_pad_without_one_and_wait_for_the_sessions_0x11()
    {
        devices.PadPresent = false;
        using SessionRunner runner = Runner();
        Task<PadReply> none = runner.PadRequestAsync(new Request(IpcProtocol.Version, 1, RequestKind.ReadSlots), default);
        await SettleAsync(runner);
        Assert.Equal(ResultKind.NoPad, (await none).Result);

        devices.PadPresent = true;
        await StepAllAsync(runner);
        now += SessionTimings.SdlSettleMs;
        Task<PadReply> slots = runner.PadRequestAsync(new Request(IpcProtocol.Version, 2, RequestKind.ReadSlots), default);
        await SettleAsync(runner);

        // The fake pad does not answer 0xA1.
        Assert.Equal(ResultKind.NoReply, (await slots).Result);
        Assert.True(Array.IndexOf(pad.Sent, "0xA1") > Array.IndexOf(pad.Sent, "off"));
    }

    [Fact]
    public async Task Watching_input_switches_raw_data_on_publishes_reports_and_switches_it_off_after()
    {
        using var input = new FakeInput();
        pad.Input = input;
        using SessionRunner runner = Runner();
        await SettleAsync(runner);
        var published = new TaskCompletionSource<InputSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
        runner.InputChanged += s => published.TrySetResult(s);

        runner.WatchInput(true);
        await SettleAsync(runner);
        Assert.Equal(["0x11", "open input"], pad.Sent[^2..]);
        var report = TestData.Hex("5A-A5-EF");
        report[11] = (byte)Protocol.PadButtons.A;
        input.Feed(report);
        InputSnapshot first = await published.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(Protocol.PadButtons.A, first.Report.Buttons);

        runner.WatchInput(false);
        await SettleAsync(runner);
        Assert.Equal("0x11", pad.Sent[^1]);
        Assert.True(input.Disposed);
    }

    [Fact]
    public async Task Auto_without_Steam_leaves_third_party_off_and_the_pad_visible()
    {
        using SessionRunner runner = Runner();

        await SettleAsync(runner);

        Assert.DoesNotContain("on", pad.Sent);
        Assert.False(hiding.Held);
        Assert.True(runner.Status.Connected);
    }

    [Fact]
    public async Task Space_Station_starting_closes_the_channel_releases_the_rule_and_leaves_the_pad_alone()
    {
        Steam(true);
        using SessionRunner runner = Runner();
        await SettleAsync(runner);
        int opens = pad.Opens;
        int sent = pad.Sent.Length;

        devices.SpaceStation = true;
        await SettleAsync(runner);
        await SettleAsync(runner);

        Assert.False(pad.Open);
        Assert.False(hiding.Held);
        Assert.Equal(opens, pad.Opens);
        Assert.Equal(sent, pad.Sent.Length);
        Assert.Equal(AttentionCode.SpaceStation, runner.Status.Attention);
        Assert.False(runner.Status.Connected);
    }

    [Fact]
    public async Task An_unplugged_pad_ends_the_channel_and_keeps_the_rule_for_its_return()
    {
        Steam(true);
        using SessionRunner runner = Runner();
        await SettleAsync(runner);

        devices.PadPresent = false;
        await SettleAsync(runner);

        Assert.False(pad.Open);
        Assert.True(hiding.Held);
        Assert.False(runner.Status.Connected);
        Assert.Null(runner.Status.PadFirmware);
    }

    [Fact]
    public async Task A_mode_change_is_saved_pushed_and_acted_on()
    {
        Steam(true);
        using SessionRunner runner = Runner();
        await SettleAsync(runner);
        var pushed = new List<BridgeStatus>();
        runner.StatusChanged += pushed.Add;

        Assert.Equal(ResultKind.Ok, await runner.SetSteamModeAsync(SteamMode.Never, CancellationToken.None));
        await SettleAsync(runner);

        Assert.Equal(SteamMode.Never, pushed[0].SteamMode);
        Assert.Equal(SteamMode.Never, Settings().Load().SteamMode);
        Assert.Equal("off", pad.Sent.Last(c => c is "on" or "off"));
        Assert.False(hiding.Held);
        Assert.Equal(SteamMode.Never, runner.Status.SteamMode);
    }

    [Fact]
    public async Task Stopping_the_running_loop_releases_the_rule_and_switches_third_party_off()
    {
        Steam(true);
        var hidden = new TaskCompletionSource();
        SessionRunner runner = Runner(() => Environment.TickCount64);
        runner.StatusChanged += s =>
        {
            if (s.XInputHidden)
            {
                hidden.TrySetResult();
            }
        };

        runner.Start();
        await hidden.Task.WaitAsync(TimeSpan.FromSeconds(10));
        runner.Dispose();

        Assert.True(hiding.Recovered);
        Assert.False(hiding.Held);
        Assert.Equal("off", pad.Sent[^1]);
        Assert.False(pad.Open);
    }

    private void Steam(bool running)
    {
        devices.Steam = running;
        pad.SteamRunning = running;
    }

    private SettingsStore Settings()
    {
        return new SettingsStore(Path.Combine(folder, "settings.json"), log);
    }

    private SessionRunner Runner(Func<long>? clock = null)
    {
        var ports = new SessionPorts(devices, devices, pad, hiding, clock ?? (() => now));
        var writes = new LiveWrites(new BlockCache(), backups, new Random(1), ports.Clock, () => new DateTime(2026, 12, 2), log);
        var requests = new PadRequests(new PadEditor(writes, backups, log), writes, log);
        return new SessionRunner(new SessionDriver(ports, log), requests, Settings(), log);
    }

    // Steps as the loop does (again at once while the decision sent commands), then lets 100 ms pass.
    private async Task SettleAsync(SessionRunner runner)
    {
        if (!padSettled)
        {
            // The first step sees the pad appear; the channel is searched only after Steam's driver had its turn.
            padSettled = true;
            await StepAllAsync(runner);
            now += SessionTimings.SdlSettleMs;
        }
        await StepAllAsync(runner);
        now += 100;
    }

    private static async Task StepAllAsync(SessionRunner runner)
    {
        for (int i = 0; i < 10 && await runner.StepAsync(CancellationToken.None); i++)
        {
        }
    }
}
