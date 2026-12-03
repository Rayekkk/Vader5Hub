using System.Windows;
using System.Windows.Interop;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.Services;

// Asks the user for any colour; null when they cancel.
public interface IColorPicker
{
    Rgb? Pick(Rgb start);
}

// Windows' colour dialog over the settings window.
public sealed class WindowsColorPicker : IColorPicker
{
    public Rgb? Pick(Rgb start)
    {
        Window? owner = Application.Current?.MainWindow;
        nint handle = owner is null ? 0 : new WindowInteropHelper(owner).Handle;
        return Device.ColorDialog.Pick(handle, start.R, start.G, start.B) is { } c ? new Rgb(c.R, c.G, c.B) : null;
    }
}

// Renders and tests: no dialog.
public sealed class NoColorPicker : IColorPicker
{
    public Rgb? Pick(Rgb start)
    {
        return null;
    }
}

// The user's light effects kept in memory: renders and tests, which must not touch the user's lights.json.
public sealed class MemoryLightPresets(LightPresetList? start = null) : ILightPresetStore
{
    public LightPresetList Stored { get; private set; } = start ?? LightPresetList.Empty;

    public LightPresetList Read()
    {
        return Stored;
    }

    public bool Write(LightPresetList presets)
    {
        Stored = presets;
        return true;
    }
}

// What the Lights page uses outside the pad.
public sealed record LightServices(ILightPresetStore Presets, IColorPicker Picker)
{
    public static LightServices InMemory() => new(new MemoryLightPresets(), new NoColorPicker());
}
