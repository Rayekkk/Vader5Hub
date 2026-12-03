using System.Text;

namespace Vader.Protocol;

// The slot's name inside the profile block: 10 UTF-16 code units from byte 770, zero padded
// (a Space Station log holds "配置1").
public static class ProfileTitle
{
    public const int Index = 770;
    public const int MaxChars = 10;
    private const int Bytes = MaxChars * 2;

    public static string Read(ReadOnlySpan<byte> profile)
    {
        return Encoding.Unicode.GetString(profile.Slice(Index, Bytes)).TrimEnd('￿').TrimEnd('\0');
    }

    // An empty name or Flydigi's own "配置N" (N = slot + 1) is no name of the user's: it is shown as the program's "Profile N".
    public static bool IsDefault(string stored, int slot)
    {
        ArgumentNullException.ThrowIfNull(stored);
        return stored.Length == 0 || stored == $"配置{slot + 1}";
    }

    // Longer names are cut to MaxChars, never through a surrogate pair.
    public static void Write(Span<byte> profile, string title)
    {
        int length = Math.Min(title.Length, MaxChars);
        if (length > 0 && length < title.Length && char.IsHighSurrogate(title[length - 1]))
        {
            length--;
        }
        var area = profile.Slice(Index, Bytes);
        area.Clear();
        Encoding.Unicode.GetBytes(title.AsSpan(0, length), area);
    }
}
