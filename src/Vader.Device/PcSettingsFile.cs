using Vader.Core.PcSide;

namespace Vader.Device;

// The PC side's settings for this Windows user (%LOCALAPPDATA%\Vader5 Hub\pc.json, beside the tray's log).
// The window writes it, the tray reads it again whenever it changes. A write goes to a temporary file first, so a
// reader never sees half of one.
public sealed class PcSettingsFile : IPcStore
{
    private const string FileName = "pc.json";

    public PcSettingsFile(string? folder = null)
    {
        Folder = folder ?? AppFolders.User;
    }

    public string Folder { get; }

    public string Path => System.IO.Path.Combine(Folder, FileName);

    public PcSettings Read()
    {
        return TryRead() ?? PcSettings.Default;
    }

    // Null when the file is there but cannot be read now, e.g. while the window replaces it.
    public PcSettings? TryRead()
    {
        try
        {
            return File.Exists(Path) ? PcSettings.Parse(File.ReadAllBytes(Path)) : PcSettings.Default;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public bool Write(PcSettings settings)
    {
        string temporary = Path + ".tmp";
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(temporary, settings.ToJson());
            File.Move(temporary, Path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Raised from a pool thread after the file changed; the reader reads it again.
    public FileSystemWatcher Watch(Action changed)
    {
        Directory.CreateDirectory(Folder);
        var watcher = new FileSystemWatcher(Folder, FileName) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
        watcher.Changed += (_, _) => changed();
        watcher.Created += (_, _) => changed();
        watcher.Renamed += (_, _) => changed();
        watcher.EnableRaisingEvents = true;
        return watcher;
    }
}
