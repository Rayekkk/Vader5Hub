using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Vader.Core.Blocks;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// One slot of one backup on the Profiles page. Stamp is the backup's name, as RestoreBackup takes it.
public sealed partial class BackupItem(string stamp, DateTime time, int slot, IReadOnlyList<BlockKind> blocks, string when, string what) : ObservableObject
{
    public string Stamp { get; } = stamp;

    public DateTime Time { get; } = time;

    public int Slot { get; } = slot;

    public IReadOnlyList<BlockKind> Blocks { get; } = blocks;

    public string When { get; } = when;

    public string What { get; } = what;

    // The first click on Restore asks; the second restores.
    [ObservableProperty]
    public partial bool Confirming { get; set; }

    internal static IEnumerable<BackupItem> From(Backup backup, IReadOnlyList<SlotItem> slots, DateTime now, ProfileTexts t)
    {
        string stamp = backup.Time.ToString(BlockBackups.TimeFormat, CultureInfo.InvariantCulture);
        string when = WhenText(backup.Time, now, t);
        foreach (BackupSlot part in backup.Slots.Where(p => p.Slot >= 0 && p.Slot < slots.Count))
        {
            var blocks = new List<BlockKind>();
            AddIf(blocks, part.Profile, BlockKind.Profile);
            AddIf(blocks, part.Lights, BlockKind.Lights);
            AddIf(blocks, part.Macros, BlockKind.Macros);
            string what = $"{slots[part.Slot].Label}: {Join(blocks.Select(b => Word(b, t)).ToList(), t)}";
            yield return new BackupItem(stamp, backup.Time, part.Slot, blocks, when, what);
        }
    }

    internal static string WhenText(DateTime time, DateTime now, ProfileTexts t)
    {
        string format = time.Date == now.Date ? t.TodayFormat : time.Date == now.Date.AddDays(-1) ? t.YesterdayFormat : t.DateFormat;
        return time.ToString(format, t.Culture);
    }

    private static void AddIf(List<BlockKind> blocks, string? file, BlockKind kind)
    {
        if (file is not null)
        {
            blocks.Add(kind);
        }
    }

    private static string Word(BlockKind kind, ProfileTexts t)
    {
        return kind switch
        {
            BlockKind.Profile => t.BlockProfile,
            BlockKind.Lights => t.BlockLights,
            _ => t.BlockMacros,
        };
    }

    private static string Join(List<string> words, ProfileTexts t)
    {
        return words.Count < 2 ? string.Concat(words) : string.Join(", ", words[..^1]) + t.And + words[^1];
    }
}
