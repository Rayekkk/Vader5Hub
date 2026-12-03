using System.IO;
using Microsoft.Win32;
using Vader.Core.Blocks;

namespace Vader.App.Services;

// Where a profile file goes and comes from: the file dialogs, behind an interface so the page can be tested.
// Null means the user cancelled; an IOException or UnauthorizedAccessException says why the file could not be used.
public interface IProfileFiles
{
    // The chosen path once the content is written there.
    string? Save(string name, byte[] content, string filter);

    // The chosen file's name and content; the content is null for a file too large to be a profile file.
    (string Name, byte[]? Content)? Open(string filter);
}

public sealed class NoProfileFiles : IProfileFiles
{
    public string? Save(string name, byte[] content, string filter) => null;

    public (string Name, byte[]? Content)? Open(string filter) => null;
}

internal sealed class ProfileFiles : IProfileFiles
{
    public string? Save(string name, byte[] content, string filter)
    {
        var dialog = new SaveFileDialog { FileName = name, DefaultExt = ProfileFile.Extension, Filter = filter, AddExtension = true };
        if (dialog.ShowDialog() != true)
        {
            return null;
        }
        File.WriteAllBytes(dialog.FileName, content);
        return dialog.FileName;
    }

    public (string Name, byte[]? Content)? Open(string filter)
    {
        var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true };
        if (dialog.ShowDialog() != true)
        {
            return null;
        }
        string name = Path.GetFileName(dialog.FileName);
        return new FileInfo(dialog.FileName).Length > ProfileFile.MaxBytes ? (name, null) : (name, File.ReadAllBytes(dialog.FileName));
    }
}
