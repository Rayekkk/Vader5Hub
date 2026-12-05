using System.ServiceProcess;
using Vader.Core;
using Vader.Device;

namespace Vader.Service;

internal static class Program
{
    // The service name the installer creates (installer/Vader.iss); its data folder is AppFolders.Machine.
    private const string ServiceName = "Vader5Hub";
    private const string ConsoleStopEventName = @"Local\Vader5Hub.ConsoleStop";
    private const string LogFileName = "service.log";
    private const string SettingsFileName = "settings.json";
    private const string JournalFileName = "hiding.json";

    private static int Main(string[] args)
    {
        string dataFolder = AppFolders.Machine;
        if (args.Contains("--stop"))
        {
            return SignalConsoleStop();
        }
        if (args.Contains("--uninstall-cleanup"))
        {
            return UninstallCleanup.Run(ServiceName, dataFolder, Path.Combine(dataFolder, JournalFileName));
        }
        if (args.Contains("--console"))
        {
            RunConsole(args.Contains("--no-pad"));
            return 0;
        }
        // Before the log: a folder the log created would inherit ProgramData's rights, which let users write.
        string? folderError = CreateDataFolder(dataFolder);
        var log = new FileLog(Path.Combine(dataFolder, LogFileName));
        if (folderError is not null)
        {
            // The service still runs; settings fall back to defaults and saving logs its own failure.
            log.Write($"data folder not created: {folderError}");
        }
        // Before the settings are read: they may still sit under the program's earlier name.
        if (AppFolders.MoveOldMachine() is { } moved)
        {
            log.Write(moved);
        }
        var settings = new SettingsStore(Path.Combine(dataFolder, SettingsFileName), log);
        BridgeService? running = null;
        // ServiceBase.Stop runs OnStop and reports a clean stop, so the SCM's failure actions do not start it again.
        using var service = new BridgeService(ServiceName, new BridgeHost(log, "service", settings, DevicePorts(dataFolder, log), () => running?.Stop()));
        running = service;
        ServiceBase.Run(service);
        return 0;
    }

    // Console mode is for measuring and debugging; it stops on Ctrl+C or on "--stop" from another process. It runs as
    // the user, so its log, settings and hiding record live in the user's temp folder, apart from the installed
    // service's. With --no-pad it opens neither the pad nor HidHide.
    private static void RunConsole(bool noPad)
    {
        using var stop = new EventWaitHandle(false, EventResetMode.ManualReset, ConsoleStopEventName);
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Set();
        };
        string folder = Path.Combine(Path.GetTempPath(), AppFolders.Name);
        var log = new FileLog(Path.Combine(folder, LogFileName));
        var settings = new SettingsStore(Path.Combine(folder, SettingsFileName), log);
        SessionPorts ports = noPad ? NoPadPorts() : DevicePorts(folder, log);
        using var host = new BridgeHost(log, noPad ? "console, no pad" : "console", settings, ports, () => stop.Set());
        host.Start();
        stop.WaitOne();
    }

    private static SessionPorts DevicePorts(string folder, ILog log)
    {
        var setup = new HideSetup(new HidHideDriver(), Path.Combine(folder, JournalFileName), Environment.ProcessPath ?? "", log,
            root => DeviceTree.Descendants(root).Select(d => d.InstanceId));
        return new SessionPorts(new DevicePadScan(), new ProcessScan(), new HidPadOpener(), new HidingControl(setup),
            () => Environment.TickCount64, new HidDockFinder());
    }

    private static SessionPorts NoPadPorts()
    {
        var none = new NoPadScan();
        return new SessionPorts(none, new ProcessScan(), none, none, () => Environment.TickCount64);
    }

    private static string? CreateDataFolder(string folder)
    {
        try
        {
            SettingsStore.CreateProtectedFolder(folder);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    private static int SignalConsoleStop()
    {
        if (!EventWaitHandle.TryOpenExisting(ConsoleStopEventName, out EventWaitHandle? stop))
        {
            return 1;
        }
        using (stop)
        {
            stop.Set();
        }
        return 0;
    }
}
