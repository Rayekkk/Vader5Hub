using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.App.Views;
using Vader.Core.PcSide;

namespace Vader.App;

// The settings window, on the connection Program opens for it.
internal sealed class MainWindow : Window
{
    // The smallest window every page is laid out for (the narrow renders use it).
    internal const double SmallestWidth = 960;
    internal const double SmallestHeight = 600;

    private readonly IBridgeConnection connection;
    private readonly IPcStore pcStore;
    private ConnectionView view;
    private DispatcherTicker ticker;
    private DispatcherTicker dockTicker;

    // pcStore: the user's pc.json unless a measurement passes one that stays in memory.
    internal MainWindow(IBridgeConnection connection, IPcStore? pcStore = null)
    {
        Title = "Vader5 Hub";
        Width = 1200;
        Height = 780;
        MinWidth = SmallestWidth;
        MinHeight = SmallestHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        this.connection = connection;
        this.pcStore = pcStore ?? new Vader.Device.PcSettingsFile();
        Model = Build(ShellPage.Overview);
    }

    internal ShellViewModel Model { get; private set; }

    [MemberNotNull(nameof(view), nameof(ticker), nameof(dockTicker))]
    private ShellViewModel Build(ShellPage page)
    {
        view = new ConnectionView(connection);
        ticker = new DispatcherTicker();
        dockTicker = new DispatcherTicker();
        // The window is built before Application.Run installs a SynchronizationContext; without this one the service's
        // updates would run on the pipe thread, where touching a control throws.
        var model = new ShellViewModel(view, UiTexts.For(Vader.Device.LanguageFile.Read(), CultureInfo.CurrentUICulture), new DispatcherSynchronizationContext(Dispatcher), OpenFolder,
            rumble: new XInputTest(), ticker: ticker, pcStore: pcStore,
            gameSource: new GameSource("*.exe|*.exe"), profileFiles: new ProfileFiles(),
            support: new SupportServices(new FirmwareServer(), new SpaceStationApp(), new DiagnosticsFile(), new AppUpdates(), new WindowLanguage(ApplyLanguage)),
            lights: new LightServices(new Vader.Device.LightPresetsFile(), new WindowsColorPicker()),
            dock: new DockServices(new WindowsColorPicker(), DockServices.AskForPicture, DockServices.ReadFactoryAnimation, dockTicker))
        {
            Page = page,
        };
        Content = new Shell { DataContext = model };
        return model;
    }

    // The pages are built in one language, so a new one rebuilds them on the page the user is on. The language list that
    // asked sits inside the old pages, so the rebuild waits until its selection has finished.
    private void ApplyLanguage()
    {
        _ = Dispatcher.InvokeAsync(() =>
        {
            view.Detach();
            ticker.Pause();
            dockTicker.Pause();
            Model = Build(Model.Page);
            _ = Model.Hardware.Update.CheckCommand.ExecuteAsync(null);
        });
    }

    private static void OpenFolder(string folder)
    {
        using var _ = Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
    }
}
