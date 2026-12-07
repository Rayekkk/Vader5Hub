using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Vader.App.Services;
using Vader.App.ViewModels;
using Vader.App.Views;
using Vader.Core.PcSide;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace Vader.App;

// The settings window, on the connection Program opens for it.
internal sealed class MainWindow : FluentWindow
{
    // The smallest window every page is laid out for (the narrow renders use it).
    internal const double SmallestWidth = 960;
    internal const double SmallestHeight = 600;

    private readonly IBridgeConnection connection;
    private readonly IPcStore pcStore;
    // Holds the pages under the title bar; a new language replaces what it holds.
    private readonly Border pageHost = new();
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
        ExtendsContentIntoTitleBar = true;
        WindowBackdropType = Theme.Backdrop;
        Content = Chrome();
        // The window follows a light/dark switch in Windows while it is open.
        SystemThemeWatcher.Watch(this, Theme.Backdrop, updateAccents: true);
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
        pageHost.Child = new Shell { DataContext = model };
        return model;
    }

    // The title bar replaces the window's own, so the backdrop reaches the top edge.
    private Grid Chrome()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        var icon = new BitmapImage(new Uri("pack://application:,,,/Vader5Hub;component/Assets/AppIcon.png"));
        root.Children.Add(new TitleBar { Title = Title, Icon = new ImageIcon { Source = icon } });
        Grid.SetRow(pageHost, 1);
        root.Children.Add(pageHost);
        return root;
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
