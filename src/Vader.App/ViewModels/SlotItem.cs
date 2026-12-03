using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// One of the pad's four profile slots. Index is the pad's 0-based slot; the user sees Index + 1.
public sealed partial class SlotItem(int index, Action<int> choose) : ObservableObject
{
    private bool active;

    public int Index { get; } = index;

    public int Number => Index + 1;

    public string Label => $"{Number} · {Title}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Label))]
    public partial string Title { get; set; } = "";

    // The Profiles page's line under the name: the newest backup of this slot.
    [ObservableProperty]
    public partial string Note { get; set; } = "";

    // The Profiles page's name editor.
    [ObservableProperty]
    public partial bool Renaming { get; set; }

    [ObservableProperty]
    public partial string Draft { get; set; } = "";

    // Set by the user (a click): asks the pad to switch. Show reports the pad's state without asking.
    public bool IsActive
    {
        get => active;
        set
        {
            if (SetProperty(ref active, value) && value)
            {
                choose(Index);
            }
        }
    }

    internal void Show(bool isActive)
    {
        _ = SetProperty(ref active, isActive, nameof(IsActive));
    }

    // The name as the window shows it: Space Station's factory name ("配置1" in its log) and an
    // empty one read better as the plain default.
    internal static string Shown(string stored, int slot, UiTexts t)
    {
        return ProfileTitle.IsDefault(stored, slot) ? DefaultTitle(slot, t) : stored;
    }

    internal static string DefaultTitle(int slot, UiTexts t)
    {
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, t.SlotFormat, slot + 1);
    }
}
