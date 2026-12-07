using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Device;

namespace Vader.Service;

// What the service does, whether the SCM or a console runs it.
// stop ends the whole service, for the tray's Exit.
internal sealed class BridgeHost(FileLog log, string mode, SettingsStore settings, SessionPorts ports, Action stop) : IDisposable
{
    private SessionRunner? runner;
    private DockRunner? dock;
    private DeviceWatcher? watcher;
    private ChannelHub? hub;
    private PipeServer? pipe;

    public void Start()
    {
        log.Write($"start ({mode}), pid {Environment.ProcessId}");
        // Its own process scan: the session's reuses buffers from the session loop only.
        dock = new DockRunner(ports.Dock ?? new NoDock(), new ProcessScan(), log, settings.Load().DockReleased);
        runner = new SessionRunner(new SessionDriver(ports, log), PadRequestsFor(ports), settings, log, new SpaceStationSwitch(log), dock);
        runner.Start();
        dock.Start();
        watcher = new DeviceWatcher(log, runner.Wake);
        hub = new ChannelHub(runner, log, stop);
        pipe = new PipeServer(hub, log);
        pipe.Start();
    }

    private PadRequests PadRequestsFor(SessionPorts ports)
    {
        var backups = new FileBackupStore(Path.Combine(settings.Folder, "backups"), log);
        var writes = new LiveWrites(new BlockCache(), backups, new Random(), ports.Clock, () => DateTime.Now, log);
        return new PadRequests(new PadEditor(writes, backups, log), writes, log);
    }

    public void Dispose()
    {
        if (runner is null)
        {
            return;
        }
        pipe?.Dispose();
        hub?.Dispose();
        watcher?.Dispose();
        runner.Dispose();
        runner = null;
        dock?.Dispose();
        log.Write("stop");
    }
}
