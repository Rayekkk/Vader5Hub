namespace Vader.Core.Ipc;

// What the channel asks of the service; the pad session implements it.
public interface IBridgeControl
{
    BridgeStatus Status { get; }

    // Raised after every change of Status, from any thread.
    event Action<BridgeStatus>? StatusChanged;

    Task<ResultKind> SetSteamModeAsync(SteamMode mode, CancellationToken cancel);

    // Stops Space Station's service and keeps it from starting (false), or lets it start with Windows again (true).
    Task<ResultKind> SetSpaceStationAsync(bool enabled, CancellationToken cancel);

    // Raised for each input snapshot while some client watches, from any thread.
    event Action<InputSnapshot>? InputChanged;

    // Any request other than GetStatus, SetSteamMode, SetSpaceStation and WatchInput, already validated by MessageCodec.
    Task<PadReply> PadRequestAsync(Request request, CancellationToken cancel);

    // Whether any client watches the inputs; the service reads them only then.
    void WatchInput(bool any);
}
