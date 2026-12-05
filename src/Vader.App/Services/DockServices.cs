using System.IO;
using Microsoft.Win32;
using Vader.Protocol.Dock;

namespace Vader.App.Services;

// What the Dock page uses outside the service: the colour dialog, a picture chosen by the user, the dock's factory
// animation as Space Station ships it, and a ticker for the preview.
public sealed record DockServices(IColorPicker Picker, Func<(string Name, DockPicture Picture)?> ChoosePicture,
    Func<int, DockAnimation?> FactoryAnimation, ITicker? Ticker)
{
    public static DockServices None => new(new NoColorPicker(), () => null, _ => null, null);

    // The file dialog; throws (NotSupportedException, FileFormatException, IOException) for a file that is no picture.
    public static (string Name, DockPicture Picture)? AskForPicture()
    {
        var dialog = new OpenFileDialog { Filter = "JPG, PNG, GIF|*.jpg;*.jpeg;*.png;*.gif", CheckFileExists = true };
        return dialog.ShowDialog() == true ? (Path.GetFileName(dialog.FileName), DockPicture.Load(dialog.FileName)) : null;
    }

    // shortcut: looks only where Space Station installs by default; read the install path from its uninstall
    // entry if users report it elsewhere. Null without Space Station: the animation is Flydigi's and is not shipped here.
    public static DockAnimation? ReadFactoryAnimation(int deviceType)
    {
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Flydigi Space Station",
            "Configs", "Charger", "cd2", "default", $"default_mapping_{deviceType}.dat");
        try
        {
            return File.Exists(path) ? DockDefaultFile.Parse(File.ReadAllBytes(path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
