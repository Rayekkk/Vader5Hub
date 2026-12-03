namespace Vader.Core;

// The languages of the window, the tray and the installer, each named in itself. The user's choice wins; without one
// the Windows display language is used when it is among them, English otherwise.
public static class UiLanguage
{
    public const string English = "en";

    public static IReadOnlyList<(string Code, string Name)> All { get; } =
    [
        (English, "English"),
        ("pl", "Polski"),
        ("de", "Deutsch"),
        ("fr", "Français"),
        ("es", "Español"),
        ("pt", "Português (Brasil)"),
        ("it", "Italiano"),
        ("ru", "Русский"),
    ];

    public static string Resolve(string? chosen, string systemTwoLetter)
    {
        return Known(chosen) ?? Known(systemTwoLetter) ?? English;
    }

    public static string NameOf(string code)
    {
        return All.FirstOrDefault(l => l.Code == code).Name ?? code;
    }

    private static string? Known(string? code)
    {
        return code is not null && All.Any(l => l.Code == code) ? code : null;
    }
}
