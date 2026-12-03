using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Settings page: the pad's settings kept outside the profiles and the program's row.
public sealed partial class HardwareViewModel : ObservableObject
{
    private readonly IBridgeConnection connection;
    private readonly UiTexts all;
    private readonly Action<string> openFolder;
    private bool showingSpaceStation;

    public HardwareViewModel(IBridgeConnection connection, UiTexts texts, Action<string> openFolder, SupportServices support, Func<DateTime> now)
    {
        this.connection = connection;
        this.openFolder = openFolder;
        all = texts;
        DeviceTexts t = texts.Device;
        Precision = new ChoiceItem(HardwareSetting.StickPrecision, t.Precision, t.PrecisionDetail, t.PrecisionNames, HardwareSettings.PrecisionChoices.ToArray(), OnChange);
        Sensitivity = new ChoiceItem(HardwareSetting.StickSensitivity, t.Sensitivity, t.SensitivityDetail, t.SensitivityNames, HardwareSettings.SensitivityChoices.ToArray(), OnChange);
        Sleep = new ChoiceItem(HardwareSetting.Sleep, t.Sleep, t.SleepDetail, t.SleepNames, HardwareSettings.SleepChoices.ToArray(), OnChange);
        Debounce = new ToggleItem(HardwareSetting.StickDebounce, t.Debounce, t.DebounceDetail, OnChange);
        Calibration = new ToggleItem(HardwareSetting.StickAutoCalibration, t.Calibration, t.CalibrationDetail, OnChange);
        Rebound = new ToggleItem(HardwareSetting.StickRebound, t.Rebound, t.ReboundDetail, OnChange);
        FastSwap = new ToggleItem(HardwareSetting.FastSwap, t.FastSwap, t.FastSwapDetail, OnChange);
        TurboKey = new ToggleItem(HardwareSetting.TurboSwitch, t.TurboKey, t.TurboKeyDetail, OnChange);
        Version = $"Vader5 Hub {Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? ""}";
        Firmware = new FirmwareViewModel(connection, support.Server, support.SpaceStation, t.Support, texts.Profiles.Culture, now);
        Language = new LanguageViewModel(support.Language ?? new NoLanguageChoice(), t.Support);
        Update = new AppUpdateViewModel(support.Updates ?? new NoAppUpdates(), t.Support.Update, texts.Profiles.Culture);
        Diagnostics = new DiagnosticsViewModel(connection, support.Diagnostics, t.Support, Version, now);
    }

    public DeviceTexts Texts => all.Device;

    public ChoiceItem Precision { get; }

    public ChoiceItem Sensitivity { get; }

    public ChoiceItem Sleep { get; }

    public ToggleItem Debounce { get; }

    public ToggleItem Calibration { get; }

    public ToggleItem Rebound { get; }

    public ToggleItem FastSwap { get; }

    public ToggleItem TurboKey { get; }

    public string Version { get; }

    public FirmwareViewModel Firmware { get; }

    public AppUpdateViewModel Update { get; }

    public LanguageViewModel Language { get; }

    public DiagnosticsViewModel Diagnostics { get; }

    public static string LogFolder => Vader.Device.AppFolders.Machine;

    [ObservableProperty]
    public partial string ServiceLine { get; set; } = "";

    [ObservableProperty]
    public partial bool Loaded { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    // Space Station's background service (installed, and allowed to start with Windows); changed only by the user.
    [ObservableProperty]
    public partial bool SpaceStationInstalled { get; set; }

    [ObservableProperty]
    public partial bool SpaceStationOn { get; set; }

    private IEnumerable<HardwareItem> Items => [Precision, Sensitivity, Sleep, Debounce, Calibration, Rebound, FastSwap, TurboKey];

    internal void OnState(ServiceState state)
    {
        Firmware.OnState(state);
        ServiceLine = state.Online ? Texts.ServiceRuns : Texts.ServiceDown;
        ShowSpaceStation(state.Status?.SpaceStation ?? SpaceStationStart.Missing);
        if (state.Status is not { Connected: true })
        {
            Show(null);
        }
    }

    internal Task ShowAsync()
    {
        Message = "";
        return ReadAsync();
    }

    private async Task ReadAsync()
    {
        ServerMessage reply = await connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.ReadHardware)).ConfigureAwait(true);
        Show(reply.Result == ResultKind.Ok ? reply.Data?.Hardware : null);
    }

    // Off stops the service and keeps it from starting with Windows; on lets it start again (the service does both).
    internal async Task SetSpaceStationAsync(bool on)
    {
        var request = new Request(IpcProtocol.Version, 0, RequestKind.SetSpaceStation, Value: on ? 1 : 0);
        ServerMessage reply = await connection.SendAsync(request).ConfigureAwait(true);
        Message = reply.Result == ResultKind.Ok ? Texts.Applied : all.Profiles.Refusal(reply.Result);
        ShowSpaceStation(reply.Status?.SpaceStation ?? SpaceStationStart.Missing);
    }

    partial void OnSpaceStationOnChanged(bool value)
    {
        if (!showingSpaceStation)
        {
            _ = SetSpaceStationAsync(value);
        }
    }

    private void ShowSpaceStation(SpaceStationStart start)
    {
        showingSpaceStation = true;
        SpaceStationInstalled = start != SpaceStationStart.Missing;
        SpaceStationOn = start is SpaceStationStart.Automatic or SpaceStationStart.Manual;
        showingSpaceStation = false;
    }

    [RelayCommand]
    private void OpenLogs()
    {
        openFolder(LogFolder);
    }

    private void OnChange(HardwareSetting setting, int value)
    {
        _ = ChangeAsync(setting, value);
    }

    private async Task ChangeAsync(HardwareSetting setting, int value)
    {
        var request = new Request(IpcProtocol.Version, 0, RequestKind.ChangeHardware, Setting: setting, Value: value);
        ServerMessage reply = await connection.SendAsync(request).ConfigureAwait(true);
        Message = reply.Result == ResultKind.Ok ? Texts.Applied : all.Profiles.Refusal(reply.Result);
        // The reply carries the pad's settings after the change; without one the last known values stay.
        if (reply.Data?.Hardware is { } after)
        {
            Show(after);
        }
        else
        {
            await ReadAsync().ConfigureAwait(true);
        }
    }

    private void Show(HardwareSettings? hardware)
    {
        Loaded = hardware is not null;
        foreach (HardwareItem item in Items)
        {
            item.Show(hardware?.Value(item.Setting));
        }
    }
}
