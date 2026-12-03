using Vader.Core;
using Vader.Core.Blocks;
using Vader.Core.Ipc;
using Vader.Protocol;
using PadConnection = Vader.Core.Ipc.PadConnection;

namespace Vader.App.Services;

// A service that is not there: fixed states for the off-screen renders of the live window.
internal sealed class SampleConnection(ServiceState state) : IBridgeConnection
{
    private static readonly string[] SampleTitles = ["", "FPS", "Racing", ""];

    public event Action<ServiceState>? StateChanged
    {
        add { }
        remove { }
    }

    public event Action<InputSnapshot>? InputReceived
    {
        add { }
        remove { }
    }

    public ServiceState State { get; } = state;

    internal static readonly (string Name, ServiceState State)[] All =
    [
        ("steam", Online(Pad(PadConnection.Dongle, 4, steamOwns: true) with { SteamRunning = true, XInputHidden = true })),
        ("xinput", Online(Pad(PadConnection.Cable, 3, steamOwns: false) with { Charging = true, ReceiverFirmware = "0000" })),
        ("steam-lost", Online(Pad(PadConnection.Dongle, 2, steamOwns: false) with { SteamRunning = true, XInputHidden = true, Attention = AttentionCode.SteamLostPad })),
        ("never", Online(Pad(PadConnection.Dongle, 5, steamOwns: false) with { SteamRunning = true, SteamMode = SteamMode.Never })),
        ("battery-low", Online(Pad(PadConnection.Dongle, 1, steamOwns: false))),
        ("space-station", Online(BridgeStatus.NoPad(SteamMode.Auto) with { Attention = AttentionCode.SpaceStation, SpaceStation = SpaceStationStart.Automatic })),
        ("no-pad", Online(BridgeStatus.NoPad(SteamMode.Auto))),
        ("offline", ServiceState.Offline),
    ];

    // A real pad as Space Station's log shows it.
    internal static readonly HardwareSettings SampleHardware = new(0xFB, 0x72, 0x01, 0x00, 15, 0, 2, 17);

    // A, M1 and RT held, the left stick up, the right one to the side.
    internal static readonly InputSnapshot SampleInput = new(
        new InputReport(0, 23000, 16000, -10000, PadButtons.A | PadButtons.M1 | PadButtons.RT, 0, 204,
            new Vector3(203, -10, 18), new Vector3(41, -82, 4096), 0, 0, true), 487);

    public Task<ServerMessage> SendAsync(Request request)
    {
        PadData? data = request switch
        {
            { Kind: RequestKind.ReadBlock, Block: BlockKind.Profile, Slot: { } slot } => new PadData(SampleBlocks.Profile(slot, SampleTitles[slot])),
            { Kind: RequestKind.ReadBlock, Block: BlockKind.Lights, Slot: { } slot } => new PadData(SampleBlocks.Lights(off: slot == 3)),
            { Kind: RequestKind.ReadBlock, Block: BlockKind.Macros } => new PadData(SampleBlocks.Macros()),
            { Kind: RequestKind.ListBackups } => new PadData(Backups: SampleBackups()),
            { Kind: RequestKind.ReadHardware } => new PadData(Hardware: SampleHardware),
            _ => null,
        };
        return Task.FromResult(ServerMessage.Reply(request.Id, ResultKind.Ok, State.Status, data));
    }

    private static Backup[] SampleBackups()
    {
        DateTime today = DateTime.Today;
        return
        [
            new(today.AddHours(10).AddMinutes(41), [new BackupSlot(1, "p", null, null)]),
            new(today.AddHours(9).AddMinutes(5), [new BackupSlot(1, "p", "l", null)]),
            new(today.AddDays(-3).AddHours(18).AddMinutes(12), [new BackupSlot(2, "p", null, null)]),
        ];
    }

    private static ServiceState Online(BridgeStatus status)
    {
        return new ServiceState(true, status);
    }

    private static BridgeStatus Pad(PadConnection connection, int battery, bool steamOwns)
    {
        return new BridgeStatus(true, connection, battery, false, "7154", "0467", SteamMode.Auto, false, steamOwns, false,
            AttentionCode.None, IpcProtocol.Version, ActiveSlot: 1, SpaceStation: SpaceStationStart.Disabled);
    }
}
