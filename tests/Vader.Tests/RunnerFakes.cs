using Vader.Core;
using Vader.Core.Session;
using Vader.Protocol;
using Vader.Service;

namespace Vader.Tests;

// A pad on the dongle whose command channel answers at once; Steam takes it on a 0x11 on while Steam runs
//.
internal sealed class FakePad : IPadOpener, IPadLink
{
    private readonly Lock gate = new();
    private readonly List<string> sent = [];

    public bool Answers { get; set; } = true;
    public bool SteamRunning { get; set; }
    public bool ThirdParty { get; private set; }
    public string Owner { get; private set; } = "";
    public int Opens { get; private set; }
    public bool Open { get; private set; }

    public string Name => "MI_01";

    public string[] Sent
    {
        get
        {
            lock (gate)
            {
                return [.. sent];
            }
        }
    }

    public Task<IPadLink?> OpenAsync(CancellationToken stop)
    {
        Opens++;
        Open = Answers;
        return Task.FromResult<IPadLink?>(Answers ? this : null);
    }

    public Task<PadInfo?> InfoAsync(CancellationToken stop)
    {
        Record("info");
        PadInfo info = new(0x82, Protocol.PadConnection.Dongle, 0x04, BatteryState.Discharging, 4, 0x7154, 0x0467);
        return Task.FromResult(Answers ? info : null);
    }

    public Task<bool> SetThirdPartyAsync(bool on, CancellationToken stop)
    {
        Record(on ? "on" : "off");
        if (Answers)
        {
            ThirdParty = on;
            Owner = on && SteamRunning ? SessionTimings.SteamOwner : "";
        }
        return Task.FromResult(Answers);
    }

    public Task<PadStatus?> StatusAsync(CancellationToken stop)
    {
        Record("status");
        return Task.FromResult(Answers ? new PadStatus(true, false, false, false, ThirdParty, Owner) : null);
    }

    public Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        byte command = frame[Frame.CommandIndex];
        Record($"0x{command:X2}");
        // Only the live mode flags are acknowledged; stored data and 0xA1 stay silent.
        bool acked = Answers && command == Commands.SetStatus;
        return Task.FromResult(acked ? TestData.Hex($"5A-A5-{command:X2}-01-00") : null);
    }

    public Task<byte[][]?> RequestPacketsAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        Record($"0x{frame[Frame.CommandIndex]:X2}");
        return Task.FromResult<byte[][]?>(null);
    }

    public FakeInput? Input { get; set; }

    public IInputSource? OpenInput()
    {
        Record("open input");
        return Input;
    }

    public void Dispose()
    {
        Open = false;
    }

    private void Record(string command)
    {
        lock (gate)
        {
            sent.Add(command);
        }
    }
}

internal sealed class FakeDevices : IPadScan, IProcessScan
{
    private const string Root = @"USB\VID_37D7&PID_2401\Flydigi_Vader_5_Pro";
    private const string Function = @"USB\VID_37D7&PID_2401&MI_00\7&1&0000";
    private const string Child = @"HID\VID_37D7&PID_2401&IG_00\8&1&0000";

    public bool PadPresent { get; set; } = true;
    public bool Steam { get; set; }
    public bool SpaceStation { get; set; }

    public PadScan? Scan()
    {
        return PadPresent ? new PadScan([Root], [Function, Child]) : new PadScan([], []);
    }

    RunningApps? IProcessScan.Scan()
    {
        return new RunningApps(Steam, SpaceStation);
    }
}

// Holds the rule whenever the session asks for it.
internal sealed class FakeHiding : IHiding
{
    public bool Held { get; private set; }
    public bool Recovered { get; private set; }

    public HidingState Observe(long now)
    {
        return Held ? HidingState.Held : HidingState.None;
    }

    public void Apply(bool hide, PadScan scan, long now)
    {
        Held = hide;
    }

    public void Recover()
    {
        Recovered = true;
    }
}

// Input reports the test feeds; reading waits for the next one.
internal sealed class FakeInput : IInputSource
{
    private readonly System.Threading.Channels.Channel<byte[]> reports = System.Threading.Channels.Channel.CreateUnbounded<byte[]>();

    public bool Disposed { get; private set; }

    public void Feed(byte[] report)
    {
        reports.Writer.TryWrite(report);
    }

    public async Task<byte[]> ReadAsync(CancellationToken cancel)
    {
        return await reports.Reader.ReadAsync(cancel);
    }

    public void Dispose()
    {
        Disposed = true;
    }
}

internal sealed class MemoryBackups : IBackupStore
{
    public Dictionary<string, byte[]> Files { get; } = [];
    public bool Fails { get; set; }

    public bool Exists(string name)
    {
        return Files.ContainsKey(name);
    }

    public bool Write(string name, byte[] bytes)
    {
        if (Fails)
        {
            return false;
        }
        Files[name] = (byte[])bytes.Clone();
        return true;
    }

    public IReadOnlyList<string> List()
    {
        return [.. Files.Keys];
    }

    public byte[]? Read(string name)
    {
        return Files.TryGetValue(name, out var bytes) ? bytes : null;
    }
}

internal sealed class ListLog : ILog
{
    private readonly Lock gate = new();
    private readonly List<string> lines = [];

    public string[] Lines
    {
        get
        {
            lock (gate)
            {
                return [.. lines];
            }
        }
    }

    public void Write(string message)
    {
        lock (gate)
        {
            lines.Add(message);
        }
    }
}
