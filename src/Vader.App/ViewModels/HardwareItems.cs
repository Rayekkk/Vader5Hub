using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// One of the pad's settings on the Settings page. A user's change calls change(setting, value); Show reports the pad's
// value without calling it. Usable is false when the pad marks the setting unusable or has not been read.
public abstract partial class HardwareItem(HardwareSetting setting, string title, string detail, Action<HardwareSetting, int> change) : ObservableObject
{
    public HardwareSetting Setting { get; } = setting;

    public string Title { get; } = title;

    public string Detail { get; } = detail;

    [ObservableProperty]
    public partial bool Usable { get; set; }

    internal abstract void Show(int? value);

    protected void Change(int value)
    {
        change(Setting, value);
    }
}

// A setting with fixed values (the codes Space Station offers), shown as a list or as segments.
public sealed class ChoiceItem(HardwareSetting setting, string title, string detail, IReadOnlyList<string> names, byte[] codes, Action<HardwareSetting, int> change)
    : HardwareItem(setting, title, detail, change)
{
    private int index = -1;

    public IReadOnlyList<string> Names { get; } = names;

    // -1 while the pad holds a value this window does not offer.
    public int Index
    {
        get => index;
        set
        {
            if (SetProperty(ref index, value) && value >= 0 && value < codes.Length)
            {
                Change(codes[value]);
            }
        }
    }

    internal override void Show(int? value)
    {
        Usable = value is not null;
        _ = SetProperty(ref index, value is { } v ? Array.IndexOf(codes, (byte)v) : -1, nameof(Index));
    }
}

public sealed class ToggleItem(HardwareSetting setting, string title, string detail, Action<HardwareSetting, int> change)
    : HardwareItem(setting, title, detail, change)
{
    private bool on;

    public bool IsOn
    {
        get => on;
        set
        {
            if (SetProperty(ref on, value))
            {
                Change(value ? 1 : 0);
            }
        }
    }

    internal override void Show(int? value)
    {
        Usable = value is not null;
        _ = SetProperty(ref on, value == 1, nameof(IsOn));
    }
}
