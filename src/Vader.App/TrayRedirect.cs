using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Vader.App;

// Starts the tray icon (Vader5HubAgent.exe next to this file) when it is not running: whenever the window opens, and for the
// per-user autostart entries of earlier versions, which run the window with --tray and then show nothing else.
internal static class TrayRedirect
{
    // Vader.Agent's single-instance mutex.
    private const string AgentMutex = @"Local\Vader5Hub.Agent";
    private const string AgentExe = "Vader5HubAgent.exe";

    public static int Run()
    {
        if (AgentRunning())
        {
            return 0;
        }
        try
        {
            using Process? agent = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, AgentExe)) { UseShellExecute = false });
            return 0;
        }
        catch (Win32Exception)
        {
            return 1;
        }
    }

    private static bool AgentRunning()
    {
        try
        {
            if (!Mutex.TryOpenExisting(AgentMutex, out Mutex? mutex))
            {
                return false;
            }
            mutex.Dispose();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            // It exists; only another account's process could have made it.
            return true;
        }
    }
}
