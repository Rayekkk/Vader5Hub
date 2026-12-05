using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core;
using Vader.Core.Ipc;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The window's state: the service's status as text, the Steam mode and the pad's profile slots.
public sealed partial class ShellViewModel : ObservableObject
{
    private const string NoValue = "—";

    private readonly IBridgeConnection connection;
    private readonly UiThread ui;
    private int modeIndex;
    private bool titlesRead;

    [ObservableProperty]
    public partial StatusView Status { get; set; }

    [ObservableProperty]
    public partial string PadLine { get; set; } = "";

    [ObservableProperty]
    public partial string Battery { get; set; } = NoValue;

    [ObservableProperty]
    public partial bool BatteryLow { get; set; }

    [ObservableProperty]
    public partial string BatteryLowLine { get; set; } = "";

    [ObservableProperty]
    public partial string LinkLine { get; set; } = "";

    [ObservableProperty]
    public partial string PadFirmware { get; set; } = NoValue;

    [ObservableProperty]
    public partial string ReceiverFirmware { get; set; } = NoValue;

    [ObservableProperty]
    public partial string ActiveProfile { get; set; } = NoValue;

    [ObservableProperty]
    public partial string ModeHint { get; set; } = "";

    [ObservableProperty]
    public partial bool ModeEnabled { get; set; }

    [ObservableProperty]
    public partial bool PadConnected { get; set; }

    [ObservableProperty]
    public partial bool Explaining { get; set; }

    [ObservableProperty]
    public partial ShellPage Page { get; set; }

    // Space Station's service holds the pad and can be switched off from here.
    [ObservableProperty]
    public partial bool CanDisableSpaceStation { get; set; }

    public ShellViewModel(IBridgeConnection connection, UiTexts texts, SynchronizationContext? context,
        Action<string>? openFolder = null, Func<DateTime>? now = null, IRumble? rumble = null, ITicker? ticker = null, IPcStore? pcStore = null,
        IGameSource? gameSource = null, IProfileFiles? profileFiles = null, SupportServices? support = null, LightServices? lights = null,
        DockServices? dock = null)
    {
        this.connection = connection;
        ui = new UiThread(context);
        Texts = texts;
        for (int i = 0; i < SlotVersions.SlotCount; i++)
        {
            Slots.Add(new SlotItem(i, slot => _ = SwitchAsync(slot)) { Title = SlotItem.DefaultTitle(i, texts) });
        }
        Func<DateTime> clock = now ?? (() => DateTime.Now);
        Editors = new Editors(connection, texts, rumble ?? new XInputTest(), clock, ticker, ui, new PcEditor(pcStore ?? new MemoryPcStore()), lights ?? LightServices.InMemory());
        var file = new ProfileFileViewModel(connection, Editors, profileFiles ?? new NoProfileFiles(), Slots, texts.Profiles, clock);
        Profiles = new ProfilesViewModel(connection, texts, Slots, clock, file);
        Hardware = new HardwareViewModel(connection, texts, openFolder ?? (_ => { }), support ?? SupportServices.None, clock);
        Test = new TestViewModel(connection, texts, ui);
        Editors.MacroWanted += OpenMacro;
        Games = new GamesViewModel(Editors.Pc, gameSource ?? new NoGames(), Slots, texts.Profiles.Games);
        Dock = new DockViewModel(connection, texts.Dock, dock ?? DockServices.None);
        Status = StatusView.From(connection.State, texts);
        Apply(connection.State);
        connection.StateChanged += OnStateChanged;
    }

    public UiTexts Texts { get; }

    public ObservableCollection<SlotItem> Slots { get; } = [];

    public ProfilesViewModel Profiles { get; }

    public HardwareViewModel Hardware { get; }

    public TestViewModel Test { get; }

    public Editors Editors { get; }

    public GamesViewModel Games { get; }

    public DockViewModel Dock { get; }

    // A Charging Dock 2 Pro is connected; the rail shows its page only then.
    [ObservableProperty]
    public partial bool DockConnected { get; set; }

    // Set by the user through the Steam mode list; the service's status sets it through Apply.
    public int SteamModeIndex
    {
        get => modeIndex;
        set
        {
            if (SetProperty(ref modeIndex, value))
            {
                _ = SetModeAsync((SteamMode)value);
            }
        }
    }

    [RelayCommand]
    private void ToggleExplanation()
    {
        Explaining = !Explaining;
    }

    [RelayCommand]
    private Task DisableSpaceStationAsync()
    {
        return Hardware.SetSpaceStationAsync(false);
    }

    // The profile pages' settings act only while Windows has the pad, so this hands it back from Steam.
    [RelayCommand]
    private Task PlayOutsideSteamAsync()
    {
        return SetModeAsync(SteamMode.Never);
    }

    [RelayCommand]
    private Task ModeActionAsync()
    {
        return Status.ActionMode is { } mode ? SetModeAsync(mode) : Task.CompletedTask;
    }

    // Each page reads what it shows when opened; only the Test page keeps the pad's input stream running.
    partial void OnPageChanged(ShellPage oldValue, ShellPage newValue)
    {
        if (oldValue == ShellPage.Test)
        {
            _ = Test.WatchAsync(false);
        }
        if (oldValue == ShellPage.Macros)
        {
            _ = Editors.Macros.StopRecordingAsync();
        }
        if (oldValue == ShellPage.Gyro)
        {
            Editors.GyroMouse.Stop();
        }
        Dock.Showing(newValue == ShellPage.Dock);
        _ = newValue switch
        {
            ShellPage.Test => Test.WatchAsync(true),
            ShellPage.Profiles => Profiles.ShowAsync(),
            ShellPage.Settings => Hardware.ShowAsync(),
            _ => Editors.ShowAsync(newValue, ActiveSlot),
        };
    }

    private void OpenMacro(int key)
    {
        Editors.Macros.OpenFor(key);
        Page = ShellPage.Macros;
    }

    private void OnStateChanged(ServiceState state)
    {
        ui.Post(() => Apply(state));
    }

    private void Apply(ServiceState state)
    {
        BridgeStatus? s = state.Status;
        Status = StatusView.From(state, Texts);
        PadLine = StatusView.PadLine(s, Texts);
        Battery = StatusView.Battery(s, Texts) ?? NoValue;
        BatteryLow = BatteryWarning.IsLow(s);
        BatteryLowLine = string.Format(System.Globalization.CultureInfo.CurrentCulture, Texts.BatteryLowStrong, Battery);
        LinkLine = StatusView.Link(s, Texts, charging: true);
        PadFirmware = StatusView.Firmware(s?.PadFirmware) ?? NoValue;
        ReceiverFirmware = StatusView.Firmware(s?.ReceiverFirmware) ?? NoValue;
        ModeEnabled = s is not null;
        CanDisableSpaceStation = s is { Attention: AttentionCode.SpaceStation, SpaceStation: SpaceStationStart.Automatic or SpaceStationStart.Manual };
        PadConnected = s is { Connected: true };
        if (s is not null)
        {
            _ = SetProperty(ref modeIndex, (int)s.SteamMode, nameof(SteamModeIndex));
            ModeHint = Texts.ModeHints[(int)s.SteamMode];
        }
        int? active = PadConnected && s!.ActiveSlot is { } a && a >= 0 && a < Slots.Count ? a : null;
        ShowSlots(active);
        Editors.OnState(state, active is { } shown ? Slots[shown] : null, Page);
        Profiles.OnState(state);
        Hardware.OnState(state);
        Test.OnState(state);
        DockConnected = s?.Dock is not null;
        Dock.OnState(s?.Dock);
        if (!DockConnected && Page == ShellPage.Dock)
        {
            Page = ShellPage.Overview;
        }
        if (!PadConnected)
        {
            titlesRead = false;
        }
        else if (!titlesRead)
        {
            titlesRead = true;
            _ = PadArrivedAsync();
        }
    }

    // The open page reads again what it showed before the pad came.
    private int? ActiveSlot => connection.State.Status is { Connected: true } s && s.ActiveSlot is { } a && a >= 0 && a < Slots.Count ? a : null;

    private async Task PadArrivedAsync()
    {
        await ReadTitlesAsync().ConfigureAwait(true);
        if (Page == ShellPage.Settings)
        {
            await Hardware.ShowAsync().ConfigureAwait(true);
        }
        else if (Page == ShellPage.Profiles)
        {
            await Profiles.ShowAsync().ConfigureAwait(true);
        }
    }

    private void ShowSlots(int? active)
    {
        foreach (SlotItem slot in Slots)
        {
            slot.Show(slot.Index == active);
        }
        ActiveProfile = active is { } a ? Slots[a].Label : NoValue;
    }

    private async Task SetModeAsync(SteamMode mode)
    {
        _ = await connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.SetSteamMode, Mode: mode)).ConfigureAwait(true);
        // A refused change shows the mode the service kept.
        Apply(connection.State);
    }

    private async Task SwitchAsync(int slot)
    {
        _ = await connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.SwitchSlot, Slot: slot)).ConfigureAwait(true);
        Apply(connection.State);
    }

    // Reading another slot's profile switches the pad to it; the service switches it back (PadEditor).
    private async Task ReadTitlesAsync()
    {
        for (int i = 0; i < Slots.Count; i++)
        {
            var request = new Request(IpcProtocol.Version, 0, RequestKind.ReadBlock, Slot: i, Block: BlockKind.Profile);
            ServerMessage reply = await connection.SendAsync(request).ConfigureAwait(true);
            if (reply.Result == ResultKind.Ok && reply.Data?.Bytes is { Length: >= ProfileTitle.Index + 2 * ProfileTitle.MaxChars } bytes)
            {
                Slots[i].Title = SlotItem.Shown(ProfileTitle.Read(bytes), i, Texts);
            }
        }
        ShowSlots(connection.State.Status is { Connected: true } s ? s.ActiveSlot : null);
    }
}
