using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Vader.App.Services;

// A program that can be listed as a game: its .exe and the name to show.
public sealed record GameCandidate(string Path, string Name);

// Where "Add game" finds programs: those running with a window, or a file the user chooses.
public interface IGameSource
{
    IReadOnlyList<GameCandidate> Running();

    GameCandidate? PickExe();
}

// Renders and tests: nothing runs and no dialog opens.
public sealed class NoGames : IGameSource
{
    public IReadOnlyList<GameCandidate> Running()
    {
        return [];
    }

    public GameCandidate? PickExe()
    {
        return null;
    }
}

internal sealed class GameSource(string filter) : IGameSource
{
    public IReadOnlyList<GameCandidate> Running()
    {
        var found = new List<GameCandidate>();
        int self = Environment.ProcessId;
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                if (process.Id != self && process.MainWindowHandle != 0 && Candidate(process) is { } candidate)
                {
                    found.Add(candidate);
                }
            }
        }
        return [.. found.DistinctBy(c => c.Path, StringComparer.OrdinalIgnoreCase).OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    public GameCandidate? PickExe()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Filter = filter, CheckFileExists = true };
        return dialog.ShowDialog() == true ? Named(dialog.FileName) : null;
    }

    // A program running as administrator (or another user) does not tell its path, and one whose .exe was removed or
    // replaced has no version info; either is left out.
    private static GameCandidate? Candidate(Process process)
    {
        try
        {
            return process.MainModule?.FileName is { } path ? Named(path, process.MainWindowTitle) : null;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static GameCandidate Named(string path, string? title = null)
    {
        string? described = FileVersionInfo.GetVersionInfo(path).FileDescription;
        string name = !string.IsNullOrWhiteSpace(described) ? described : !string.IsNullOrWhiteSpace(title) ? title : Path.GetFileNameWithoutExtension(path);
        return new GameCandidate(path, name.Trim());
    }
}
