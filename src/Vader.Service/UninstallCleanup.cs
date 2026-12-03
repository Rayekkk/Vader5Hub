using System.ComponentModel;
using System.Security.Principal;
using System.ServiceProcess;
using Vader.Device;

namespace Vader.Service;

// "Vader5HubService.exe --uninstall-cleanup", run by the uninstaller (installer/Vader.iss): lifts the hiding rule this build
// recorded and logs to setup.log. Never opens the pad, never starts or deletes the service, shows no window.
internal static class UninstallCleanup
{
    private const int Done = 0;
    private const int Failed = 1;
    private const int ServiceActive = 2;
    private const int NotElevated = 5;
    private const int ServiceDoesNotExist = 1060;
    // The uninstaller allows 30 s; this leaves room for starting and logging.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(25);

    public static int Run(string serviceName, string dataFolder, string journalPath)
    {
        if (!IsElevated())
        {
            return NotElevated;
        }
        FileLog log;
        try
        {
            SettingsStore.CreateProtectedFolder(dataFolder);
            log = new FileLog(Path.Combine(dataFolder, "setup.log"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Failed;
        }
        log.Write($"uninstall cleanup, pid {Environment.ProcessId}");
        int result = Clean(serviceName, journalPath, log);
        log.Write($"uninstall cleanup exit code {result}");
        return result;
    }

    private static int Clean(string serviceName, string journalPath, FileLog log)
    {
        try
        {
            if (ServiceState(serviceName) is { } state)
            {
                log.Write($"service {serviceName} is {state}; nothing changed");
                return ServiceActive;
            }
            var lift = Task.Run(() => LiftHiding(journalPath, log));
            if (!lift.Wait(Limit))
            {
                log.Write("lifting the hiding rule did not finish in time");
                return Failed;
            }
            // Space Station: this build never changes its start type, so there is nothing to give back.
            log.Write("Flydigi Space Station start type: not changed by this build");
            return Done;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or AggregateException)
        {
            log.Write($"cleanup failed: {(ex as AggregateException)?.InnerException?.Message ?? ex.Message}");
            return Failed;
        }
    }

    // Null when the service is stopped or not installed.
    private static ServiceControllerStatus? ServiceState(string serviceName)
    {
        using var service = new ServiceController(serviceName);
        try
        {
            ServiceControllerStatus status = service.Status;
            return status == ServiceControllerStatus.Stopped ? null : status;
        }
        catch (InvalidOperationException ex) when (ex.InnerException is Win32Exception { NativeErrorCode: ServiceDoesNotExist })
        {
            return null;
        }
    }

    private static void LiftHiding(string journalPath, FileLog log)
    {
        if (!File.Exists(journalPath))
        {
            log.Write("no hiding rule recorded");
            return;
        }
        var hidHide = new HidHideDriver();
        if (!hidHide.IsInstalled)
        {
            // Its rules went with the driver; the record stays for a later install's recovery.
            log.Write("a hiding rule is recorded but HidHide is not installed; nothing to lift");
            return;
        }
        string appPath = Environment.ProcessPath ?? "";
        // Logs what it removed; a record of another installation throws and fails the cleanup.
        HideLease.Recover(new HideSetup(hidHide, journalPath, appPath, log, root => DeviceTree.Descendants(root).Select(d => d.InstanceId)));
    }

    private static bool IsElevated()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
