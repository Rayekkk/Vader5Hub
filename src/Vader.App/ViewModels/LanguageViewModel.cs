using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Vader.App.Services;
using Vader.Core;

namespace Vader.App.ViewModels;

// The Settings page's language row: the system's language first, then every UiLanguage by its own name. A pick is saved
// and applied at once; the tray follows the file on its own.
public sealed partial class LanguageViewModel : ObservableObject
{
    private readonly ILanguageChoice choice;
    private int index;

    public LanguageViewModel(ILanguageChoice choice, SupportTexts texts)
    {
        this.choice = choice;
        Texts = texts;
        string system = UiLanguage.NameOf(UiLanguage.Resolve(null, choice.SystemLanguage));
        Choices = [string.Format(CultureInfo.InvariantCulture, texts.SystemLanguageFormat, system), .. UiLanguage.All.Select(l => l.Name)];
        int known = UiLanguage.All.ToList().FindIndex(l => l.Code == choice.Chosen);
        index = known + 1;
    }

    public SupportTexts Texts { get; }

    public IReadOnlyList<string> Choices { get; }

    public int Index
    {
        get => index;
        set
        {
            if (value < 0 || value >= Choices.Count || !SetProperty(ref index, value))
            {
                return;
            }
            choice.Save(value == 0 ? null : UiLanguage.All[value - 1].Code);
            choice.Apply();
        }
    }
}
