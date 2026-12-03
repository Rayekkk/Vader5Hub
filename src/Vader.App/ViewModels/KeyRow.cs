using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

public enum KeyKind
{
    Pad,
    Macro,
    Keyboard,
    Mouse,
}

// What a key row needs besides the profile: the PC side's settings of the active slot and the way to the Macros page.
// DropMacro: the key left Macro, so its macro goes from the Macros page's draft too (Space Station does the same).
public sealed record KeyRowHost(PcEditor Pc, Func<int?> Slot, Action<int> OpenMacro, Action<int>? DropMacro = null);

// One key. Its kind: the pad's own mapping (index 0 of the target list is the key itself, then Space Station's
// standard keys), a macro (0x20, edited on the Macros page), or on the extra keys a keyboard key or mouse
// button sent by the tray (PcSettings.BindableKeys); those reset the pad's mapping so the key sends only itself.
public sealed partial class KeyRow : ObservableObject
{
    // Space Station's turbo default; the rate list starts from it when turbo is first switched on.
    private const int DefaultRate = 10;

    private readonly int key;
    private readonly ButtonTexts texts;
    private readonly Action<Action<ProfileBlock>> change;
    private readonly KeyRowHost host;
    private bool showing;

    // Keyboard was chosen and no key is bound yet: the pad's mapping is reset, so the row must not fall back to Pad.
    private bool choosingKey;
    private int? choosingIn;

    public KeyRow(int key, ButtonTexts texts, IReadOnlyList<string> targetNames, Action<Action<ProfileBlock>> change, KeyRowHost host)
    {
        this.key = key;
        this.texts = texts;
        this.change = change;
        this.host = host;
        Targets = targetNames;
        Kinds = PcSettings.BindableKeys.Contains(key) ? texts.Kinds : [.. texts.Kinds.Take(2)];
    }

    public string Name => ButtonTexts.Name(key);

    public string Title => texts.Title(key);

    public IReadOnlyList<string> Targets { get; }

    public IReadOnlyList<string> Kinds { get; }

    public IReadOnlyList<string> Turbos => texts.Turbos;

    public IReadOnlyList<string> MouseButtons => texts.MouseButtons;

    public ButtonTexts Texts => texts;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPad), nameof(IsMacro), nameof(IsKeyboard), nameof(IsMouse), nameof(ByPc))]
    public partial int KindIndex { get; set; }

    [ObservableProperty]
    public partial int TargetIndex { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTurbo))]
    public partial int TurboIndex { get; set; }

    [ObservableProperty]
    public partial int Rate { get; set; } = DefaultRate;

    [ObservableProperty]
    public partial int MouseIndex { get; set; }

    [ObservableProperty]
    public partial string KeyLabel { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CaptureCommand))]
    public partial bool Capturing { get; set; }

    [ObservableProperty]
    public partial string Detail { get; set; } = "";

    // False for a mapping Space Station set that this window keeps (FE without a PC binding here).
    [ObservableProperty]
    public partial bool Usable { get; set; }

    // Turbo repeats a standard key only.
    [ObservableProperty]
    public partial bool TurboUsable { get; set; }

    public bool HasTurbo => TurboIndex > 0;

    public bool IsPad => KindIndex == (int)KeyKind.Pad;

    public bool IsMacro => KindIndex == (int)KeyKind.Macro;

    public bool IsKeyboard => KindIndex == (int)KeyKind.Keyboard;

    public bool IsMouse => KindIndex == (int)KeyKind.Mouse;

    public bool ByPc => IsKeyboard || IsMouse;

    internal void Show(ProfileBlock block)
    {
        showing = true;
        try
        {
            ShowKind(block);
        }
        finally
        {
            showing = false;
        }
    }

    [RelayCommand]
    private void EditMacro()
    {
        host.OpenMacro(key);
    }

    [RelayCommand]
    private void StartCapture()
    {
        Capturing = true;
        KeyLabel = texts.PressKey;
        Detail = texts.Waiting;
    }

    // From the view: the virtual key pressed while capturing; Esc cancels.
    [RelayCommand(CanExecute = nameof(Capturing))]
    private void Capture(int virtualKey)
    {
        const int escape = 0x1B;
        Capturing = false;
        choosingKey = false;
        if (virtualKey != escape && virtualKey is > 0 and < 256)
        {
            host.Pc.Bind(host.Slot(), key, new PcBinding(key, PcTarget.Key, virtualKey));
        }
        ShowPc(host.Pc.Binding(host.Slot(), key));
    }

    private void ShowKind(ProfileBlock block)
    {
        PcBinding? binding = PcSettings.BindableKeys.Contains(key) ? host.Pc.Binding(host.Slot(), key) : null;
        Capturing = false;
        if (block.KeyIsMacro(key))
        {
            KindIndex = (int)KeyKind.Macro;
            Usable = true;
            Detail = texts.MacroDetail;
            return;
        }
        if (binding is not null || (choosingKey && choosingIn == host.Slot()))
        {
            Usable = true;
            KindIndex = (int)KeyKind.Keyboard;
            ShowPc(binding);
            Capturing = binding is null;
            return;
        }
        KindIndex = (int)KeyKind.Pad;
        ShowPad(block);
    }

    private void ShowPc(PcBinding? binding)
    {
        if (binding is null)
        {
            KeyLabel = texts.PressKey;
            Detail = texts.Waiting;
            return;
        }
        KindIndex = (int)(binding.Target == PcTarget.Key ? KeyKind.Keyboard : KeyKind.Mouse);
        if (binding.Target == PcTarget.Key)
        {
            KeyLabel = KeyNames.Of(binding.Code);
            Detail = string.Format(CultureInfo.CurrentCulture, texts.KeyFormat, KeyLabel);
            return;
        }
        MouseIndex = binding.Code;
        Detail = string.Format(CultureInfo.CurrentCulture, texts.MouseFormat, texts.MouseButtons[binding.Code]);
    }

    private void ShowPad(ProfileBlock block)
    {
        int? target = block.KeyTarget(key);
        Usable = target is not null;
        if (target is not { } t)
        {
            Detail = texts.Kept;
            return;
        }
        // -1, an empty list, for a target Space Station does not offer; nothing is written until one is chosen.
        int listed = IndexOf(t);
        TargetIndex = t == key ? 0 : listed < 0 ? -1 : listed + 1;
        TurboUsable = ProfileBlock.MappingTargets.Contains(t);
        var turbo = block.KeyTurbo(key);
        TurboIndex = turbo is { } on ? (int)on.Mode : 0;
        Rate = turbo?.Frequency ?? Rate;
        Detail = Describe(t, turbo);
    }

    partial void OnKindIndexChanged(int oldValue, int newValue)
    {
        if (showing || newValue < 0)
        {
            return;
        }
        choosingKey = (KeyKind)newValue == KeyKind.Keyboard;
        choosingIn = host.Slot();
        if (oldValue == (int)KeyKind.Macro && newValue != (int)KeyKind.Macro)
        {
            host.DropMacro?.Invoke(key);
        }
        switch ((KeyKind)newValue)
        {
            case KeyKind.Pad:
                host.Pc.Bind(host.Slot(), key, null);
                change(b => b.ResetKey(key));
                return;
            case KeyKind.Macro:
                // Nothing changes before the macro is applied; the row shows the pad's state again when the page opens.
                host.OpenMacro(key);
                return;
            case KeyKind.Keyboard:
                host.Pc.Bind(host.Slot(), key, null);
                change(b => b.ResetKey(key));
                StartCapture();
                return;
            case KeyKind.Mouse:
                change(b => b.ResetKey(key));
                host.Pc.Bind(host.Slot(), key, new PcBinding(key, PcTarget.Mouse, Math.Max(0, MouseIndex)));
                ShowPc(host.Pc.Binding(host.Slot(), key));
                return;
        }
    }

    partial void OnMouseIndexChanged(int value)
    {
        if (!showing && IsMouse && value >= 0)
        {
            host.Pc.Bind(host.Slot(), key, new PcBinding(key, PcTarget.Mouse, value));
            ShowPc(host.Pc.Binding(host.Slot(), key));
        }
    }

    partial void OnTargetIndexChanged(int value)
    {
        if (value >= 0)
        {
            change(b => b.SetKeyTarget(key, value == 0 ? key : ProfileBlock.MappingTargets[value - 1]));
        }
    }

    partial void OnTurboIndexChanged(int value)
    {
        if (value >= 0)
        {
            change(b => b.SetKeyTurbo(key, (TurboMode)value, Rate));
        }
    }

    partial void OnRateChanged(int value)
    {
        if (HasTurbo && value > 0)
        {
            change(b => b.SetKeyTurbo(key, (TurboMode)TurboIndex, value));
        }
    }

    private string Describe(int target, (TurboMode Mode, int Frequency)? turbo)
    {
        if (turbo is { } on)
        {
            string format = on.Mode == TurboMode.Hold ? texts.HoldFormat : texts.ToggleFormat;
            return string.Format(CultureInfo.CurrentCulture, format, on.Frequency);
        }
        return target == key ? texts.Self : string.Format(CultureInfo.CurrentCulture, texts.MappedFormat, ButtonTexts.Name(target));
    }

    private static int IndexOf(int target)
    {
        for (int i = 0; i < ProfileBlock.MappingTargets.Count; i++)
        {
            if (ProfileBlock.MappingTargets[i] == target)
            {
                return i;
            }
        }
        return -1;
    }
}
