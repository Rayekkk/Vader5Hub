using Vader.Protocol;

namespace Vader.Core.Ipc;

public enum RequestKind
{
    GetStatus,
    SetSteamMode,
    // Pad requests, served one at a time by the session loop (PadData in the reply).
    ReadSlots,
    ReadBlock,
    WriteBlock,
    SwitchSlot,
    ReadHardware,
    ChangeHardware,
    ListBackups,
    RestoreBackup,
    // Value is an InputFeed: what Input pushes this client gets.
    WatchInput,
    // Value 0 stops Space Station's service and keeps it from starting with Windows; 1 lets it start again.
    SetSpaceStation,
    // The tray's Exit: the whole program ends, the service with it.
    Shutdown,
    // The charging dock: read its settings again, set one option (DockOption, Value 0 or 1), store an animation (Data,
    // as DockBlob). Served one at a time beside the pad session.
    ReadDock,
    SetDockOption,
    UploadDock,
    // Value 1 leaves the dock to another program that drives its lights (e.g. SignalRGB): the service closes it and
    // sends it nothing. 0 takes it back. Kept across restarts.
    ReleaseDock,
}

// Every reply says how the request went. UnsupportedVersion and BadRequest are about the channel.
public enum ResultKind
{
    Ok,
    Stale,
    Busy,
    UnsupportedFirmware,
    Mismatch,
    NoReply,
    UnsupportedVersion,
    BadRequest,
    // No pad session: no pad, its channel not open yet, or the pad left to Space Station.
    NoPad,
    // The slot is not the active one; only the active slot's lights are read and only the
    // active slot is written.
    NotActive,
    // The block was not backed up, so it was not written.
    BackupFailed,
    // Windows refused the change (e.g. a service that would not stop).
    Failed,
    // No charging dock is connected, or Space Station or another program has it.
    NoDock,
}

// How Windows starts Space Station's service ("Flydigi Space Station Service"); Missing when it is not installed.
public enum SpaceStationStart
{
    Missing,
    Automatic,
    Manual,
    Disabled,
}

// WatchInput's Value. Full sends every report whose inputs changed, at the pad's rate (~500 a second).
public enum InputFeed
{
    Off = 0,
    Paced = 1,
    Full = 2,
}

public enum MessageKind
{
    Response,
    Status,
    // The pad's inputs, only to clients that asked with WatchInput.
    Input,
}

public enum PadConnection
{
    None,
    Cable,
    Dongle,
}

// Client to service. Id is chosen by the client and echoed in the response. Stamp names the backup of a write
// (BlockBackups.TimeFormat), so the blocks of one change form one backup; RestoreBackup takes the backup's stamp.
public sealed record Request(
    int Version,
    int Id,
    RequestKind Kind,
    SteamMode? Mode = null,
    int? Slot = null,
    BlockKind? Block = null,
    byte[]? Data = null,
    string? Stamp = null,
    HardwareSetting? Setting = null,
    int? Value = null,
    Vader.Protocol.Dock.DockOption? DockOption = null);

// Service to client: a response (Id of the request) or a pushed status (Id 0). Status is null only when the
// request could not be read; Data answers a pad request.
public sealed record ServerMessage(int Version, MessageKind Kind, int Id, ResultKind Result, BridgeStatus? Status, PadData? Data = null, InputSnapshot? Input = null)
{
    public static ServerMessage PushInput(InputSnapshot input)
    {
        return new ServerMessage(IpcProtocol.Version, MessageKind.Input, 0, ResultKind.Ok, null, Input: input);
    }

    public static ServerMessage Push(BridgeStatus status)
    {
        return new ServerMessage(IpcProtocol.Version, MessageKind.Status, 0, ResultKind.Ok, status);
    }

    public static ServerMessage Reply(int id, ResultKind result, BridgeStatus? status, PadData? data = null)
    {
        return new ServerMessage(IpcProtocol.Version, MessageKind.Response, id, result, status, data);
    }
}

// Read only Version and Id, so a message from another version can still be answered.
internal sealed record MessageHeader(int Version, int Id);

// Battery level 0–5 and the charging bit come from the 0x01 info reply.
public sealed record BridgeStatus(
    bool Connected,
    PadConnection Connection,
    int? BatteryLevel,
    bool Charging,
    string? PadFirmware,
    string? ReceiverFirmware,
    SteamMode SteamMode,
    bool SteamRunning,
    bool SteamOwnsPad,
    bool XInputHidden,
    string Attention,
    int ProtocolVersion,
    int? ActiveSlot = null,
    SpaceStationStart SpaceStation = SpaceStationStart.Missing,
    int? DeviceId = null,
    DockState? Dock = null)
{
    public static BridgeStatus NoPad(SteamMode mode)
    {
        return new BridgeStatus(false, PadConnection.None, null, false, null, null, mode, false, false, false,
            AttentionCode.None, IpcProtocol.Version);
    }
}

// What the user should act on, as stable strings so a client can show a text for codes it knows.
public static class AttentionCode
{
    public const string None = "none";
    public const string SpaceStation = "space-station";
    public const string MultiplePads = "multiple-pads";
    public const string Relink = "relink";
    public const string SteamMissed = "steam-missed";
    public const string OldFirmware = "old-firmware";
    public const string HidingFailed = "hiding-failed";
    public const string HidHideMissing = "hidhide-missing";
    public const string SteamLostPad = "steam-lost-pad";
}
