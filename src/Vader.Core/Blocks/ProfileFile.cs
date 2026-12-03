using System.Text.Json;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.Core.Blocks;

public enum ProfileFileProblem
{
    None,
    OtherFirmware,
    OtherLayout,
    BadMacros,
}

// A slot saved to a .vaderprofile file: the pad's profile, lights and macros blocks as read,
// the PC side's settings for the slot and the pad firmware they came from. JSON with the blocks in base64, so the file
// can be looked at; it goes back only into the active slot, through the same writes as any edit.
public sealed record ProfileFile(int Format, DateTime Saved, string? Firmware, string Name, byte[] Profile, byte[] Lights, byte[] Macros, PcProfile Pc)
{
    public const int CurrentFormat = 1;
    public const string Extension = ".vaderprofile";
    // A real file is a few kilobytes; anything far larger is not one and is not read into memory.
    public const int MaxBytes = 1 << 20;

    public byte[] ToJson()
    {
        return JsonSerializer.SerializeToUtf8Bytes(this, ProfileFileJsonContext.Default.ProfileFile);
    }

    // Null when the bytes are not a profile file this version reads.
    public static ProfileFile? Parse(byte[] json)
    {
        try
        {
            ProfileFile? read = JsonSerializer.Deserialize(json, ProfileFileJsonContext.Default.ProfileFile);
            if (read is not { Format: CurrentFormat, Profile: not null, Lights: not null, Macros: not null })
            {
                return null;
            }
            return read with { Name = read.Name ?? "", Pc = PcSettings.Clean(read.Pc) };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Whether it may go to a pad whose slot holds these blocks now. The service refuses a block of another length or
    // format and a macro blob MacroBlob does not build (BlockWrites); this says so before anything is written.
    public ProfileFileProblem Check(string? padFirmware, byte[] profile, byte[] lights, byte[] macros)
    {
        if (Firmware is not null && padFirmware is not null && !string.Equals(Firmware, padFirmware, StringComparison.Ordinal))
        {
            return ProfileFileProblem.OtherFirmware;
        }
        if (!SameLayout(Profile, profile) || !SameLayout(Lights, lights) || !SameLayout(Macros, macros))
        {
            return ProfileFileProblem.OtherLayout;
        }
        return MacroBlob.IsCanonical(Macros) ? ProfileFileProblem.None : ProfileFileProblem.BadMacros;
    }

    private static bool SameLayout(byte[] file, byte[] pad)
    {
        return file.Length == pad.Length && pad.Length >= BlockWrites.FormatBytes
            && file.AsSpan(0, BlockWrites.FormatBytes).SequenceEqual(pad.AsSpan(0, BlockWrites.FormatBytes));
    }
}
