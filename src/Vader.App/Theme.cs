using System.Windows;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;
using Wpf.Ui.Markup;

namespace Vader.App;

// WPF-UI's Fluent theme, which follows the Windows accent colour, plus the house styles.
internal static class Theme
{
    // Mica shows through wherever a page leaves its background transparent.
    internal const WindowBackdropType Backdrop = WindowBackdropType.Mica;

    private static readonly Uri SharedStyles = new("pack://application:,,,/Vader5Hub;component/Themes/Shared.xaml");
    // Application-wide so the views' StaticResource lookups find them while each view is being built.
    private static readonly Uri ToneStyles = new("pack://application:,,,/Vader5Hub;component/Views/Tones.xaml");
    private static readonly Uri EditorStyles = new("pack://application:,,,/Vader5Hub;component/Views/Editor.xaml");

    // theme: null follows Windows.
    internal static void Load(Application app, ApplicationTheme? theme)
    {
        // Applying a theme swaps the ThemesDictionary for a plain one, so the controls dictionary marks a loaded theme.
        if (!app.Resources.MergedDictionaries.OfType<ControlsDictionary>().Any())
        {
            app.Resources.MergedDictionaries.Add(new ThemesDictionary { Theme = theme ?? ApplicationTheme.Light });
            app.Resources.MergedDictionaries.Add(new ControlsDictionary());
        }
        foreach (Uri styles in new[] { SharedStyles, ToneStyles, EditorStyles })
        {
            if (app.Resources.MergedDictionaries.All(d => d.Source != styles))
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = styles });
            }
        }
        if (theme is { } chosen)
        {
            ApplicationThemeManager.Apply(chosen, Backdrop, updateAccent: true);
        }
        else
        {
            ApplicationThemeManager.ApplySystemTheme(updateAccent: true);
        }
    }
}
