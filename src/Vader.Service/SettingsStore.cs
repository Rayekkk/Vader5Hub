using System.Security.AccessControl;
using System.Security.Principal;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Service;

// settings.json in the service's data folder.
internal sealed class SettingsStore(string path, ILog log)
{
    // The service's data folder; backups live in a folder inside it.
    public string Folder => Path.GetDirectoryName(path)!;

    public ServiceSettings Load()
    {
        try
        {
            return ServiceSettings.Parse(File.ReadAllBytes(path));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return new ServiceSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"settings not read, defaults used: {ex.Message}");
            return new ServiceSettings();
        }
    }

    // A new file moved over the old one: a crash leaves the old settings or the new ones, never half a file.
    public bool Save(ServiceSettings settings)
    {
        string temp = $"{path}.{Path.GetRandomFileName()}";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(settings.ToJson());
                file.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log.Write($"settings not saved: {ex.Message}");
            DeleteQuietly(temp);
            return false;
        }
    }

    private static void DeleteQuietly(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover temp file is harmless; the next save uses a new name.
        }
    }

    // The service runs as LocalSystem: a folder that users could write to would let them plant files or links where
    // it writes. Users only read; an existing folder (the installer's) is left as it is.
    public static void CreateProtectedFolder(string folder)
    {
        if (Directory.Exists(folder))
        {
            return;
        }
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(Rule(WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl));
        security.AddAccessRule(Rule(WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl));
        security.AddAccessRule(Rule(WellKnownSidType.BuiltinUsersSid, FileSystemRights.ReadAndExecute));
        new DirectoryInfo(folder).Create(security);
    }

    private static FileSystemAccessRule Rule(WellKnownSidType sid, FileSystemRights rights)
    {
        return new FileSystemAccessRule(new SecurityIdentifier(sid, null), rights,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow);
    }
}
