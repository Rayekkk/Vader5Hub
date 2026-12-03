namespace Vader.Device;

// The language this Windows user picked for the window and the tray (%LOCALAPPDATA%\Vader5 Hub\language.txt): a code
// from Vader.Core UiLanguage, or nothing for the system's.
public static class LanguageFile
{
    public static string Path => System.IO.Path.Combine(AppFolders.User, "language.txt");

    // Null when nothing was picked or the file cannot be read: the system's language then.
    public static string? Read()
    {
        try
        {
            string code = File.ReadAllText(Path).Trim();
            return code.Length == 0 ? null : code;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void Write(string? code)
    {
        _ = Directory.CreateDirectory(AppFolders.User);
        File.WriteAllText(Path, code ?? "");
    }

    // Changes when the choice is written, so the tray picks it up without reading the file each time.
    public static DateTime Stamp()
    {
        return File.GetLastWriteTimeUtc(Path);
    }
}
