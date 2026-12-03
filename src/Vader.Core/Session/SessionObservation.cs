using Vader.Protocol;

namespace Vader.Core.Session;

// The hiding rule as the service last left it. Failed means the attempt made for the previous decision failed and
// nothing is held; Missing means HidHide is not installed.
public enum HidingState
{
    None,
    Held,
    Failed,
    Missing,
}

// What the service saw for one step. NowMs is a monotonic clock (Environment.TickCount64). Status, SetAcked and
// Firmware are the replies that arrived since the previous step: to that decision's commands, or the 0x10 read that
// opened the channel; null or false when nothing answered.
public sealed record SessionObservation(
    long NowMs,
    SteamMode Mode,
    bool SteamRunning,
    bool SpaceStationRunning,
    int PadCount,
    bool XInputPresent,
    bool ChannelOpen,
    PadStatus? Status,
    bool SetAcked,
    ushort? Firmware,
    HidingState Hiding);
