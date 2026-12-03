using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Core.PcSide;

namespace Vader.App.ViewModels;

// The Sticks page's mouse section: the active slot's StickMouse in the PC settings, moved by the tray (PcAgent). Like
// every setting but the lights and vibration, locked while Steam has the pad.
public sealed partial class StickMouseViewModel : ObservableObject
{
    // The pad keys offered to switch it on (by key id), as for the gyro mouse.
    private static readonly int[] Keys = [12, 13, 10, 11, 18, 19, 20, 21, 22, 23, GyroMouse.Always];

    private readonly BlockEditor profile;
    private readonly PcEditor pc;
    private bool showing;

    public StickMouseViewModel(BlockEditor profile, PcEditor pc, StickMouseTexts texts, string always)
    {
        this.profile = profile;
        this.pc = pc;
        Texts = texts;
        KeyNames = [.. Keys.Select(k => k == GyroMouse.Always ? always : ButtonTexts.Name(k))];
        profile.Loaded += Show;
    }

    public StickMouseTexts Texts { get; }

    public IReadOnlyList<string> KeyNames { get; }

    // 0 off, 1 left, 2 right (MouseStick).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(On))]
    public partial int Stick { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeyChosen))]
    public partial int KeyIndex { get; set; }

    // 0 click, 1 hold.
    [ObservableProperty]
    public partial int Action { get; set; }

    [ObservableProperty]
    public partial int Speed { get; set; }

    [ObservableProperty]
    public partial int Precision { get; set; }

    [ObservableProperty]
    public partial bool Click { get; set; }

    public bool On => Stick != (int)MouseStick.Off;

    // Click or hold means nothing for "Always".
    public bool KeyChosen => KeyIndex >= 0 && Keys[KeyIndex] != GyroMouse.Always;

    internal void Show()
    {
        StickMouse stick = pc.Profile(profile.Slot).StickSettings;
        showing = true;
        try
        {
            Stick = (int)stick.Stick;
            KeyIndex = Array.IndexOf(Keys, stick.Key);
            Action = stick.Hold ? 1 : 0;
            Speed = stick.Speed;
            Precision = stick.Precision;
            Click = stick.Click;
        }
        finally
        {
            showing = false;
        }
    }

    partial void OnStickChanged(int value) => Edit(s => s with { Stick = (MouseStick)value });

    partial void OnKeyIndexChanged(int value) => Edit(s => value >= 0 ? s with { Key = Keys[value] } : s);

    partial void OnActionChanged(int value) => Edit(s => s with { Hold = value == 1 });

    partial void OnSpeedChanged(int value) => Edit(s => s with { Speed = value });

    partial void OnPrecisionChanged(int value) => Edit(s => s with { Precision = value });

    partial void OnClickChanged(bool value) => Edit(s => s with { Click = value });

    private void Edit(Func<StickMouse, StickMouse> change)
    {
        if (!showing && profile.Slot is not null)
        {
            pc.ChangeProfile(profile.Slot, p => p with { Stick = change(p.StickSettings) });
        }
    }
}
