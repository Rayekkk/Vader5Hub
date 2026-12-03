using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Vader.App.Services;

// The diagnostics file (Settings › Program): where it goes, behind an interface so the page can be tested. Null means
// the user cancelled; an IOException or UnauthorizedAccessException says why it could not be written.
public interface IDiagnostics
{
    string? Save(string name, string status, string filter, string hidden);
}

public sealed class NoDiagnostics : IDiagnostics
{
    public string? Save(string name, string status, string filter, string hidden) => null;
}

internal sealed class DiagnosticsFile : IDiagnostics
{
    public string? Save(string name, string status, string filter, string hidden)
    {
        var dialog = new SaveFileDialog { FileName = name, DefaultExt = ".zip", Filter = filter, AddExtension = true };
        if (dialog.ShowDialog() != true)
        {
            return null;
        }
        string user = Environment.UserName;
        using FileStream output = File.Create(dialog.FileName);
        Diagnostics.Write(output, [("status.txt", status), .. Diagnostics.Sources().Select(s => (s.Name, Diagnostics.Read(s.Path)))], user, hidden);
        return dialog.FileName;
    }
}

public static class Diagnostics
{
    // The service logs at 1 MB per file; anything far larger is not ours.
    private const long MaxFileBytes = 4 << 20;
    // A shorter name would also be replaced inside ordinary words.
    private const int MinBareName = 4;

    public static string WindowLog => Path.Combine(UserFolder, "window.log");

    private static string UserFolder => Vader.Device.AppFolders.User;

    public static IEnumerable<(string Name, string Path)> Sources()
    {
        string service = Vader.Device.AppFolders.Machine;
        string user = UserFolder;
        return
        [
            ("service.log", Path.Combine(service, "service.log")),
            ("service.old.log", Path.Combine(service, "service.old.log")),
            ("settings.json", Path.Combine(service, "settings.json")),
            ("agent.log", Path.Combine(user, "agent.log")),
            ("agent.old.log", Path.Combine(user, "agent.old.log")),
            ("pc.json", Path.Combine(user, "pc.json")),
            ("window.log", WindowLog),
        ];
    }

    // Null for a file that is not there or cannot be read; the service may be writing it, so it is shared.
    public static string? Read(string path)
    {
        try
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length > MaxFileBytes)
            {
                return null;
            }
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static void Write(Stream output, IEnumerable<(string Name, string? Text)> files, string user, string hidden)
    {
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        foreach ((string name, string? text) in files)
        {
            if (text is null)
            {
                continue;
            }
            using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            writer.Write(Hide(text, user, hidden));
        }
    }

    // The user's name in profile paths (C:\Users\name, also with / or \\ as in JSON) and, when long enough, anywhere.
    public static string Hide(string text, string user, string hidden)
    {
        if (user.Length == 0)
        {
            return text;
        }
        string name = Regex.Escape(user);
        string paths = Regex.Replace(text, @"(Users(?:\\\\|\\|/))" + name + @"(?=\\|/|""|\s|$)", "$1" + hidden.Replace("$", "$$", StringComparison.Ordinal), RegexOptions.IgnoreCase);
        return user.Length >= MinBareName ? Regex.Replace(paths, @"\b" + name + @"\b", hidden.Replace("$", "$$", StringComparison.Ordinal), RegexOptions.IgnoreCase) : paths;
    }
}
