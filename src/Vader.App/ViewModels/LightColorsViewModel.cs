using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The colours of an effect: Flydigi's (Breath takes 1–5, Gradient 2–5, On the first one alone) or a
// Custom pattern's (up to one per LED). A click on a swatch, or a colour from Windows' dialog, goes to the selected
// colour; every change is passed on at once. Mode says which rows show: a list for Breath and Gradient, one colour for On.
public sealed partial class LightColorsViewModel : ObservableObject
{
    private static readonly Rgb[] SwatchColors =
    [
        new(0xFF, 0x00, 0x00), new(0xFF, 0x80, 0x00), new(0xFF, 0xFF, 0x00), new(0x00, 0xFF, 0x40), new(0x00, 0xC8, 0xFF),
        new(0x30, 0x40, 0xFF), new(0xB0, 0x00, 0xFF), new(0xFF, 0xFF, 0xFF),
    ];

    private readonly IColorPicker picker;
    private readonly Action changed;
    private readonly int most;

    public LightColorsViewModel(LightTexts texts, IColorPicker picker, Action changed, int most)
    {
        Texts = texts;
        this.picker = picker;
        this.changed = changed;
        this.most = most;
        Swatches = [.. SwatchColors.Select(c => new PaletteItem(c))];
        Colors = [new ColorChip(SwatchColors[4]) { Selected = true }, new ColorChip(SwatchColors[6])];
        Mark();
    }

    // The ringed swatch is the selected colour's.
    public IReadOnlyList<PaletteItem> Swatches { get; }

    public ObservableCollection<ColorChip> Colors { get; }

    public LightTexts Texts { get; }

    // Set by the page from the chosen effect.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(UsesList), nameof(UsesColor), nameof(Detail))]
    public partial LightMode Mode { get; set; } = LightMode.Off;

    public bool UsesList => Mode is LightMode.Breath or LightMode.Gradient;

    public bool UsesColor => UsesList || Mode == LightMode.On;

    public string Detail => Mode == LightMode.On ? Texts.ColorDetail : Texts.ColorOfSelected;

    private ColorChip Current => Mode == LightMode.On ? Colors[0] : Colors.FirstOrDefault(c => c.Selected) ?? Colors[0];

    // The effect's colours, topped up to its least count.
    public IReadOnlyList<Rgb> For(LightMode mode)
    {
        while (Colors.Count < Fewest(mode))
        {
            Colors.Add(new ColorChip(SwatchColors[Colors.Count % SwatchColors.Length]));
        }
        Mark();
        return mode switch
        {
            LightMode.On => [Colors[0].Color],
            LightMode.Breath or LightMode.Gradient => [.. Colors.Select(c => c.Color)],
            _ => [],
        };
    }

    // The colours read from the pad, keeping the selection where it was.
    public void Show(IReadOnlyList<Rgb> stored)
    {
        if (stored.Count > 0 && !stored.SequenceEqual(Colors.Select(c => c.Color)))
        {
            int selected = Math.Clamp(Colors.IndexOf(Current), 0, stored.Count - 1);
            Colors.Clear();
            foreach (Rgb color in stored)
            {
                Colors.Add(new ColorChip(color));
            }
            Colors[selected].Selected = true;
        }
        Mark();
    }

    [RelayCommand]
    private void Select(ColorChip chip)
    {
        foreach (ColorChip c in Colors)
        {
            c.Selected = c == chip;
        }
        Mark();
    }

    [RelayCommand]
    private void Set(PaletteItem item)
    {
        Current.Color = item.Color;
        changed();
    }

    [RelayCommand]
    private void Other()
    {
        if (picker.Pick(Current.Color) is { } color)
        {
            Current.Color = color;
            changed();
        }
    }

    [RelayCommand]
    private void Add()
    {
        if (Colors.Count < most)
        {
            var chip = new ColorChip(SwatchColors[Colors.Count % SwatchColors.Length]);
            Colors.Add(chip);
            Select(chip);
            changed();
        }
    }

    [RelayCommand]
    private void Remove()
    {
        if (Colors.Count > Fewest(Mode))
        {
            Colors.Remove(Current);
            Select(Colors[^1]);
            changed();
        }
    }

    private void Mark()
    {
        Rgb color = Current.Color;
        foreach (PaletteItem swatch in Swatches)
        {
            swatch.Selected = swatch.Color == color;
        }
    }

    private static int Fewest(LightMode mode)
    {
        return mode == LightMode.Gradient ? 2 : 1;
    }
}
