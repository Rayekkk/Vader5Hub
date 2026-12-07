using Vader.Core.Ipc;
using Vader.Protocol;
using Vader.Protocol.Dock;
using Vader.Service;

namespace Vader.Tests;

public sealed class DockRunnerTests : IDisposable
{
    private readonly FakeDock dock = new();
    private readonly Finder finder;
    private readonly Processes processes = new();
    private readonly DockRunner runner;

    public DockRunnerTests()
    {
        finder = new Finder(dock);
        runner = new DockRunner(finder, processes, new ListLog());
    }

    public void Dispose()
    {
        runner.Dispose();
    }

    [Fact]
    public async Task A_dock_that_appears_is_read_as_Space_Station_reads_it()
    {
        await runner.StepAsync(CancellationToken.None);

        Assert.Equal("1.0.2.3", runner.State!.Info!.Firmware);
        Assert.True(runner.State.Info.LightsOffWithPc);
        Assert.Equal(DockMode.WaveGradient, runner.State.Led!.Mode);
        Assert.Equal([DockCommands.Heartbeat, DockCommands.ReadLed], dock.Sent.Select(f => f[2]));
    }

    [Fact]
    public async Task While_Space_Station_runs_the_dock_is_shown_but_not_opened()
    {
        processes.SpaceStation = true;

        await runner.StepAsync(CancellationToken.None);

        Assert.True(runner.State!.SpaceStation);
        Assert.Null(runner.State.Info);
        Assert.Empty(dock.Sent);
        Assert.Equal(ResultKind.NoDock, (await runner.RequestAsync(Option(DockOption.LightingSync, true), CancellationToken.None)).Result);
    }

    [Fact]
    public async Task An_accepted_option_shows_at_once_and_a_refused_one_fails()
    {
        await runner.StepAsync(CancellationToken.None);

        var on = await runner.RequestAsync(Option(DockOption.LightingSync, true), CancellationToken.None);
        dock.Refuse = true;
        var refused = await runner.RequestAsync(Option(DockOption.SleepWhileCharging, true), CancellationToken.None);

        Assert.Equal(ResultKind.Ok, on.Result);
        Assert.True(runner.State!.Info!.LightingSync);
        Assert.Equal(ResultKind.Failed, refused.Result);
        Assert.False(runner.State.Info.SleepWhileCharging);
    }

    [Fact]
    public async Task An_upload_sends_every_pack_and_stops_at_the_first_that_gets_no_reply()
    {
        await runner.StepAsync(CancellationToken.None);
        var frame = Enumerable.Repeat(new Rgb(1, 2, 3), DockLayout.Count).ToArray();
        byte[] blob = new DockAnimation(DockMode.Custom, 6, 100, DockDirection.None, [], [frame, frame]).ToBlob();
        var percents = new List<int>();
        runner.Changed += () => percents.Add(runner.State?.UploadPercent ?? -1);
        var request = new Request(IpcProtocol.Version, 1, RequestKind.UploadDock, Data: blob);

        var done = await runner.RequestAsync(request, CancellationToken.None);
        int firstUpload = dock.Sent.Count(f => f[2] is DockCommands.UploadStart or DockCommands.UploadPack);
        dock.SilentAfter = 3;
        var stopped = await runner.RequestAsync(request, CancellationToken.None);

        Assert.Equal(ResultKind.Ok, done.Result);
        // 978 bytes: the start and 20 packs; the second upload stops at the fourth frame.
        Assert.Equal(1 + 20, firstUpload);
        Assert.Equal(firstUpload + 4, dock.Sent.Count(f => f[2] is DockCommands.UploadStart or DockCommands.UploadPack));
        Assert.Contains(100, percents);
        Assert.Null(runner.State!.UploadPercent);
        Assert.Equal(ResultKind.NoReply, stopped.Result);
    }

    [Fact]
    public async Task A_dock_that_goes_away_leaves_the_status()
    {
        await runner.StepAsync(CancellationToken.None);
        dock.Closed = true;
        finder.Gone = true;

        await runner.StepAsync(CancellationToken.None);

        Assert.Null(runner.State);
    }

    [Fact]
    public async Task A_dock_left_to_another_program_is_closed_and_sent_nothing_until_taken_back()
    {
        await runner.StepAsync(CancellationToken.None);
        int sentBefore = dock.Sent.Count;

        await runner.ReleaseAsync(true, CancellationToken.None);
        await runner.StepAsync(CancellationToken.None);
        var refused = await runner.RequestAsync(Option(DockOption.LightingSync, true), CancellationToken.None);

        Assert.True(runner.State!.Released);
        Assert.Null(runner.State.Info);
        Assert.Equal(sentBefore, dock.Sent.Count);
        Assert.Equal(ResultKind.NoDock, refused.Result);

        await runner.ReleaseAsync(false, CancellationToken.None);

        Assert.False(runner.State!.Released);
        Assert.NotNull(runner.State.Info);
    }

    [Fact]
    public async Task A_dock_released_at_start_is_never_opened()
    {
        using var released = new DockRunner(finder, processes, new ListLog(), released: true);

        await released.StepAsync(CancellationToken.None);

        Assert.True(released.State!.Released);
        Assert.Empty(dock.Sent);
    }

    private static Request Option(DockOption option, bool on)
    {
        return new Request(IpcProtocol.Version, 1, RequestKind.SetDockOption, Value: on ? 1 : 0, DockOption: option);
    }

    private sealed class FakeDock : IDockLink
    {
        public List<byte[]> Sent { get; } = [];

        public bool Closed { get; set; }

        public bool Refuse { get; set; }

        // Upload frames answered before the dock goes silent; null answers them all.
        public int? SilentAfter { get; set; }

        public event Action<DockPadState>? PadStateChanged
        {
            add { }
            remove { }
        }

        public Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, int attempts, CancellationToken cancel)
        {
            Sent.Add(frame);
            byte command = frame[2];
            if (command is DockCommands.UploadStart or DockCommands.UploadPack && SilentAfter-- <= 0)
            {
                return Task.FromResult<byte[]?>(null);
            }
            var reply = new byte[32];
            reply[0] = 0x5A;
            reply[1] = 0xA5;
            reply[2] = command;
            if (command == DockCommands.Heartbeat)
            {
                reply[16] = 0x10;
                reply[17] = 0x23;
                reply[20] = 1;
            }
            else if (command == DockCommands.ReadLed)
            {
                reply[4] = (byte)DockMode.WaveGradient;
            }
            else
            {
                reply[4] = Refuse ? (byte)1 : (byte)0;
            }
            return Task.FromResult<byte[]?>(reply);
        }

        public void Dispose()
        {
        }
    }

    private sealed class Finder(FakeDock dock) : IDockFinder
    {
        public bool Gone { get; set; }

        public bool Present() => !Gone;

        public IDockLink? Open() => Gone ? null : dock;
    }

    private sealed class Processes : IProcessScan
    {
        public bool SpaceStation { get; set; }

        public RunningApps? Scan() => new RunningApps(false, SpaceStation);
    }
}
