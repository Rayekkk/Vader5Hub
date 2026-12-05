using Vader.Core;

namespace Vader.Device;

// Descendants lists the instance IDs below a pad root (real one: DeviceTree.Descendants).
public sealed record HideSetup(IHidHide HidHide, string JournalPath, string AppPath, ILog Log, Func<string, IEnumerable<string>> Descendants)
{
    // Kept beside the journal; unlike it, it outlives the rule.
    public string KnownPath => Path.Combine(Path.GetDirectoryName(JournalPath) ?? "", "xinput-known.json");
}

// Hides the pad's XInput function (MI_00 and its IG_ children) with HidHide so Steam does not list it as a second
// pad. HidHide only stops new opens, so the rule is kept while the pad is away and a program that
// already holds the XInput pad keeps it until the pad reconnects. This replaces restarting MI_00,
// which Windows vetoed. A rule over a present pad is taken only after the 0x11 acknowledgement; Arm takes one over
// the instances the pad had last time, while it is away.
// The journal is written before any change, so a crash is undone by Recover on the next service start.
public sealed class HideLease : IDisposable
{
    private const string DamagedSuffix = ".damaged";

    private readonly HideSetup setup;
    private readonly HideJournal journal;
    private bool disposed;

    private HideLease(HideSetup setup, HideJournal journal)
    {
        this.setup = setup;
        this.journal = journal;
    }

    public string Root => journal.Root;

    private IHidHide Api => setup.HidHide;

    // False when the pad now has XInput instances this rule does not hide (e.g. another USB port).
    public bool Covers(IEnumerable<string> instances)
    {
        return !instances.Except(journal.Instances, StringComparer.OrdinalIgnoreCase).Any();
    }

    public static void CheckAvailable(IHidHide hidHide)
    {
        if (!hidHide.IsInstalled || !hidHide.IsOperational)
        {
            throw new IOException("The HidHide driver is not available. Complete Vader5 Hub setup.");
        }
        if (hidHide.IsAppListInverted)
        {
            throw new IOException("HidHide uses an inverted application list; the existing setting will not be changed.");
        }
    }

    public static HideLease Create(HideSetup setup, string root)
    {
        var instances = setup.Descendants(root).Where(DevicePolicy.IsXInputInstance).ToArray();
        if (instances.Length == 0)
        {
            throw new IOException("The Vader 5 Pro has no XInput function to hide.");
        }
        return Create(setup, root, instances, "Hid");
    }

    // Null when no instances are known yet: the pad has never been hidden on this PC.
    public static HideLease? Arm(HideSetup setup)
    {
        var known = KnownXInput.Read(setup.KnownPath);
        return known is null ? null : Create(setup, known.Root, known.Instances, "Hiding ahead of the pad");
    }

    private static HideLease Create(HideSetup setup, string root, string[] instances, string verb)
    {
        if (File.Exists(setup.JournalPath))
        {
            throw new IOException("A previous hiding rule must be recovered first.");
        }
        var blocked = setup.HidHide.BlockedInstanceIds.ToArray();
        bool active = setup.HidHide.IsActive;
        if (!DevicePolicy.CanActivate(active, setup.HidHide.IsAppListInverted, blocked, root, instances))
        {
            throw new IOException("Hiding would change other programs' HidHide rules or settings; nothing was changed.");
        }
        var journal = new HideJournal
        {
            AppPath = setup.AppPath,
            Root = root,
            Instances = instances,
            AddedInstances = instances.Except(blocked, StringComparer.OrdinalIgnoreCase).ToArray(),
            Activated = !active,
            InitialBlocked = blocked,
        };
        journal.Write(setup.JournalPath);
        var lease = new HideLease(setup, journal);
        lease.Apply(instances);
        setup.Log.Write($"{verb} {instances.Length} XInput instances of the Vader 5 Pro: {string.Join(", ", instances)}");
        lease.Remember();
        return lease;
    }

    // A reconnect gives the XInput function a new IG_ child: it joins this rule, so nothing is
    // unhidden in between. Instances that are gone stay in the rule until it is removed.
    public void Extend(IEnumerable<string> instances)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        var added = instances.Where(DevicePolicy.IsXInputInstance).Except(journal.Instances, StringComparer.OrdinalIgnoreCase).ToArray();
        if (added.Length == 0)
        {
            return;
        }
        var fresh = added.Except(Api.BlockedInstanceIds, StringComparer.OrdinalIgnoreCase).ToArray();
        journal.Instances = [.. journal.Instances, .. added];
        journal.AddedInstances = [.. journal.AddedInstances, .. fresh];
        journal.Write(setup.JournalPath);
        foreach (var id in fresh)
        {
            Api.AddBlockedInstanceId(id);
        }
        Confirm(added);
        setup.Log.Write("Hiding rule extended to " + string.Join(", ", added));
        Remember();
    }

    // Losing the record costs only the head start on the next appearance, so a failed write does not fail the rule.
    private void Remember()
    {
        try
        {
            KnownXInput.Remember(setup.KnownPath, journal.Root, journal.Instances);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            setup.Log.Write($"Recording the pad's XInput instances failed: {ex.Message}");
        }
    }

    // Undoes a rule a crashed run left behind. A journal of another installation is refused, not undone.
    public static void Recover(HideSetup setup)
    {
        string path = setup.JournalPath;
        if (!File.Exists(path))
        {
            return;
        }
        var journal = HideJournal.Read(path);
        if (journal is null)
        {
            // Kept for diagnosis without blocking the service forever.
            File.Move(path, path + DamagedSuffix, overwrite: true);
            setup.Log.Write($"Damaged hiding record moved to {Path.GetFileName(path)}{DamagedSuffix}; check HidHide for a leftover Vader rule.");
            return;
        }
        if (!BelongsTo(journal, setup.AppPath))
        {
            throw new IOException("The stored hiding rule cannot be attributed to this installation.");
        }
        setup.Log.Write("Removing the hiding rule a previous run left behind.");
        using var lease = new HideLease(setup, journal);
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }
        foreach (var id in journal.AddedInstances)
        {
            Api.RemoveBlockedInstanceId(id);
        }
        if (journal.Activated && Api.BlockedInstanceIds.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(journal.InitialBlocked))
        {
            Api.IsActive = false;
        }
        File.Delete(setup.JournalPath);
        disposed = true;
        setup.Log.Write("Owned hiding rule removed; previous HidHide settings retained.");
    }

    private void Apply(string[] instances)
    {
        try
        {
            foreach (var id in journal.AddedInstances)
            {
                Api.AddBlockedInstanceId(id);
            }
            if (journal.Activated)
            {
                Api.IsActive = true;
            }
            if (!Api.IsActive)
            {
                throw new IOException("HidHide did not switch on.");
            }
            Confirm(instances);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void Confirm(string[] instances)
    {
        if (instances.Except(Api.BlockedInstanceIds, StringComparer.OrdinalIgnoreCase).Any())
        {
            throw new IOException("Hiding the XInput function was not confirmed.");
        }
    }

    private static bool BelongsTo(HideJournal journal, string appPath)
    {
        return DevicePolicy.IsVaderRoot(journal.Root)
            && journal.Instances.All(DevicePolicy.IsXInputInstance)
            && !journal.AddedInstances.Except(journal.Instances, StringComparer.OrdinalIgnoreCase).Any()
            && string.Equals(journal.AppPath, appPath, StringComparison.OrdinalIgnoreCase);
    }
}
