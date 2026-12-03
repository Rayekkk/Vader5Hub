using System.Windows;

namespace Vader.App;

// The built-in Fluent theme, which follows the Windows accent colour, plus the house styles.
internal static class Theme
{
    private static readonly Uri SharedStyles = new("pack://application:,,,/Vader5Hub;component/Themes/Shared.xaml");
    // Application-wide so the views' StaticResource lookups find them while each view is being built.
    private static readonly Uri ToneStyles = new("pack://application:,,,/Vader5Hub;component/Views/Tones.xaml");
    private static readonly Uri EditorStyles = new("pack://application:,,,/Vader5Hub;component/Views/Editor.xaml");

    internal static void Load(Application app, ThemeMode mode)
    {
        app.ThemeMode = mode;
        foreach (Uri styles in new[] { SharedStyles, ToneStyles, EditorStyles })
        {
            if (app.Resources.MergedDictionaries.All(d => d.Source != styles))
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = styles });
            }
        }
    }
}
