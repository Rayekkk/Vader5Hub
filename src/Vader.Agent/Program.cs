using System.Globalization;
using static Vader.Device.Win32Ui;

namespace Vader.Agent;

internal static unsafe class Program
{
    private const string MutexName = @"Local\Vader5Hub.Agent";
    // The service the installer creates (installer/Vader.iss).
    private const string ServiceName = "Vader5Hub";
    // uxtheme ordinals (Windows 10 1903+): SetPreferredAppMode(AllowDark) and FlushMenuThemes make the tray menu
    // follow the system light or dark mode.
    private const nint SetPreferredAppModeOrdinal = 135;
    private const nint FlushMenuThemesOrdinal = 136;
    private const int AppModeAllowDark = 1;

    private static int Main(string[] args)
    {
        if (args.Contains("--exit"))
        {
            return CloseRunningAgent();
        }
        using var mutex = new Mutex(false, MutexName, out bool createdNew);
        if (!createdNew)
        {
            return 0;
        }
        // What the agent writes belongs in %LocalAppData%.
        string logPath = Path.Combine(Vader.Device.AppFolders.User, "agent.log");
        Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
        string? moved = Vader.Device.AppFolders.MoveOldUser();
        _ = SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
        AllowDarkMenus();
        Action<string> log = message => Log(logPath, message);
        if (moved is not null)
        {
            log(moved);
        }
        // The program runs while its icon does: the icon starts the service.
        log(Vader.Device.ServiceStart.Run(ServiceName));
        using (var link = new ServiceLink(log))
        using (var tray = new TrayAgent(log, new TrayLanguage(), link))
        using (new PcAgent(link, log))
        {
            link.Start();
            TrayAgent.RunMessageLoop();
        }
        Log(logPath, "exit");
        return 0;
    }

    // Goes through the same path as the menu's Exit, so the icon is removed instead of left behind.
    private static int CloseRunningAgent()
    {
        nint window = FindWindow(TrayAgent.WindowClass, null);
        if (window == 0)
        {
            return 1;
        }
        _ = PostMessage(window, WM_CLOSE, 0, 0);
        return 0;
    }

    private static void AllowDarkMenus()
    {
        nint uxtheme = LoadLibraryEx("uxtheme.dll", 0, LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (uxtheme == 0)
        {
            return;
        }
        var setMode = (delegate* unmanaged<int, int>)GetProcAddress(uxtheme, SetPreferredAppModeOrdinal);
        var flush = (delegate* unmanaged<void>)GetProcAddress(uxtheme, FlushMenuThemesOrdinal);
        if (setMode != null)
        {
            _ = setMode(AppModeAllowDark);
        }
        if (flush != null)
        {
            flush();
        }
    }

    private static void Log(string path, string message)
    {
        string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
        try
        {
            File.AppendAllText(path, $"{stamp} {message}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // The log only serves measuring; the tray keeps running without it.
        }
    }
}
