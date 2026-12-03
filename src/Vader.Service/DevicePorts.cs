using Vader.Core;
using Vader.Device;
using Vader.Protocol;

namespace Vader.Service;

internal sealed class DevicePadScan : IPadScan
{
    public PadScan? Scan()
    {
        if (DeviceTree.PadRoots() is not { } roots)
        {
            return null;
        }
        return new PadScan(roots, roots.Count == 1 ? XInputOf(roots[0]) : []);
    }

    private static string[] XInputOf(string root)
    {
        try
        {
            return DeviceTree.Descendants(root).Select(d => d.InstanceId).Where(DevicePolicy.IsXInputInstance).ToArray();
        }
        catch (IOException)
        {
            // Removed between both queries; the next scan sees it gone.
            return [];
        }
    }
}

// Called from the session loop only, so its buffers are reused.
internal sealed class ProcessScan : IProcessScan
{
    // Image names: Steam's client, and Space Station's service and window as earlier versions detected them.
    private static readonly string[] Names = ["steam.exe", "SpaceStationService.exe", "Flydigi Space Station.exe"];
    private readonly RunningProcesses processes = new();
    private readonly bool[] found = new bool[Names.Length];

    public RunningApps? Scan()
    {
        if (!processes.Find(Names, found))
        {
            return null;
        }
        return new RunningApps(found[0], found[1] || found[2]);
    }
}

internal sealed class HidPadOpener : IPadOpener
{
    public async Task<IPadLink?> OpenAsync(CancellationToken stop)
    {
        PadChannel? channel = await CommandChannel.FindAsync(HidDevice.Enumerate(), stop).ConfigureAwait(false);
        return channel is null ? null : new HidPadLink(channel);
    }
}

internal sealed class HidPadLink(PadChannel channel) : IPadLink
{
    // Space Station waits 500 ms per try; the session retries on its own schedule.
    private const int TimeoutMs = CommandChannel.InfoTimeoutMs;

    public string Name => channel.Device.Interface ?? channel.Device.Path;

    public async Task<PadInfo?> InfoAsync(CancellationToken stop)
    {
        byte[]? reply = await RequestAsync(Commands.Info(), stop).ConfigureAwait(false);
        return reply is null ? null : Parse(reply, r => PadInfo.Parse(r));
    }

    public async Task<bool> SetThirdPartyAsync(bool on, CancellationToken stop)
    {
        return await RequestAsync(Commands.SetStatusFlags(thirdParty: on), stop).ConfigureAwait(false) is not null;
    }

    public async Task<PadStatus?> StatusAsync(CancellationToken stop)
    {
        byte[]? reply = await RequestAsync(Commands.Status(), stop).ConfigureAwait(false);
        return reply is null ? null : Parse(reply, r => PadStatus.Parse(r));
    }

    public void Dispose()
    {
        channel.Dispose();
    }

    private static T? Parse<T>(byte[] reply, Func<byte[], T> parse)
        where T : class
    {
        try
        {
            return parse(reply);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    // An unplugged pad fails writes with IOException; to the session that is a missing reply.
    public async Task<byte[]?> RequestAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        try
        {
            return await channel.RequestAsync(frame, timeoutMs, stop).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return null;
        }
    }

    public async Task<byte[][]?> RequestPacketsAsync(byte[] frame, int timeoutMs, CancellationToken stop)
    {
        try
        {
            return await channel.RequestPacketsAsync(frame, timeoutMs, stop).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return null;
        }
    }

    private Task<byte[]?> RequestAsync(byte[] frame, CancellationToken stop)
    {
        return RequestAsync(frame, TimeoutMs, stop);
    }

    public IInputSource? OpenInput()
    {
        try
        {
            return new HidInputSource(InputReader.Open(channel.Device));
        }
        catch (IOException)
        {
            return null;
        }
    }
}

internal sealed class HidInputSource(InputReader reader) : IInputSource
{
    public Task<byte[]> ReadAsync(CancellationToken cancel)
    {
        return reader.ReadAsync(cancel);
    }

    public void Dispose()
    {
        reader.Dispose();
    }
}

// --console --no-pad: the service runs (pipe, settings, Steam detection) without opening the pad or HidHide.
internal sealed class NoPadScan : IPadScan, IPadOpener, IHiding
{
    public bool Held => false;

    public PadScan? Scan()
    {
        return new PadScan([], []);
    }

    public Task<IPadLink?> OpenAsync(CancellationToken stop)
    {
        return Task.FromResult<IPadLink?>(null);
    }

    public Core.Session.HidingState Observe(long now)
    {
        return Core.Session.HidingState.None;
    }

    public void Apply(bool hide, PadScan scan, long now)
    {
    }

    public void Recover()
    {
    }
}
