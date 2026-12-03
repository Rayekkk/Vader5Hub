using Vader.Core;

namespace Vader.Service;

// Where the service keeps the blocks it backed up before writing over them (BlockBackups names the files).
internal interface IBackupStore
{
    bool Exists(string name);

    // False when the file could not be written; the caller then does not write the pad.
    bool Write(string name, byte[] bytes);

    IReadOnlyList<string> List();

    // Null when the file is missing or unreadable.
    byte[]? Read(string name);
}

// %ProgramData%\Vader5 Hub\backups, readable by users (the installer's folder rights), newest MaxFiles kept.
internal sealed class FileBackupStore(string folder, ILog log) : IBackupStore
{
    private const int MaxFiles = 200;

    public bool Exists(string name)
    {
        return File.Exists(Path.Combine(folder, name));
    }

    public bool Write(string name, byte[] bytes)
    {
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, name), bytes);
            Prune();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"backup {name} not written: {ex.Message}");
            return false;
        }
    }

    public IReadOnlyList<string> List()
    {
        try
        {
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.bin") : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"backups not listed: {ex.Message}");
            return [];
        }
    }

    public byte[]? Read(string name)
    {
        try
        {
            return File.ReadAllBytes(Path.Combine(folder, name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"backup {name} not read: {ex.Message}");
            return null;
        }
    }

    // File names start with their time, so name order is age order.
    private void Prune()
    {
        var files = Directory.GetFiles(folder, "*.bin").Order(StringComparer.Ordinal).ToList();
        foreach (string old in files.Take(Math.Max(0, files.Count - MaxFiles)))
        {
            File.Delete(old);
        }
    }
}
