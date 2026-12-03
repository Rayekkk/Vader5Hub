using System.Text.Json;
using Vader.Protocol;

namespace Vader.Core.PcSide;

// Where the user's own light effects are kept (a file beside pc.json; a fake in tests and renders).
public interface ILightPresetStore
{
    LightPresetList Read();

    bool Write(LightPresetList presets);
}

// One of the user's own light effects: the 10 stored frames of mode 7, each frame its 10 LEDs as one
// RRGGBB hex string, so the file stays readable. Pattern, Colors and Left are the ready pattern the frames were made
// from on the Custom page (0: hand painted), so loading the effect shows that pattern again; files from before they
// existed read as hand painted.
public sealed record LightPreset(string Name, int Brightness, int Period, IReadOnlyList<string> Frames, int Pattern = 0,
    IReadOnlyList<string>? Colors = null, bool Left = false)
{
    private const int HexPerLed = 6;
    private const int MaxLevel = 100;
    // The Custom page's pattern list: hand painted, colour flow, gradient, breath, one colour, rainbow.
    private const int PatternCount = 6;

    public static string Hex(Rgb color)
    {
        return Convert.ToHexString([color.R, color.G, color.B]);
    }

    public IReadOnlyList<Rgb> ColorList()
    {
        return [.. (Colors ?? []).Select(Convert.FromHexString).Select(b => new Rgb(b[0], b[1], b[2]))];
    }

    public static LightPreset From(string name, Rgb[,] frames, int brightness, int period)
    {
        ArgumentNullException.ThrowIfNull(frames);
        var rows = new string[Lights.Frames];
        for (int f = 0; f < Lights.Frames; f++)
        {
            var bytes = new byte[Lights.Leds * 3];
            for (int led = 0; led < Lights.Leds; led++)
            {
                bytes[led * 3] = frames[f, led].R;
                bytes[led * 3 + 1] = frames[f, led].G;
                bytes[led * 3 + 2] = frames[f, led].B;
            }
            rows[f] = Convert.ToHexString(bytes);
        }
        return new LightPreset(name, brightness, period, rows);
    }

    public Rgb[,] ToFrames()
    {
        var frames = new Rgb[Lights.Frames, Lights.Leds];
        for (int f = 0; f < Lights.Frames; f++)
        {
            byte[] bytes = Convert.FromHexString(Frames[f]);
            for (int led = 0; led < Lights.Leds; led++)
            {
                frames[f, led] = new Rgb(bytes[led * 3], bytes[led * 3 + 1], bytes[led * 3 + 2]);
            }
        }
        return frames;
    }

    internal bool Valid()
    {
        return !string.IsNullOrWhiteSpace(Name) && Brightness is >= 0 and <= MaxLevel && Period is >= 1 and <= MaxLevel
            && Frames is { Count: Lights.Frames } && Frames.All(f => Hexes(f, Lights.Leds));
    }

    // A pattern that cannot be shown again leaves the frames as hand painted.
    internal LightPreset Cleaned()
    {
        bool shown = Pattern is > 0 and < PatternCount && Colors is not null && Colors.Count <= Lights.Leds && Colors.All(c => Hexes(c, 1));
        return shown ? this : this with { Pattern = 0, Colors = null, Left = false };
    }

    private static bool Hexes(string? text, int colors)
    {
        return text is not null && text.Length == colors * HexPerLed && text.All(char.IsAsciiHexDigit);
    }
}

public sealed record LightPresetList(IReadOnlyList<LightPreset> Items)
{
    public static LightPresetList Empty { get; } = new([]);

    // A damaged file reads as no effects; a damaged entry is left out, so the rest still load.
    public static LightPresetList Parse(byte[] json)
    {
        try
        {
            LightPresetList? read = JsonSerializer.Deserialize(json, PcJsonContext.Default.LightPresetList);
            return new LightPresetList([.. (read?.Items ?? []).Where(p => p is not null && p.Valid()).Select(p => p.Cleaned())]);
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public byte[] ToJson()
    {
        return JsonSerializer.SerializeToUtf8Bytes(this, PcJsonContext.Default.LightPresetList);
    }
}
