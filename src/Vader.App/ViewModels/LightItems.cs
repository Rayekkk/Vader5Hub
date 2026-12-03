using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// One LED of one stored frame in the frame editor.
public sealed partial class LedCell(int frame, int led) : ObservableObject
{
    public int Frame => frame;

    public int Led => led;

    [ObservableProperty]
    public partial Rgb Color { get; set; }
}

// One stored frame: the strip's 10 LEDs.
public sealed partial class FrameRow : ObservableObject
{
    public FrameRow(int frame)
    {
        Number = frame + 1;
        Cells = [.. Enumerable.Range(0, Lights.Leds).Select(led => new LedCell(frame, led))];
    }

    public int Number { get; }

    public IReadOnlyList<LedCell> Cells { get; }

    // The frame "copy to the next" starts from: the one last painted or clicked.
    [ObservableProperty]
    public partial bool Selected { get; set; }
}

// One colour of Breath or Gradient; its position is its index in the effect's colour list. The selected one takes the
// colour clicked below.
public sealed partial class ColorChip(Rgb color) : ObservableObject
{
    [ObservableProperty]
    public partial Rgb Color { get; set; } = color;

    [ObservableProperty]
    public partial bool Selected { get; set; }
}

// A colour to pick: a brush colour (the selected one paints) or an effect colour (the selected one is in use).
public sealed partial class PaletteItem(Rgb color) : ObservableObject
{
    public Rgb Color => color;

    [ObservableProperty]
    public partial bool Selected { get; set; }
}

// One of the user's own light effects in "My effects". OnPad: the pad plays it now. Edited: it was loaded or saved
// here and the pad's frames have changed since, so "Save changes" is offered.
public sealed partial class PresetItem(LightPreset preset, Action renamed) : ObservableObject
{
    // As last saved; Name is kept apart while it is edited.
    public LightPreset Preset { get; private set; } = preset;

    public Rgb[,] Frames { get; private set; } = preset.ToFrames();

    // The first frame, as the row's small strip.
    public Rgb[] Strip => [.. Enumerable.Range(0, Lights.Leds).Select(led => Frames[0, led])];

    [ObservableProperty]
    public partial string Name { get; set; } = preset.Name;

    [ObservableProperty]
    public partial bool OnPad { get; set; }

    [ObservableProperty]
    public partial bool Edited { get; set; }

    [ObservableProperty]
    public partial bool Renaming { get; set; }

    // A blank name would make the entry unreadable (LightPreset.Valid), so it is stored as the fallback.
    public LightPreset ToPreset(string fallback)
    {
        return Preset with { Name = string.IsNullOrWhiteSpace(Name) ? fallback : Name.Trim() };
    }

    public void Take(LightPreset next)
    {
        Preset = next;
        Frames = next.ToFrames();
        OnPropertyChanged(nameof(Strip));
    }

    partial void OnNameChanged(string value)
    {
        renamed();
    }
}
