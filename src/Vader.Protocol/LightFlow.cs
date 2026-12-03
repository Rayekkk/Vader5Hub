using System.Collections.ObjectModel;

namespace Vader.Protocol;

// Space Station's "FlowK5Std" rainbow (LedConstants), the first 10 LEDs of each of the 10 frames it writes for Flow.
internal static class LightFlow
{
    private static readonly ReadOnlyCollection<Rgb> Table = Parse(
        "008080 008080 008080 00718E 00609F 0049B6 002BD4 0000FF 2A00D5 4900B6",
        "00B649 00B649 00B649 009F60 008E71 008080 00718E 00609F 0049B6 002BD4",
        "2BD400 2BD400 2BD400 00FF00 00D52A 00B649 009F60 008E71 008080 00718E",
        "718E00 718E00 718E00 609F00 49B600 2BD400 00FF00 00D52A 00B649 009F60",
        "9F6000 9F6000 9F6000 8E7100 808000 718E00 609F00 49B600 2BD400 00FF00",
        "FF0000 FF0000 FF0000 D42A00 B64900 9F6000 8E7100 808000 718E00 609F00",
        "9F0060 9F0060 9F0060 B60049 D4002B FF0000 D42A00 B64900 9F6000 8E7100",
        "71008E 71008E 71008E 800080 8E0071 9F0060 B60049 D4002B FF0000 D42A00",
        "2A00D5 2A00D5 2A00D5 4900B6 60009F 71008E 800080 8E0071 9F0060 B60049",
        "0049B6 0049B6 0049B6 002BD4 0000FF 2A00D5 4900B6 60009F 71008E 800080");

    public static Rgb Color(int frame, int led)
    {
        return Table[frame * Lights.Leds + led];
    }

    private static ReadOnlyCollection<Rgb> Parse(params string[] rows)
    {
        var table = new List<Rgb>(Lights.Frames * Lights.Leds);
        foreach (var row in rows)
        {
            foreach (var cell in row.Split(' '))
            {
                table.Add(Rgb.Parse(cell) ?? throw new FormatException(cell));
            }
        }
        return table.AsReadOnly();
    }
}
