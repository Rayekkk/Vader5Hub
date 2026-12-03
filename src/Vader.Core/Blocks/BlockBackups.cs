using System.Globalization;
using System.Text.RegularExpressions;
using Vader.Protocol;

namespace Vader.Core.Blocks;

// Any of the files may be missing: the service backs up only the blocks it writes.
public sealed record BackupSlot(int Slot, string? Profile, string? Lights, string? Macros);

public sealed record Backup(DateTime Time, IReadOnlyList<BackupSlot> Slots);

// The service's backups, made before its first write over a block: one folder of files named
// "{time}-{profile|lights|macros}{slot}.bin" holding the block's bytes as the pad had them.
public static partial class BlockBackups
{
    public const string TimeFormat = "yyyy-MM-dd_HH-mm-ss";

    // The time a backup is named by: the one the app sent with the write, so the blocks of one change form one backup,
    // or now. Only a time in TimeFormat is taken, since it becomes part of a file name.
    public static string Stamp(string? requested, DateTime now)
    {
        bool wellFormed = requested is not null
            && DateTime.TryParseExact(requested, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            && time.ToString(TimeFormat, CultureInfo.InvariantCulture) == requested;
        return wellFormed ? requested! : now.ToString(TimeFormat, CultureInfo.InvariantCulture);
    }

    // The file for a block about to be written, or null when this stamp already holds one: a session of live writes
    // keeps the slot's block as it was before the first of them.
    public static string? NewBackup(string? requested, DateTime now, BlockKind kind, int slot, Func<string, bool> exists)
    {
        string name = FileName(Stamp(requested, now), kind, slot)!;
        return exists(name) ? null : name;
    }

    // Null unless stamp is a well-formed backup time.
    public static string? FileName(string stamp, BlockKind kind, int slot)
    {
        return Stamp(stamp, DateTime.MinValue) == stamp ? $"{stamp}-{Name(kind)}{slot}.bin" : null;
    }

    // Newest first.
    public static IReadOnlyList<Backup> Find(IEnumerable<string> files)
    {
        var found = new List<(string Path, DateTime Time, string Kind, int Slot)>();
        foreach (string path in files)
        {
            var m = BackupName().Match(Path.GetFileName(path));
            if (m.Success && DateTime.TryParseExact(m.Groups["time"].Value, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
            {
                found.Add((path, time, m.Groups["kind"].Value, m.Groups["slot"].Value[0] - '0'));
            }
        }
        return [.. found.GroupBy(f => f.Time)
            .Select(g => new Backup(g.Key, Slots(g)))
            .OrderByDescending(b => b.Time)];
    }

    private static List<BackupSlot> Slots(IEnumerable<(string Path, DateTime Time, string Kind, int Slot)> files)
    {
        return [.. files.GroupBy(f => f.Slot)
            .OrderBy(s => s.Key)
            .Select(s => new BackupSlot(s.Key, PathOf(s, BlockKind.Profile), PathOf(s, BlockKind.Lights), PathOf(s, BlockKind.Macros)))];
    }

    private static string? PathOf(IEnumerable<(string Path, DateTime Time, string Kind, int Slot)> files, BlockKind kind)
    {
        return files.FirstOrDefault(f => f.Kind == Name(kind)).Path;
    }

    private static string Name(BlockKind kind)
    {
        return kind switch
        {
            BlockKind.Profile => "profile",
            BlockKind.Lights => "lights",
            _ => "macros",
        };
    }

    [GeneratedRegex(@"^(?<time>\d{4}-\d\d-\d\d_\d\d-\d\d-\d\d)-(?<kind>profile|lights|macros)(?<slot>[0-3])\.bin$")]
    private static partial Regex BackupName();
}
