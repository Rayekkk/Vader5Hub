using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Core.PcSide;
using Vader.Protocol;

namespace Vader.App.ViewModels;

// The Profiles page's profile file section: the active slot saved to a .vaderprofile file, and a file or the pad's
// factory state written to the active slot after the user saw what it holds. The service
// writes only the active slot.
public sealed partial class ProfileFileViewModel : ObservableObject
{
    private readonly SlotBlocks slotBlocks;
    private readonly Editors editors;
    private readonly IProfileFiles files;
    private readonly IReadOnlyList<SlotItem> slots;
    private readonly ProfileTexts all;
    private readonly Func<DateTime> now;
    private ProfileFile? chosen;
    private int? chosenSlot;
    private string done = "";
    private int? active;
    private string? firmware;

    public ProfileFileViewModel(IBridgeConnection connection, Editors editors, IProfileFiles files, IReadOnlyList<SlotItem> slots, ProfileTexts texts, Func<DateTime> now)
    {
        slotBlocks = new SlotBlocks(connection, editors, now);
        this.editors = editors;
        this.files = files;
        this.slots = slots;
        this.now = now;
        all = texts;
    }

    public ProfileFileTexts Texts => all.File;

    // After a file went to the slot: its name and backups changed.
    public event Action<int>? Loaded;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(OpenCommand), nameof(ResetCommand))]
    public partial bool Busy { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    [ObservableProperty]
    public partial bool Confirming { get; set; }

    [ObservableProperty]
    public partial string Question { get; set; } = "";

    [ObservableProperty]
    public partial string Source { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<string> Contents { get; set; } = [];

    [ObservableProperty]
    public partial string BackupNote { get; set; } = "";

    [ObservableProperty]
    public partial string ApplyText { get; set; } = "";

    internal void OnState(ServiceState state)
    {
        BridgeStatus? s = state.Status;
        active = s is { Connected: true, ActiveSlot: { } a } && a >= 0 && a < slots.Count ? a : null;
        firmware = s?.PadFirmware;
        if (active != chosenSlot)
        {
            Cancel();
        }
        SaveCommand.NotifyCanExecuteChanged();
        OpenCommand.NotifyCanExecuteChanged();
        ResetCommand.NotifyCanExecuteChanged();
    }

    private bool CanUse() => active is not null && !Busy;

    [RelayCommand(CanExecute = nameof(CanUse))]
    private async Task SaveAsync()
    {
        Cancel();
        Message = "";
        if (active is not { } slot)
        {
            return;
        }
        Busy = true;
        try
        {
            (ResultKind result, byte[][] blocks) = await slotBlocks.ReadAllAsync(slot).ConfigureAwait(true);
            if (result != ResultKind.Ok)
            {
                Message = all.Refusal(result);
                return;
            }
            string name = slots[slot].Title;
            var file = new ProfileFile(ProfileFile.CurrentFormat, now(), firmware, name, blocks[0], blocks[1], blocks[2], editors.Pc.Profile(slot));
            string? path = files.Save(FileName(name), file.ToJson(), Texts.Filter);
            Message = path is null ? "" : Format(Texts.SavedFormat, Path.GetFileName(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = Format(Texts.SaveFailedFormat, ex.Message);
        }
        finally
        {
            Busy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanUse))]
    private async Task OpenAsync()
    {
        Cancel();
        Message = "";
        if (active is not { } slot || Pick() is not { } picked)
        {
            return;
        }
        if (picked.Content is null || ProfileFile.Parse(picked.Content) is not { } file)
        {
            Message = Texts.Unreadable;
            return;
        }
        Busy = true;
        try
        {
            (ResultKind result, byte[][] blocks) = await slotBlocks.ReadAllAsync(slot).ConfigureAwait(true);
            ProfileFileProblem problem = result == ResultKind.Ok ? file.Check(firmware, blocks[0], blocks[1], blocks[2]) : ProfileFileProblem.None;
            Message = result != ResultKind.Ok ? all.Refusal(result) : Problem(problem, file);
            if (Message.Length == 0)
            {
                string source = Format(Texts.SourceFormat, picked.Name, file.Saved) + (file.Firmware is null ? "" : Format(Texts.FirmwareFormat, file.Firmware));
                Show(file, slot, Format(Texts.QuestionFormat, file.Name, slots[slot].Label), source, Format(Texts.ApplyFormat, slot + 1));
                done = Format(Texts.LoadedFormat, file.Name, slots[slot].Label);
            }
        }
        finally
        {
            Busy = false;
        }
    }

    // Nothing is read: the factory blocks are known, and the write reads the slot for its data version.
    [RelayCommand(CanExecute = nameof(CanUse))]
    private void Reset()
    {
        Cancel();
        Message = "";
        if (active is not { } slot)
        {
            return;
        }
        byte[] profile = FactoryBlocks.Profile(slot);
        var file = new ProfileFile(ProfileFile.CurrentFormat, now(), firmware, ProfileTitle.Read(profile), profile, FactoryBlocks.Lights(), FactoryBlocks.Macros(), PcProfile.Empty);
        Show(file, slot, Format(Texts.ResetQuestionFormat, slot + 1), Texts.ResetSource, Format(Texts.ResetApplyFormat, slot + 1));
        done = Format(Texts.ResetDoneFormat, slot + 1);
    }

    [RelayCommand]
    private void Cancel()
    {
        chosen = null;
        chosenSlot = null;
        Confirming = false;
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        if (chosen is not { } file || chosenSlot is not { } slot)
        {
            return;
        }
        Cancel();
        if (active != slot)
        {
            Message = all.Refusal(ResultKind.NotActive);
            return;
        }
        Busy = true;
        ResultKind result = await slotBlocks.WriteAllAsync(slot, file).ConfigureAwait(true);
        if (result == ResultKind.Ok)
        {
            editors.Pc.ChangeProfile(slot, _ => file.Pc);
        }
        // What the pad holds now, whether or not every block went.
        await slotBlocks.ReloadAsync(slot).ConfigureAwait(true);
        Busy = false;
        Message = result == ResultKind.Ok ? done : all.Refusal(result);
        Loaded?.Invoke(slot);
    }

    private (string Name, byte[]? Content)? Pick()
    {
        try
        {
            return files.Open(Texts.Filter);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Message = Format(Texts.OpenFailedFormat, ex.Message);
            return null;
        }
    }

    private void Show(ProfileFile file, int slot, string question, string source, string apply)
    {
        chosen = file;
        chosenSlot = slot;
        Question = question;
        Source = source;
        Contents = ProfileFileLines.For(file, Texts, ButtonTexts.Name, Target);
        BackupNote = Format(Texts.BackupFormat, slot + 1, all.BackupsHeader);
        ApplyText = apply;
        Confirming = true;
    }

    private string Target(PcBinding binding)
    {
        return binding.Target == PcTarget.Key ? KeyNames.Of(binding.Code) : editors.Texts.Buttons.MouseButtons.ElementAtOrDefault(binding.Code) ?? "";
    }

    private string Problem(ProfileFileProblem problem, ProfileFile file)
    {
        return problem switch
        {
            ProfileFileProblem.OtherFirmware => Format(Texts.OtherFirmwareFormat, file.Firmware, firmware),
            ProfileFileProblem.OtherLayout => Texts.OtherLayout,
            ProfileFileProblem.BadMacros => Texts.BadMacros,
            _ => "",
        };
    }

    private static string FileName(string name)
    {
        string clean = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim();
        return (clean.Length == 0 ? "profile" : clean) + ProfileFile.Extension;
    }

    private string Format(string format, params object?[] values)
    {
        return string.Format(all.Culture, format, values);
    }
}
