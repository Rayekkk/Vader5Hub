using Vader.Core.PcSide;

namespace Vader.Device;

// The user's own light effects (%LOCALAPPDATA%\Vader5 Hub\lights.json, beside pc.json). Only the window reads
// and writes it. A write goes to a temporary file first, so a crash never leaves half of one.
public sealed class LightPresetsFile(string? folder = null) : ILightPresetStore
{
    private const string FileName = "lights.json";

    public string Folder { get; } = folder ?? AppFolders.User;

    public string Path => System.IO.Path.Combine(Folder, FileName);

    public LightPresetList Read()
    {
        try
        {
            return File.Exists(Path) ? LightPresetList.Parse(File.ReadAllBytes(Path)) : LightPresetList.Empty;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return LightPresetList.Empty;
        }
    }

    public bool Write(LightPresetList presets)
    {
        ArgumentNullException.ThrowIfNull(presets);
        string temporary = Path + ".tmp";
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(temporary, presets.ToJson());
            File.Move(temporary, Path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
