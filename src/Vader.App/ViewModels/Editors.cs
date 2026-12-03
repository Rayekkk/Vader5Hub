using CommunityToolkit.Mvvm.ComponentModel;
using Vader.App.Services;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// What the editor pages share: the active slot's profile and light blocks, the heading, the answer to the last change,
// whether Steam drives the pad (then only the lights and grip strength act) and the strip preview.
public sealed partial class Editors : ObservableObject
{
    private readonly UiTexts all;
    private SlotItem? active;
    private ShellPage shown;

    public Editors(IBridgeConnection connection, UiTexts texts, IRumble rumble, Func<DateTime> now, ITicker? ticker, UiThread ui, PcEditor pc, LightServices lights)
    {
        Pc = pc;
        all = texts;
        Texts = texts.Editor;
        Profile = new BlockEditor(connection, BlockKind.Profile, now);
        LightBlock = new BlockEditor(connection, BlockKind.Lights, now);
        MacroBlock = new BlockEditor(connection, BlockKind.Macros, now);
        Profile.Wrote += Report;
        LightBlock.Wrote += Report;
        MacroBlock.Wrote += Report;
        Buttons = new ButtonsViewModel(Profile, Texts, new KeyRowHost(pc, () => Profile.Slot, key => MacroWanted?.Invoke(key), key => Macros!.Drop(key)));
        Sticks = new SticksViewModel(Profile, Texts);
        StickMouse = new StickMouseViewModel(Profile, pc, Texts.StickMouse, Texts.GyroMouse.Always);
        Gyro = new GyroViewModel(Profile, Texts, pc);
        GyroMouse = new GyroMouseViewModel(Profile, pc, connection, Texts.GyroMouse, ui, now);
        Vibration = new VibrationViewModel(Profile, Texts, rumble);
        Lights = new LightsViewModel(LightBlock, connection, Texts.Lights, Preview, texts.Profiles.Refusal, lights.Presets, lights.Picker);
        Macros = new MacrosViewModel(connection, MacroBlock, Profile, Texts.Macros, ui, pc);
        if (ticker is not null)
        {
            ticker.Every(Preview.Interval, Preview.Tick);
            Preview.IntervalChanged += () => ticker.Every(Preview.Interval, Preview.Tick);
        }
    }

    public EditorTexts Texts { get; }

    public PcEditor Pc { get; }

    // A key row asks for its macro; the shell opens the Macros page on it.
    public event Action<int>? MacroWanted;

    public BlockEditor Profile { get; }

    public BlockEditor LightBlock { get; }

    public BlockEditor MacroBlock { get; }

    public LightPreview Preview { get; } = new();

    public ButtonsViewModel Buttons { get; }

    public SticksViewModel Sticks { get; }

    public StickMouseViewModel StickMouse { get; }

    public GyroViewModel Gyro { get; }

    public GyroMouseViewModel GyroMouse { get; }

    public VibrationViewModel Vibration { get; }

    public LightsViewModel Lights { get; }

    public MacrosViewModel Macros { get; }

    [ObservableProperty]
    public partial string Heading { get; set; } = "";

    [ObservableProperty]
    public partial bool SteamOwnsPad { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    internal static bool IsProfilePage(ShellPage page)
    {
        // The Macros page writes the key map too.
        return page is ShellPage.Buttons or ShellPage.Sticks or ShellPage.Gyro or ShellPage.Vibration or ShellPage.Macros;
    }

    // The lights are read as soon as a slot is active, so the pad graphic can play them on every page.
    internal void OnState(ServiceState state, SlotItem? activeSlot, ShellPage page)
    {
        int? slot = activeSlot?.Index;
        SteamOwnsPad = state.Status is { Connected: true, SteamOwnsPad: true };
        Follow(activeSlot);
        if (slot is null)
        {
            Profile.Forget();
            LightBlock.Forget();
            MacroBlock.Forget();
            return;
        }
        _ = LightBlock.LoadAsync(slot);
        if (IsProfilePage(page))
        {
            _ = Profile.LoadAsync(slot);
        }
        if (page == ShellPage.Macros)
        {
            _ = MacroBlock.LoadAsync(slot);
        }
    }

    // An opened page reads its block again: a backup restored meanwhile must not be written over.
    internal Task ShowAsync(ShellPage page, int? slot)
    {
        Message = "";
        shown = page;
        ShowHeading();
        if (page == ShellPage.Lights)
        {
            return LightBlock.LoadAsync(slot, force: true);
        }
        if (page == ShellPage.Macros)
        {
            // Unapplied macro edits are kept while the page is away; the pad's blob is read again only when clean.
            Task macros = Macros.Dirty ? Task.CompletedTask : MacroBlock.LoadAsync(slot, force: true);
            return Task.WhenAll(macros, Profile.LoadAsync(slot, force: true));
        }
        return IsProfilePage(page) ? Profile.LoadAsync(slot, force: true) : Task.CompletedTask;
    }

    // The heading follows the slot's name, which is read after the pad arrives and can be renamed.
    private void Follow(SlotItem? slot)
    {
        if (slot != active)
        {
            if (active is not null)
            {
                active.PropertyChanged -= OnSlotChanged;
            }
            active = slot;
            if (active is not null)
            {
                active.PropertyChanged += OnSlotChanged;
            }
        }
        ShowHeading();
    }

    private void OnSlotChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        ShowHeading();
    }

    private void ShowHeading()
    {
        // Only the Macros page waits for Apply.
        string format = shown == ShellPage.Macros ? Texts.Macros.HeadingFormat : Texts.HeadingFormat;
        Heading = active is null ? Texts.NoProfile : string.Format(System.Globalization.CultureInfo.CurrentCulture, format, active.Label);
    }

    private void Report(ResultKind result)
    {
        Message = result == ResultKind.Ok ? "" : all.Profiles.Refusal(result);
    }
}
