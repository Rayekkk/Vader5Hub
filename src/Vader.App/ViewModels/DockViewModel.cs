using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Ipc;
using Vader.Protocol;
using Vader.Protocol.Dock;

namespace Vader.App.ViewModels;

// What each dock effect takes, as Space Station offers it: colours, brightness, a period range and a direction.
public sealed record DockEffect(DockMode Mode, int Colors, bool Brightness, int PeriodMin, int PeriodMax, int PeriodDefault, bool Direction);

// The Dock page: the effect drawn here and sent with Apply, the dock's options (DockViewModel.Options.cs) and the
// dock's state from the service. Nothing reaches the dock but through the service's dock requests.
public sealed partial class DockViewModel : ObservableObject
{
    public const int CustomIndex = 8;
    private const int DefaultIndex = 1;
    // Space Station starts every effect at half brightness.
    private const int StartBrightness = 50;
    // Space Station's own preview plays one period unit as 20 ms.
    private const int PreviewMsPerPeriod = 20;

    private static readonly DockEffect[] Effects =
    [
        new(DockMode.Off, 0, false, 3, 3, 3, false),
        new(DockMode.Default, 0, false, 3, 3, 3, false),
        new(DockMode.Breathing, 1, true, 1, 5, 3, false),
        new(DockMode.DiagonalFlow, 2, true, 1, 5, 2, false),
        new(DockMode.Gradient, 0, true, 1, 10, 5, false),
        new(DockMode.WaveGradient, 2, true, 1, 5, 2, true),
        new(DockMode.Rainbow, 0, true, 1, 5, 2, true),
        new(DockMode.Pulse, 1, true, 1, 5, 2, false),
        new(DockMode.Custom, 0, false, 1, 1, 1, false),
    ];

    private static readonly Rgb[] TwoColors = [new(195, 32, 230), new(22, 230, 249)];
    private static readonly Rgb OneColor = new(0, 116, 255);

    private static readonly Rgb[] Palette =
    [
        new(255, 0, 0), new(255, 128, 0), new(255, 255, 0), new(0, 255, 64), new(0, 200, 255), new(40, 60, 255), new(170, 0, 255), new(255, 255, 255),
    ];

    private readonly IBridgeConnection connection;
    private readonly DockServices services;
    private IReadOnlyList<Rgb[]> frames = [];
    private int shownFrame;
    private int ticks;
    private bool adopted;

    public DockViewModel(IBridgeConnection connection, DockTexts texts, DockServices services)
    {
        this.connection = connection;
        this.services = services;
        Texts = texts;
        Animation = new DockAnimationViewModel(texts, services, Draw);
        Swatches = [.. Palette.Select(c => new PaletteItem(c))];
        EffectIndex = 5;
        SetEffect();
    }

    public DockTexts Texts { get; }

    public DockAnimationViewModel Animation { get; }

    public ObservableCollection<ColorChip> Colors { get; } = [];

    public IReadOnlyList<PaletteItem> Swatches { get; }

    [ObservableProperty]
    public partial int EffectIndex { get; set; }

    [ObservableProperty]
    public partial int Brightness { get; set; } = StartBrightness;

    [ObservableProperty]
    public partial int Period { get; set; } = 2;

    [ObservableProperty]
    public partial int DirectionIndex { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Rgb> Leds { get; set; } = [];

    // The service has the dock and it answered: the page can change it.
    [ObservableProperty]
    public partial bool CanEdit { get; set; }

    [ObservableProperty]
    public partial bool Sending { get; set; }

    // What Apply did, or why the page cannot act.
    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [ObservableProperty]
    public partial string FirmwareLine { get; set; } = "";

    public DockEffect Effect => Effects[EffectIndex];

    public string EffectNote => Texts.EffectNotes[EffectIndex];

    public bool UsesColors => Effect.Colors > 0;

    public bool UsesBrightness => Effect.Brightness;

    public bool UsesSpeed => Effect.PeriodMax > Effect.PeriodMin;

    public bool UsesDirection => Effect.Direction;

    public bool IsCustom => EffectIndex == CustomIndex;

    private DockDirection Direction => Effect.Direction ? (DockDirection)(DirectionIndex + 1) : DockDirection.None;

    private int DeviceType => connection.State.Status?.Dock?.Info?.DeviceType ?? 0;

    // The preview plays only while the page is open.
    public void Showing(bool shown)
    {
        if (shown)
        {
            services.Ticker?.Every(TimeSpan.FromMilliseconds(PreviewMsPerPeriod), Tick);
        }
        else
        {
            services.Ticker?.Pause();
        }
    }

    // The service's dock state; null while no dock is connected.
    public void OnState(DockState? dock)
    {
        CanEdit = dock is { Info: not null, SpaceStation: false } && !Sending;
        FirmwareLine = dock?.Info?.Firmware is { } firmware ? string.Format(CultureInfo.CurrentCulture, Texts.FirmwareFormat, firmware) : "";
        ShowOptions(dock?.Info);
        if (dock is null)
        {
            adopted = false;
            return;
        }
        if (dock.SpaceStation)
        {
            Message = Texts.SpaceStation;
        }
        else if (dock.UploadPercent is { } percent)
        {
            Message = string.Format(CultureInfo.CurrentCulture, Texts.SendingFormat, percent);
        }
        if (!adopted && dock.Led is { } led)
        {
            adopted = true;
            Adopt(led);
        }
    }

    // What Apply sends: the effect as Space Station would send it, frames included. Null for Default without
    // Space Station's file, or Custom without a picture.
    public DockAnimation? Build()
    {
        if (EffectIndex == DefaultIndex)
        {
            return services.FactoryAnimation(DeviceType);
        }
        if (IsCustom)
        {
            return Animation.Build();
        }
        return new DockAnimation(Effect.Mode, Period, Brightness, Direction, [.. Colors.Select(c => c.Color)], frames);
    }

    [RelayCommand]
    private void PickColor(ColorChip chip)
    {
        foreach (var c in Colors)
        {
            c.Selected = c == chip;
        }
        if (services.Picker.Pick(chip.Color) is { } picked)
        {
            chip.Color = picked;
            Draw();
        }
    }

    [RelayCommand]
    private void UseSwatch(PaletteItem swatch)
    {
        if ((Colors.FirstOrDefault(c => c.Selected) ?? Colors.FirstOrDefault()) is { } chip)
        {
            chip.Color = swatch.Color;
            Draw();
        }
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        if (Build() is not { } animation)
        {
            Message = EffectIndex == DefaultIndex ? Texts.DefaultMissing : Texts.NotAPicture;
            return;
        }
        Sending = true;
        CanEdit = false;
        Message = string.Format(CultureInfo.CurrentCulture, Texts.SendingFormat, 0);
        var request = new Request(IpcProtocol.Version, 0, RequestKind.UploadDock, Data: animation.ToBlob());
        ServerMessage reply = await connection.SendAsync(request).ConfigureAwait(true);
        Sending = false;
        Message = reply.Result == ResultKind.Ok ? Texts.Sent : Texts.SendFailed;
        OnState(connection.State.Status?.Dock);
    }

    partial void OnEffectIndexChanged(int value) => SetEffect();

    partial void OnBrightnessChanged(int value) => Show();

    partial void OnDirectionIndexChanged(int value) => Draw();

    // A new effect starts as Space Station starts it: half brightness, its own period and colours, flowing right.
    private void SetEffect()
    {
        Brightness = StartBrightness;
        Period = Effect.PeriodDefault;
        DirectionIndex = 0;
        Colors.Clear();
        Rgb[] start = Effect.Colors == 2 ? TwoColors : Effect.Colors == 1 ? [OneColor] : [];
        foreach (var c in start)
        {
            Colors.Add(new ColorChip(c));
        }
        Message = "";
        OnPropertyChanged(string.Empty);
        Draw();
    }

    // The dock's stored effect, shown once when the page first sees it; its frames cannot be read back.
    private void Adopt(DockLedConfig led)
    {
        int index = Array.FindIndex(Effects, e => e.Mode == led.Mode);
        if (index < 0)
        {
            return;
        }
        EffectIndex = index;
        Brightness = Math.Clamp(led.Brightness, 1, 100);
        Period = Math.Clamp(led.Period, Effect.PeriodMin, Effect.PeriodMax);
        DirectionIndex = led.Direction is >= DockDirection.Right and <= DockDirection.Up ? (int)led.Direction - 1 : 0;
        for (int i = 0; i < Math.Min(Colors.Count, led.Colors.Count); i++)
        {
            Colors[i].Color = led.Colors[i];
        }
        Draw();
    }

    private void Draw()
    {
        frames = IsCustom ? Animation.Frames
            : EffectIndex == DefaultIndex ? services.FactoryAnimation(DeviceType)?.Frames ?? []
            : DockEffects.Frames(Effect.Mode, [.. Colors.Select(c => c.Color)], Direction);
        shownFrame = 0;
        Show();
    }

    // The preview plays the frames at the dock's pace: Period × 20 ms, or the picture's frame interval.
    private void Tick()
    {
        int every = IsCustom ? Math.Max(1, Animation.FrameIntervalMs / PreviewMsPerPeriod) : Math.Max(1, Period);
        if (frames.Count < 2 || ++ticks < every)
        {
            return;
        }
        ticks = 0;
        shownFrame = (shownFrame + 1) % frames.Count;
        Show();
    }

    private void Show()
    {
        int brightness = Effect.Brightness ? Brightness : 100;
        var frame = frames.Count > 0 ? frames[Math.Min(shownFrame, frames.Count - 1)] : new Rgb[DockLayout.Count];
        Leds = [.. frame.Select(c => DockLayout.Scale(c, brightness))];
    }
}
