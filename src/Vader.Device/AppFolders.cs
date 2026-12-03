namespace Vader.Device;

// Where the program keeps its data: %ProgramData%\Vader5 Hub (the service's settings, log and backups)
// and %LOCALAPPDATA%\Vader5 Hub (each user's PC side, light effects and the tray's log). Data left under the program's
// earlier name moves over once.
public static class AppFolders
{
    public const string Name = "Vader5 Hub";
    private const string OldName = "Vader InputBridge";

    // The old service's hiding record: its uninstaller lifts that rule, and a copy would claim a lease this service never took.
    private static readonly string[] NotMoved = ["hiding.json"];

    public static string Machine => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), Name);

    public static string User => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);

    public static string? MoveOldMachine() => MoveOld(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), OldName), Machine);

    public static string? MoveOldUser() => MoveOld(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), OldName), User);

    // Copies each file the new folder lacks, then deletes the old folder. Returns a line for the log, or null when there
    // was nothing to move. A failure keeps the old folder, so the next start tries again and nothing is lost.
    public static string? MoveOld(string from, string to)
    {
        if (!Directory.Exists(from))
        {
            return null;
        }
        try
        {
            int copied = 0;
            foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(from, file);
                string target = Path.Combine(to, relative);
                if (NotMoved.Contains(relative, StringComparer.OrdinalIgnoreCase) || File.Exists(target))
                {
                    continue;
                }
                _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
                copied++;
            }
            Directory.Delete(from, recursive: true);
            return $"moved {copied} files from {from}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"moving {from} failed, kept it: {ex.Message}";
        }
    }
}
