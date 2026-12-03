using System.Globalization;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vader.App.Services;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.App.ViewModels;

public enum FirmwareResult
{
    None,
    UpToDate,
    Update,
    OtherLine,
    Failed,
}

// The Settings page's firmware section: asks Flydigi's server only when the user clicks, and
// leaves the update to Space Station, which gets the pad while it runs (SessionRunner leaves it to Space Station).
public sealed partial class FirmwareViewModel : ObservableObject
{
    private readonly IBridgeConnection connection;
    private readonly IFirmwareServer server;
    private readonly ISpaceStationApp spaceStation;
    private readonly CultureInfo culture;
    private readonly Func<DateTime> now;
    private BridgeStatus? status;

    public FirmwareViewModel(IBridgeConnection connection, IFirmwareServer server, ISpaceStationApp spaceStation, SupportTexts texts, CultureInfo culture, Func<DateTime> now)
    {
        this.connection = connection;
        this.server = server;
        this.spaceStation = spaceStation;
        this.culture = culture;
        this.now = now;
        Texts = texts;
        Installed = texts.NoPad;
    }

    public SupportTexts Texts { get; }

    [ObservableProperty]
    public partial string Installed { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckCommand))]
    public partial bool Checking { get; set; }

    [ObservableProperty]
    public partial FirmwareResult Result { get; set; }

    // The up-to-date or failure line, or the card's title.
    [ObservableProperty]
    public partial string Title { get; set; } = "";

    [ObservableProperty]
    public partial string Subtitle { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotes))]
    public partial IReadOnlyList<string> Notes { get; set; } = [];

    public bool HasNotes => Notes.Count > 0;

    [ObservableProperty]
    public partial string StayText { get; set; } = "";

    [ObservableProperty]
    public partial string Message { get; set; } = "";

    internal void OnState(ServiceState state)
    {
        BridgeStatus? next = state.Status is { Connected: true } s ? s : null;
        bool samePad = next?.PadFirmware == status?.PadFirmware && next?.ReceiverFirmware == status?.ReceiverFirmware;
        status = next;
        Installed = next?.PadFirmware is { } pad
            ? string.Format(culture, Texts.InstalledFormat, FirmwareCheck.Dotted(pad)) + (FirmwareCheck.Known(next.ReceiverFirmware) is { } r ? string.Format(culture, Texts.ReceiverFormat, FirmwareCheck.Dotted(r)) : "")
            : Texts.NoPad;
        if (!samePad)
        {
            Result = FirmwareResult.None;
        }
        CheckCommand.NotifyCanExecuteChanged();
    }

    private bool CanCheck() => !Checking && status?.PadFirmware is not null;

    [RelayCommand(CanExecute = nameof(CanCheck))]
    private async Task CheckAsync()
    {
        if (status is not { PadFirmware: { } pad } s)
        {
            return;
        }
        Checking = true;
        Message = "";
        byte[] request = FirmwareCheck.Request(s.DeviceId ?? Protocol.PadInfo.Vader5ProDeviceId, spaceStation.Version, pad, s.ReceiverFirmware);
        try
        {
            byte[] reply = await server.AskAsync(request, CancellationToken.None).ConfigureAwait(true);
            Show(FirmwareCheck.Parse(reply), pad, FirmwareCheck.Known(s.ReceiverFirmware));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            Fail(Texts.Offline);
        }
        finally
        {
            Checking = false;
        }
    }

    [RelayCommand]
    private void Dismiss()
    {
        Result = FirmwareResult.None;
    }

    [RelayCommand]
    private async Task OpenSpaceStationAsync()
    {
        if (spaceStation.Version is null)
        {
            Message = Texts.NoSpaceStation;
            return;
        }
        // Its service may be off (Settings › Program); Space Station's window does not update without it.
        _ = await connection.SendAsync(new Request(IpcProtocol.Version, 0, RequestKind.SetSpaceStation, Value: 1)).ConfigureAwait(true);
        Message = spaceStation.Launch() ? Texts.Opened : Texts.NoSpaceStation;
        Result = FirmwareResult.None;
    }

    private void Show(FirmwareAnswer? answer, string pad, string? receiver)
    {
        if (answer is null)
        {
            Fail(Texts.Unclear);
            return;
        }
        bool padNew = FirmwareCheck.Differs(answer.Pad, pad);
        bool receiverNew = FirmwareCheck.Differs(answer.Receiver, receiver);
        if (!padNew && !receiverNew)
        {
            Result = FirmwareResult.UpToDate;
            Title = string.Format(culture, receiver is null ? Texts.PadOnlyUpToDateFormat : Texts.UpToDateFormat, now());
            return;
        }
        string have = FirmwareCheck.Dotted(padNew ? pad : receiver!);
        StayText = string.Format(culture, Texts.StayFormat, FirmwareCheck.Dotted(pad));
        if (padNew && FirmwareCheck.OtherLine(answer.Pad!.Version))
        {
            Result = FirmwareResult.OtherLine;
            Title = string.Format(culture, Texts.OtherLineFormat, answer.Pad.Version);
            return;
        }
        FirmwareChip offer = padNew ? answer.Pad! : answer.Receiver!;
        Title = string.Format(culture, padNew ? Texts.PadUpdateFormat : Texts.ReceiverUpdateFormat, offer.Version);
        Subtitle = string.Format(culture, Texts.HaveFormat, have)
            + (padNew && !receiverNew && receiver is not null ? string.Format(culture, Texts.ReceiverCurrentFormat, FirmwareCheck.Dotted(receiver)) : "");
        Notes = padNew && receiverNew ? [.. offer.Notes, string.Format(culture, Texts.ReceiverUpdateFormat, answer.Receiver!.Version)] : offer.Notes;
        Result = FirmwareResult.Update;
    }

    private void Fail(string text)
    {
        Title = text;
        Result = FirmwareResult.Failed;
    }
}
