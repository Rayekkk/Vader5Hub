using System.Globalization;
using System.Windows;
using Vader.App.Services;

namespace Vader.App;

internal static class Program
{
    private const string WindowMutex = @"Local\Vader5Hub.Window";

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--tray"))
        {
            return TrayRedirect.Run();
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Theme.Load(app, ThemeMode.System);
        if (args is ["--render-live", var liveFolder, ..])
        {
            // An optional language (de, fr, ...) renders the pages in it instead of the system's.
            CultureInfo culture = args.Length > 2 ? CultureInfo.GetCultureInfo(args[2]) : CultureInfo.CurrentUICulture;
            return LiveRenderer.RenderAll(app, liveFolder, culture);
        }

        if (args is ["--render-icon", var iconFile])
        {
            return IconRenderer.Render(app, iconFile);
        }

        if (args is ["--measure", var report, ..])
        {
            // The live window shows the renders' sample pad: no service, no pad, and pc.json stays untouched.
            var sample = new SampleConnection(SampleConnection.All[1].State);
            return StartupMeasure.Run(app, report, args.Contains("--software"), () => new MainWindow(sample, new MemoryPcStore()));
        }

        // One window per session: a second start (the tray icon, the Start menu) shows the first one.
        using var single = new Mutex(false, WindowMutex, out bool first);
        if (!first)
        {
            _ = Vader.Device.WindowFront.BringOther();
            return 0;
        }
        // pc.json and lights.json may still sit under the program's earlier name; the tray moves them too.
        _ = Vader.Device.AppFolders.MoveOldUser();
        // The tray icon comes back with the window when it was closed from its menu.
        _ = TrayRedirect.Run();
        // The window is the service's client only while open; closing it ends the process.
        using var connection = new BridgeConnection(WindowLog.At(Diagnostics.WindowLog));
        var window = new MainWindow(connection);
        connection.Start();
        // Only the installed window asks GitHub; the renders and the measuring run never do.
        _ = window.Model.Hardware.Update.CheckCommand.ExecuteAsync(null);
        window.Closed += (_, _) => app.Shutdown();
        window.Show();
        return app.Run();
    }
}
