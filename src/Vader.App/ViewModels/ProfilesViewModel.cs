using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Profiles page: the four slots (switch, rename the active one) and the service's backups (restore).
// The service writes only the active slot, so renaming and restoring need it active.
public sealed partial class ProfilesViewModel : ObservableObject
{
    private readonly IBridgeConnection connection;
    private readonly UiTexts all;
    private readonly Func<DateTime> now;

    public ProfilesViewModel(IBridgeConnection connection, UiTexts texts, ObservableCollection<SlotItem> slots, Func<DateTime> now, ProfileFileViewModel file)
    {
        this.connection = connection;
        this.now = now;
        all = texts;
        Slots = slots;
        File = file;
        File.Loaded += slot => _ = AfterFileAsync(Slots[slot]);
    }

    public ProfileFileViewModel File { get; }

    public ProfileTexts Texts => all.Profiles;

    public ObservableCollection<SlotItem> Slots { get; }

    public ObservableCollection<BackupItem> Backups { get; } = [];

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Ready))]
    public partial bool PadConnected { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Ready))]
    public partial bool Busy { get; set; }

    // The rows take clicks only with a pad and no change under way.
    public bool Ready => PadConnected && !Busy;

    [ObservableProperty]
    public partial bool HasBackups { get; set; }

    internal void OnState(ServiceState state)
    {
        File.OnState(state);
        PadConnected = state.Status is { Connected: true };
        if (!PadConnected)
        {
            foreach (SlotItem slot in Slots)
            {
                slot.Renaming = false;
            }
        }
    }

    internal Task ShowAsync()
    {
        Message = "";
        return LoadBackupsAsync();
    }

    [RelayCommand]
    private static void MakeActive(SlotItem slot)
    {
        slot.IsActive = true;
    }

    [RelayCommand]
    private void StartRename(SlotItem slot)
    {
        foreach (SlotItem other in Slots)
        {
            other.Renaming = false;
        }
        slot.Draft = slot.Title;
        slot.Renaming = true;
    }

    [RelayCommand]
    private static void CancelRename(SlotItem slot)
    {
        slot.Renaming = false;
    }

    [RelayCommand]
    private async Task SaveRenameAsync(SlotItem slot)
    {
        string name = slot.Draft.Trim();
        if (name.Length == 0)
        {
            return;
        }
        Busy = true;
        ResultKind result = await WriteTitleAsync(slot.Index, name).ConfigureAwait(true);
        // A stale cache is read again by the next attempt.
        if (result == ResultKind.Stale)
        {
            result = await WriteTitleAsync(slot.Index, name).ConfigureAwait(true);
        }
        Busy = false;
        if (result != ResultKind.Ok)
        {
            Message = Texts.Refusal(result);
            return;
        }
        slot.Title = SlotItem.Shown(name, slot.Index, all);
        slot.Renaming = false;
        Message = Texts.Renamed;
        await LoadBackupsAsync().ConfigureAwait(true);
    }

    [RelayCommand]
    private void AskRestore(BackupItem item)
    {
        foreach (BackupItem other in Backups)
        {
            other.Confirming = false;
        }
        item.Confirming = true;
    }

    [RelayCommand]
    private async Task RestoreAsync(BackupItem item)
    {
        item.Confirming = false;
        Busy = true;
        ResultKind result = ResultKind.Ok;
        foreach (BlockKind kind in item.Blocks)
        {
            var request = new Request(IpcProtocol.Version, 0, RequestKind.RestoreBackup, Slot: item.Slot, Block: kind, Stamp: item.Stamp);
            result = (await connection.SendAsync(request).ConfigureAwait(true)).Result;
            if (result != ResultKind.Ok)
            {
                break;
            }
        }
        Busy = false;
        Message = result == ResultKind.Ok ? string.Format(CultureInfo.InvariantCulture, Texts.RestoredFormat, item.When) : Texts.Refusal(result);
        if (result == ResultKind.Ok && item.Blocks.Contains(BlockKind.Profile))
        {
            await ReadTitleAsync(Slots[item.Slot]).ConfigureAwait(true);
        }
        await LoadBackupsAsync().ConfigureAwait(true);
    }

    private async Task<ResultKind> WriteTitleAsync(int slot, string name)
    {
        ServerMessage read = await connection.SendAsync(ReadProfile(slot)).ConfigureAwait(true);
        if (read.Result != ResultKind.Ok || read.Data?.Bytes is not { Length: >= ProfileTitle.Index + 2 * ProfileTitle.MaxChars } current)
        {
            return read.Result == ResultKind.Ok ? ResultKind.NoReply : read.Result;
        }
        byte[] desired = [.. current];
        ProfileTitle.Write(desired, name);
        string stamp = now().ToString(BlockBackups.TimeFormat, CultureInfo.InvariantCulture);
        var write = new Request(IpcProtocol.Version, 0, RequestKind.WriteBlock, Slot: slot, Block: BlockKind.Profile, Data: desired, Stamp: stamp);
        return (await connection.SendAsync(write).ConfigureAwait(true)).Result;
    }

    private async Task AfterFileAsync(SlotItem slot)
    {
        await ReadTitleAsync(slot).ConfigureAwait(true);
        await LoadBackupsAsync().ConfigureAwait(true);
    }

    private async Task ReadTitleAsync(SlotItem slot)
    {
        ServerMessage read = await connection.SendAsync(ReadProfile(slot.Index)).ConfigureAwait(true);
        if (read.Result == ResultKind.Ok && read.Data?.Bytes is { Length: >= ProfileTitle.Index + 2 * ProfileTitle.MaxChars } bytes)
        {
            slot.Title = SlotItem.Shown(ProfileTitle.Read(bytes), slot.Index, all);
        }
    }

    private async Task LoadBackupsAsync()
    {
        ServerMessage reply = await connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.ListBackups)).ConfigureAwait(true);
        if (reply.Result != ResultKind.Ok || reply.Data?.Backups is not { } found)
        {
            return;
        }
        DateTime today = now();
        Backups.Clear();
        foreach (BackupItem item in found.SelectMany(b => BackupItem.From(b, Slots, today, Texts)))
        {
            Backups.Add(item);
        }
        HasBackups = Backups.Count > 0;
        foreach (SlotItem slot in Slots)
        {
            BackupItem? newest = Backups.FirstOrDefault(b => b.Slot == slot.Index);
            slot.Note = newest is null ? Texts.NoBackup : string.Format(CultureInfo.InvariantCulture, Texts.LastBackupFormat, Lower(newest.When));
        }
    }

    // "Dziś, 10:41" inside a sentence.
    private string Lower(string text)
    {
        return text.Length == 0 ? text : char.ToLower(text[0], Texts.Culture) + text[1..];
    }

    private static Request ReadProfile(int slot)
    {
        return new Request(IpcProtocol.Version, 0, RequestKind.ReadBlock, Slot: slot, Block: BlockKind.Profile);
    }
}
