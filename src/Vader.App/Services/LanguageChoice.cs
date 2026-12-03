using System.Globalization;
using System.IO;
using Vader.Device;

namespace Vader.App.Services;

// The Settings page's language row reaches outside the window through this: the saved pick and the window's words.
public interface ILanguageChoice
{
    string? Chosen { get; }

    string SystemLanguage { get; }

    void Save(string? code);

    // Shows the window in the saved language.
    void Apply();
}

public sealed class NoLanguageChoice : ILanguageChoice
{
    public string? Chosen => null;

    public string SystemLanguage => "en";

    public void Save(string? code)
    {
    }

    public void Apply()
    {
    }
}

// apply: rebuilds the window's pages in the saved language.
internal sealed class WindowLanguage(Action apply) : ILanguageChoice
{
    public string? Chosen => LanguageFile.Read();

    public string SystemLanguage => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public void Save(string? code)
    {
        try
        {
            LanguageFile.Write(code);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The pick then lasts until the window closes; nothing else depends on it.
        }
    }

    public void Apply()
    {
        apply();
    }
}
