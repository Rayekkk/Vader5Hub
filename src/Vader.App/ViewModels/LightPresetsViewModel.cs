using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// "My effects": the user's own light effects, kept on this PC (lights.json) and loaded onto the pad as stored frames
// (mode 7). Flydigi's effects are never among them, so loading one never changes those.
public sealed partial class LightPresetsViewModel : ObservableObject
{
    private readonly ILightPresetStore store;
    private readonly LightTexts texts;
    private readonly Action<Func<byte[], byte[]>> write;
    private readonly CustomLightsViewModel custom;
    private byte[]? shown;
    private int? shownSlot;
    // The effect last loaded or saved here, and on which profile: its changes on that profile can be saved back.
    private PresetItem? editing;
    private int? editingSlot;

    public LightPresetsViewModel(ILightPresetStore store, LightTexts texts, Action<Func<byte[], byte[]>> write, CustomLightsViewModel custom)
    {
        this.store = store;
        this.custom = custom;
        this.texts = texts;
        this.write = write;
        Items = [.. store.Read().Items.Select(p => new PresetItem(p, Persist))];
        Items.CollectionChanged += (_, _) => OnPropertyChanged(nameof(None));
    }

    public ObservableCollection<PresetItem> Items { get; }

    public bool None => Items.Count == 0;

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    // The pad's light block now and the active profile, after every read or write.
    public void Show(byte[]? blob, int? slot)
    {
        shown = blob;
        shownSlot = slot;
        bool frames = blob is not null && Lights.Parse(blob).Mode == LightMode.StoredFrames;
        foreach (PresetItem item in Items)
        {
            item.OnPad = frames && Same(item, blob!);
            item.Edited = frames && !item.OnPad && item == editing && slot == editingSlot;
        }
        // The window opened, or another profile came up, on a saved effect made from a pattern: show that pattern.
        if (!custom.HasPattern && Items.FirstOrDefault(i => i.OnPad && i.Preset.Pattern > 0) is { } playing)
        {
            custom.Restore(playing.Preset);
        }
    }

    [RelayCommand]
    private void SaveNew()
    {
        if (shown is null)
        {
            return;
        }
        var item = new PresetItem(Now(NewName()), Persist) { Renaming = true };
        Items.Add(item);
        Follow(item);
        Persist();
    }

    [RelayCommand]
    private void Load(PresetItem item)
    {
        Follow(item);
        custom.Restore(item.Preset);
        write(b => Lights.WithFrames(b, item.Frames, item.Preset.Brightness, item.Preset.Period));
    }

    [RelayCommand]
    private void SaveChanges(PresetItem item)
    {
        if (shown is null)
        {
            return;
        }
        item.Take(Now(item.Name));
        Persist();
        Show(shown, shownSlot);
    }

    [RelayCommand]
    private void Rename(PresetItem item)
    {
        item.Renaming = !item.Renaming;
        if (!item.Renaming && string.IsNullOrWhiteSpace(item.Name))
        {
            item.Name = texts.UnnamedEffect;
        }
    }

    [RelayCommand]
    private void Delete(PresetItem item)
    {
        Items.Remove(item);
        if (item == editing)
        {
            editing = null;
        }
        Persist();
    }

    private void Follow(PresetItem item)
    {
        editing = item;
        editingSlot = shownSlot;
        Show(shown, shownSlot);
    }

    private void Persist()
    {
        bool saved = store.Write(new LightPresetList([.. Items.Select(i => i.ToPreset(texts.UnnamedEffect))]));
        Message = saved ? "" : texts.PresetsNotSaved;
    }

    // The pad's frames and levels with the pattern the Custom page made them from.
    private LightPreset Now(string name)
    {
        LightSettings now = Lights.Parse(shown!);
        return custom.Describe(LightPreset.From(name, Lights.StoredFrames(shown!), now.Brightness, Math.Max(1, now.Period)));
    }

    private string NewName()
    {
        int n = 1;
        while (Items.Any(i => i.Name == Format(n)))
        {
            n++;
        }
        return Format(n);
    }

    private string Format(int n)
    {
        return string.Format(CultureInfo.CurrentCulture, texts.NewEffectFormat, n);
    }

    private static bool Same(PresetItem item, byte[] blob)
    {
        return Lights.Parse(blob).Period == item.Preset.Period && Lights.StoredFrames(blob).Cast<Rgb>().SequenceEqual(item.Frames.Cast<Rgb>());
    }
}
