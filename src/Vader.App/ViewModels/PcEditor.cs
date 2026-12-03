using Vader.Core.PcSide;

namespace Vader.App.ViewModels;

// The PC side's settings as the window edits them: every change is written at once, and the tray reads the file again
// (Vader.Agent's PcAgent). Unlike the pad's blocks there is no backup: the file is this program's own.
public sealed class PcEditor(IPcStore store)
{
    public PcSettings Settings { get; private set; } = store.Read();

    // False when the last write failed (the message tells the user).
    public bool Saved { get; private set; } = true;

    public void Reload()
    {
        Settings = store.Read();
    }

    public void Change(Func<PcSettings, PcSettings> change)
    {
        Settings = change(Settings);
        Saved = store.Write(Settings);
    }

    public PcProfile Profile(int? slot)
    {
        return slot is { } s ? Settings.Profile(s) : PcProfile.Empty;
    }

    public void ChangeProfile(int? slot, Func<PcProfile, PcProfile> change)
    {
        if (slot is { } s)
        {
            Change(settings => settings.WithProfile(s, change(settings.Profile(s))));
        }
    }

    public PcBinding? Binding(int? slot, int padKey)
    {
        return Profile(slot).Bindings.FirstOrDefault(b => b.PadKey == padKey);
    }

    // Null removes the key's binding.
    public void Bind(int? slot, int padKey, PcBinding? binding)
    {
        ChangeProfile(slot, p => p with { Bindings = [.. p.Bindings.Where(b => b.PadKey != padKey), .. binding is null ? [] : new[] { binding }] });
    }
}
