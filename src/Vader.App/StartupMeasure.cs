using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Vader.App.ViewModels;

namespace Vader.App;

// Time from process start to the first rendered frame, and memory once idle, written to a report file. It measures
// the settings window unconnected, so nothing reaches a service or the pad.
internal static class StartupMeasure
{
    private static readonly TimeSpan IdleWait = TimeSpan.FromSeconds(3);

    internal static int Run(Application app, string report, bool software, Func<Window> open)
    {
        if (software)
        {
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        }

        Window window = open();
        window.ContentRendered += (_, _) => OnFirstFrame(app, report, software);
        window.Show();
        return app.Run();
    }

    private static void OnFirstFrame(Application app, string report, bool software)
    {
        var process = Process.GetCurrentProcess();
        var firstFrame = DateTime.Now - process.StartTime;
        var timer = new DispatcherTimer { Interval = IdleWait };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            process.Refresh();
            string line = $"render={(software ? "software" : "hardware")} tier={RenderCapability.Tier >> 16} " +
                $"first_frame_ms={firstFrame.TotalMilliseconds:F0} private_mb={process.PrivateMemorySize64 / 1048576.0:F1} " +
                $"working_set_mb={process.WorkingSet64 / 1048576.0:F1}";
            File.AppendAllText(report, line + Environment.NewLine);
            _ = PagesThenStopAsync(app, report);
        };
        timer.Start();
    }

    // Each page opened twice, in milliseconds until it is laid out and drawn (first and next visit).
    private static async Task PagesThenStopAsync(Application app, string report)
    {
        if (app.Windows.OfType<Window>().FirstOrDefault()?.Content is FrameworkElement { DataContext: ShellViewModel shell })
        {
            var times = new List<string>();
            foreach (ShellPage page in Enum.GetValues<ShellPage>().Where(p => p != ShellPage.Overview))
            {
                double first = await ShowAsync(shell, page);
                _ = await ShowAsync(shell, ShellPage.Overview);
                double next = await ShowAsync(shell, page);
                times.Add($"{page}={first:F0}/{next:F0}");
            }
            File.AppendAllText(report, "  pages_ms " + string.Join(' ', times) + Environment.NewLine);
        }
        app.Shutdown();
    }

    private static async Task<double> ShowAsync(ShellViewModel shell, ShellPage page)
    {
        var watch = Stopwatch.StartNew();
        shell.Page = page;
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
        return watch.Elapsed.TotalMilliseconds;
    }
}
