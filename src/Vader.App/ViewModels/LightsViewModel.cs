using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Lights page. Flydigi's effects are written in the pad's own modes, as Space Station writes them, and
// cannot be painted; "Custom" is the stored frames (mode 7), painted and saved as the user's own effects.
// The lights act under Steam too.
public sealed partial class LightsViewModel : ObservableObject
{
    private const int CustomEffect = 5;
    private const int MinPeriod = 1;
    private const int MaxPeriod = 100;
    // The effect list's order.
    private static readonly LightMode[] EffectModes = [LightMode.Flow, LightMode.Breath, LightMode.Gradient, LightMode.On, LightMode.Off, LightMode.StoredFrames];
    // A step lasts 100 ms × period. The tempo slider's stops, slowest first: each one a period the pad stores,
    // so the slider never shows a value it cannot keep.
    private static readonly int[] TempoStops = [100, 60, 45, 30, 20, 15, 10, 8, 6, 5, 4, 3, 2, 1];
    private const double StepSeconds = 0.1;
    private readonly BlockEditor editor;
    private readonly IBridgeConnection connection;
    private readonly Func<ResultKind, string> refusal;
    private bool showing;
    private int loopFrames = Lights.Frames;

    public LightsViewModel(BlockEditor editor, IBridgeConnection connection, LightTexts texts, LightPreview preview, Func<ResultKind, string> refusal,
        ILightPresetStore presets, IColorPicker picker)
    {
        this.editor = editor;
        this.connection = connection;
        this.refusal = refusal;
        Texts = texts;
        Preview = preview;
        Custom = new CustomLightsViewModel(Write, texts, picker);
        Presets = new LightPresetsViewModel(presets, texts, Write, Custom);
        Colours = new LightColorsViewModel(texts, picker, Apply, Lights.MaxColors);
        editor.Loaded += Refresh;
    }

    public LightTexts Texts { get; }

    public LightPreview Preview { get; }

    public CustomLightsViewModel Custom { get; }

    public LightPresetsViewModel Presets { get; }

    public LightColorsViewModel Colours { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EffectDetail), nameof(UsesBrightness), nameof(UsesTempo), nameof(IsCustom), nameof(IsFlydigi))]
    public partial int EffectIndex { get; set; } = CustomEffect;

    [ObservableProperty]
    public partial int Brightness { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TempoIndex), nameof(LoopTime))]
    public partial int Period { get; set; } = MinPeriod;

    // A double, as Slider.Maximum takes it.
    public static double TempoMax => TempoStops.Length - 1;

    // The stop nearest the stored period: one Space Station wrote may lie between two stops.
    public int TempoIndex
    {
        get => Array.IndexOf(TempoStops, TempoStops.MinBy(p => Math.Abs(p - Period)));
        set => Period = TempoStops[Math.Clamp(value, 0, TempoStops.Length - 1)];
    }

    // One round of the effect as the pad plays it.
    public string LoopTime => string.Format(CultureInfo.CurrentCulture, "{0:0.#} s", loopFrames * Period * StepSeconds);

    [ObservableProperty]
    public partial bool Loaded { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    public string EffectDetail => Texts.EffectDetails[Math.Clamp(EffectIndex, 0, CustomEffect)];

    private LightMode Mode => EffectModes[Math.Clamp(EffectIndex, 0, CustomEffect)];

    public bool UsesBrightness => Mode != LightMode.Off;

    // On stores period 1 whatever is chosen (Lights.Build), so its tempo would change nothing.
    public bool UsesTempo => Mode is not (LightMode.On or LightMode.Off);

    public bool IsCustom => Mode == LightMode.StoredFrames;

    public bool IsFlydigi => !IsCustom;

    partial void OnEffectIndexChanged(int value)
    {
        Colours.Mode = Mode;
        Apply();
    }

    partial void OnBrightnessChanged(int value) => WriteLevels();

    partial void OnPeriodChanged(int value) => WriteLevels();

    // The oldest backup of this slot's lights is how they were before this program first changed them.
    [RelayCommand]
    private async Task RestoreAsync()
    {
        // A change still being sent would otherwise land on top of the restored lights.
        await editor.Idle.ConfigureAwait(true);
        if (editor.Slot is not { } slot)
        {
            return;
        }
        ServerMessage list = await connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.ListBackups)).ConfigureAwait(true);
        Backup? oldest = list.Data?.Backups?.Where(b => b.Slots.Any(s => s.Slot == slot && s.Lights is not null)).MinBy(b => b.Time);
        if (oldest is null)
        {
            Message = Texts.NoOriginal;
            return;
        }
        string stamp = oldest.Time.ToString(BlockBackups.TimeFormat, CultureInfo.InvariantCulture);
        var request = new Request(IpcProtocol.Version, 0, RequestKind.RestoreBackup, Slot: slot, Block: BlockKind.Lights, Stamp: stamp);
        ServerMessage reply = await connection.SendAsync(request).ConfigureAwait(true);
        Message = reply.Result == ResultKind.Ok ? Texts.Restored : refusal(reply.Result);
        await editor.LoadAsync(slot, force: true).ConfigureAwait(true);
    }

    // Custom starts from what the strip shows now, so switching to it changes nothing visible.
    private void Apply()
    {
        if (EffectIndex < 0)
        {
            return;
        }
        LightMode mode = Mode;
        if (mode == LightMode.StoredFrames)
        {
            Write(b => Lights.Parse(b).Mode == LightMode.StoredFrames ? b : Lights.WithFrames(b, Lights.PlayedFrames(b), Brightness, Period));
            return;
        }
        IReadOnlyList<Rgb> colors = Colours.For(mode);
        Write(b => Lights.Build(b, new LightSettings(mode, Brightness, Period, colors)));
    }

    private void WriteLevels()
    {
        Write(b => Lights.Update(b, Lights.Parse(b) with { Brightness = Brightness, Period = Period }));
    }

    private void Write(Func<byte[], byte[]> next)
    {
        if (showing || !Loaded)
        {
            return;
        }
        _ = editor.EditAsync(b => next(b).CopyTo(b, 0));
        Refresh();
    }

    private void Refresh()
    {
        byte[]? blob = Valid(editor.Bytes);
        Loaded = blob is not null;
        Preview.Show(blob);
        Presets.Show(blob, editor.Slot);
        if (blob is null)
        {
            return;
        }
        LightSettings settings = Lights.Parse(blob);
        loopFrames = Math.Max(1, Lights.LoopFrames(blob).GetLength(0));
        OnPropertyChanged(nameof(LoopTime));
        Custom.Show(Lights.PlayedFrames(blob));
        Quietly(() =>
        {
            Brightness = Math.Clamp(settings.Brightness, 0, 100);
            // On and Off keep no tempo of their own (On stores 1): the slider keeps the last one for the next effect.
            if (settings.Mode is not (LightMode.On or LightMode.Off))
            {
                Period = Math.Clamp(settings.Period, MinPeriod, MaxPeriod);
            }
            int effect = Array.IndexOf(EffectModes, settings.Mode);
            EffectIndex = effect < 0 ? CustomEffect : effect;
            Colours.Show(settings.Colors);
        });
    }

    private void Quietly(Action show)
    {
        showing = true;
        try
        {
            show();
        }
        finally
        {
            showing = false;
        }
    }

    private static byte[]? Valid(byte[]? blob)
    {
        if (blob is null)
        {
            return null;
        }
        try
        {
            _ = Lights.Parse(blob);
            return blob;
        }
        catch (ArgumentException)
        {
            // A light block of another model is shown as nothing to edit.
            return null;
        }
    }
}
