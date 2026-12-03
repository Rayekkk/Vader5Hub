using System.Globalization;
using Vader.Core;
using Vader.Device;

namespace Vader.Agent;

// The tray's texts in the language picked in the window (Vader.Device LanguageFile), read again once the pick changes,
// so the menu follows a new pick without a restart.
internal sealed class TrayLanguage
{
    private readonly Lock gate = new();
    private DateTime stamp = DateTime.MinValue;
    private Texts texts = Texts.For(UiLanguage.English);

    public Texts Current
    {
        get
        {
            DateTime now = LanguageFile.Stamp();
            lock (gate)
            {
                if (now != stamp)
                {
                    stamp = now;
                    texts = Texts.For(UiLanguage.Resolve(LanguageFile.Read(), CultureInfo.CurrentUICulture.TwoLetterISOLanguageName));
                }
                return texts;
            }
        }
    }
}
