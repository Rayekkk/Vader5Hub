using Vader.Core.Blocks;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// What a profile file holds, line by line, for the confirmation before it is loaded.
internal static class ProfileFileLines
{
    public static IReadOnlyList<string> For(ProfileFile file, ProfileFileTexts texts, Func<int, string> keyName, Func<PcBinding, string> target)
    {
        IReadOnlyList<Macro> macros = MacroBlob.Parse(file.Macros).Macros;
        string macroLine = macros.Count == 0
            ? texts.NoMacros
            : string.Format(System.Globalization.CultureInfo.CurrentCulture, texts.MacrosFormat, macros.Count, string.Join(", ", macros.Select(m => keyName(m.Key))));
        return [texts.BlocksLine, texts.LightsLine, macroLine, PcLine(file.Pc, texts, keyName, target)];
    }

    private static string PcLine(PcProfile pc, ProfileFileTexts texts, Func<int, string> keyName, Func<PcBinding, string> target)
    {
        var parts = new List<string>();
        if (pc.Bindings.Count > 0)
        {
            parts.Add(string.Join(", ", pc.Bindings.Select(b => $"{keyName(b.PadKey)} → {target(b)}")));
        }
        if (pc.Gyro.On)
        {
            parts.Add(texts.GyroMouse);
        }
        if (pc.StickSettings.Stick != MouseStick.Off)
        {
            parts.Add(texts.StickMouse);
        }
        return parts.Count == 0 ? texts.NoPc : string.Format(System.Globalization.CultureInfo.CurrentCulture, texts.PcFormat, string.Join(" · ", parts));
    }
}
