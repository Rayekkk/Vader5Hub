using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Macros page. Unlike the other pages nothing goes to the pad until Apply: Apply
// writes the macro blob, then marks each macro's key in the profile's key map (0x20) and frees keys whose
// macro is gone. Recording reads the pad's input at its full rate (InputFeed.Full).
public sealed partial class MacrosViewModel : ObservableObject
{
    private const int NewIntervalMs = 50;

    private readonly IBridgeConnection connection;
    private readonly BlockEditor block;
    private readonly BlockEditor profile;
    private readonly IReadOnlyList<StepTarget> targets;
    private readonly PcEditor pc;
    // Keys of the slot that left Macro on the Buttons page.
    private readonly HashSet<(int? Slot, int Key)> dropped = [];
    private MacroRecorder? recorder;
    private MacroItem? recordTarget;
    private int version = MacroSet.FactoryVersion;
    private ResultKind written;
    private ResultKind bound;
    private int? wanted;
    private int? draftSlot;

    public MacrosViewModel(IBridgeConnection connection, BlockEditor block, BlockEditor profile, MacroTexts texts, UiThread ui, PcEditor pc)
    {
        this.connection = connection;
        this.block = block;
        this.profile = profile;
        this.pc = pc;
        Texts = texts;
        targets = StepTarget.All(texts);
        block.Loaded += Show;
        block.Wrote += result => written = result;
        profile.Wrote += result => bound = result;
        connection.InputReceived += snapshot => ui.Post(() => OnInput(snapshot));
    }

    public MacroTexts Texts { get; }

    public ObservableCollection<MacroItem> Macros { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial MacroItem? Selected { get; set; }

    [ObservableProperty]
    public partial bool Loaded { get; set; }

    [ObservableProperty]
    public partial bool Dirty { get; set; }

    [ObservableProperty]
    public partial bool Recording { get; set; }

    [ObservableProperty]
    public partial string Problem { get; set; } = "";

    [ObservableProperty]
    public partial string Note { get; set; } = "";

    [ObservableProperty]
    public partial string CountLine { get; set; } = "";

    public bool HasSelection => Selected is not null;

    [RelayCommand]
    private void New()
    {
        int? free = MacroItem.Keys.Cast<int?>().FirstOrDefault(k => Macros.All(m => m.Key != k));
        if (!Loaded || free is not { } key || Macros.Count >= MacroLimits.MaxMacros)
        {
            return;
        }
        var item = Item(new Macro((byte)key, MacroTrigger.Once, NewIntervalMs, []));
        Macros.Add(item);
        Selected = item;
        Changed();
    }

    [RelayCommand]
    private void Delete()
    {
        if (Selected is { } item && Macros.Remove(item))
        {
            Selected = Macros.FirstOrDefault();
            Changed();
        }
    }

    [RelayCommand]
    private void AddStep()
    {
        Selected?.AddStep();
    }

    [RelayCommand]
    private void RemoveStep(StepItem step)
    {
        Selected?.RemoveStep(step);
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        // The key map is written with the macros, so both blocks must be there.
        if (!Loaded || Recording || Problem.Length > 0 || profile.Bytes is null)
        {
            return;
        }
        byte[] blob = MacroBlob.Build(Set());
        int? slot = block.Slot;
        written = ResultKind.Ok;
        await block.EditAsync(bytes => blob.CopyTo(bytes)).ConfigureAwait(true);
        // A refused write keeps the draft (Show) and the refusal is in the page's message.
        if (written != ResultKind.Ok)
        {
            return;
        }
        HashSet<int> keys = [.. Macros.Select(m => (int)m.Key)];
        bound = ResultKind.Ok;
        await profile.EditAsync(bytes => MacroSync.BindKeys(new ProfileBlock(bytes), keys)).ConfigureAwait(true);
        await profile.Idle.ConfigureAwait(true);
        if (bound != ResultKind.Ok)
        {
            Note = Texts.NotBound;
            return;
        }
        // A macro key sends the macro only: the tray's key or mouse button on it would come too.
        pc.ChangeProfile(slot, p => p with { Bindings = [.. p.Bindings.Where(b => !keys.Contains(b.PadKey))] });
        dropped.Clear();
        Dirty = false;
        Note = Texts.Saved;
    }

    [RelayCommand]
    private Task DiscardAsync()
    {
        dropped.Clear();
        Dirty = false;
        return block.LoadAsync(block.Slot, force: true);
    }

    // The Buttons page gave the key another kind: its macro leaves the draft, and goes from the pad on Apply.
    internal void Drop(int key)
    {
        dropped.Add((profile.Slot, key));
        DropListed();
    }

    // The Buttons page asks for a key's macro: its existing one, or a new one on that key. Unapplied edits are kept;
    // otherwise the page reads the pad's macros first and then opens it (Show).
    internal void OpenFor(int key)
    {
        wanted = key;
        if (Dirty)
        {
            OpenWanted();
        }
    }

    private void Show()
    {
        MacroSet? set = Read(block.Bytes);
        // Unapplied edits of this slot outlive a refused Apply, a lost pad and a page change; they go with the slot.
        if (Dirty && (block.Slot is null || block.Slot == draftSlot))
        {
            Loaded = set is not null;
            version = set?.Version ?? version;
            OpenWanted();
            return;
        }
        _ = StopRecordingAsync();
        Macros.Clear();
        Dirty = false;
        Note = "";
        draftSlot = block.Slot;
        version = set?.Version ?? MacroSet.FactoryVersion;
        bool faithful = set is not null && MacroSync.Showable(set);
        foreach (Macro macro in faithful ? set!.Macros : [])
        {
            Macros.Add(Item(macro));
        }
        faithful = faithful && MacroSync.Same(set!, Macros.Select(m => m.Macro));
        if (!faithful)
        {
            Macros.Clear();
        }
        Loaded = faithful;
        Selected = Macros.FirstOrDefault();
        Recount();
        Problem = set is not null && !faithful ? Texts.Unreadable : Problem;
        DropListed();
        OpenWanted();
    }

    private void DropListed()
    {
        if (!Loaded)
        {
            return;
        }
        foreach (MacroItem item in Macros.Where(m => dropped.Contains((draftSlot, m.Key))).ToList())
        {
            Macros.Remove(item);
            Changed();
        }
        // Done once: a macro made on that key afterwards stays.
        _ = dropped.RemoveWhere(d => d.Slot == draftSlot);
        if (Selected is not null && !Macros.Contains(Selected))
        {
            Selected = Macros.FirstOrDefault();
        }
    }

    private void OpenWanted()
    {
        if (wanted is not { } key || !Loaded)
        {
            return;
        }
        wanted = null;
        Selected = Macros.FirstOrDefault(m => m.Key == key);
        if (Selected is null && Macros.Count < MacroLimits.MaxMacros)
        {
            var item = Item(new Macro((byte)key, MacroTrigger.Once, NewIntervalMs, []));
            Macros.Add(item);
            Selected = item;
            Changed();
        }
    }

    private static MacroSet? Read(byte[]? bytes)
    {
        return bytes is null ? null : MacroBlob.Parse(bytes);
    }

    private MacroItem Item(Macro macro)
    {
        return new MacroItem(macro, Texts, targets, Changed);
    }

    private void Changed()
    {
        Dirty = true;
        Note = "";
        Recount();
    }

    private void Recount()
    {
        MacroSet set = Set();
        MacroProblem problem = MacroLimits.Find(set);
        Problem = problem == MacroProblem.None ? "" : Texts.Problems[problem];
        CountLine = string.Format(CultureInfo.CurrentCulture, Texts.CountFormat, Macros.Count, set.Macros.Sum(m => m.Actions.Count));
    }

    private MacroSet Set()
    {
        return new MacroSet(version, [.. Macros.Select(m => m.Macro)]);
    }

    private Task<ServerMessage> Watch(InputFeed feed)
    {
        return connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.WatchInput, Value: (int)feed));
    }
}
