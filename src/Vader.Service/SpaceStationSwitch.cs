using System.Diagnostics;
using Microsoft.Win32;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Service;

// Space Station's background service opens the pad whenever it runs, even with its window closed, and Windows starts
// it with every boot while its start type is Automatic. Stopping it and setting it to Disabled,
// on the user's request, goes through sc.exe, which LocalSystem may run.
internal interface ISpaceStation
{
    SpaceStationStart Start();

    Task<bool> SetAsync(bool enabled, CancellationToken cancel);
}

internal sealed class SpaceStationSwitch(ILog log) : ISpaceStation
{
    private const string ServiceName = "Flydigi Space Station Service";
    private const string ServiceKey = @"SYSTEM\CurrentControlSet\Services\" + ServiceName;
    // SERVICE_AUTO_START, SERVICE_DEMAND_START, SERVICE_DISABLED.
    private const int AutoStart = 2;
    private const int DemandStart = 3;
    private const int DisabledStart = 4;
    private const int ScTimeoutMs = 15000;
    private const int ExitWaitMs = 5000;
    // Space Station's service and its window, as ProcessScan finds them.
    private static readonly string[] Processes = ["SpaceStationService", "Flydigi Space Station"];

    public SpaceStationStart Start()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(ServiceKey);
        if (key is null)
        {
            return SpaceStationStart.Missing;
        }
        return key.GetValue("Start") switch
        {
            AutoStart => SpaceStationStart.Automatic,
            DemandStart => SpaceStationStart.Manual,
            DisabledStart => SpaceStationStart.Disabled,
            _ => SpaceStationStart.Manual,
        };
    }

    public Task<bool> SetAsync(bool enabled, CancellationToken cancel)
    {
        return Task.Run(() => enabled ? Enable() : Disable(), cancel);
    }

    private bool Enable()
    {
        if (Start() == SpaceStationStart.Missing || !Sc("config", ServiceName, "start=", "auto"))
        {
            return false;
        }
        // A service that is already running answers 1056; the start type is what matters.
        _ = Sc("start", ServiceName);
        log.Write("Space Station's service set to Automatic and started");
        return true;
    }

    private bool Disable()
    {
        if (Start() == SpaceStationStart.Missing || !Sc("config", ServiceName, "start=", "disabled"))
        {
            return false;
        }
        // A stopped service answers 1062; leftover processes are ended below either way.
        _ = Sc("stop", ServiceName);
        foreach (string name in Processes)
        {
            End(name);
        }
        log.Write("Space Station's service stopped and set to Disabled");
        return true;
    }

    private void End(string name)
    {
        foreach (Process process in Process.GetProcessesByName(name))
        {
            using (process)
            {
                try
                {
                    if (!process.WaitForExit(ExitWaitMs))
                    {
                        process.Kill();
                        log.Write($"ended the leftover {name} process");
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    log.Write($"ending {name} failed: {ex.Message}");
                }
            }
        }
    }

    private bool Sc(params string[] arguments)
    {
        var start = new ProcessStartInfo("sc.exe") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        using Process? sc = Process.Start(start);
        if (sc is null)
        {
            return false;
        }
        string output = sc.StandardOutput.ReadToEnd();
        if (!sc.WaitForExit(ScTimeoutMs) || sc.ExitCode != 0)
        {
            log.Write($"sc {string.Join(' ', arguments)} failed: {output.Trim()}");
            return false;
        }
        return true;
    }
}

// Tests and the console without a pad: Space Station is not there to change.
internal sealed class NoSpaceStation : ISpaceStation
{
    public SpaceStationStart Start()
    {
        return SpaceStationStart.Missing;
    }

    public Task<bool> SetAsync(bool enabled, CancellationToken cancel)
    {
        return Task.FromResult(false);
    }
}
