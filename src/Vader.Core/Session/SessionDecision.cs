namespace Vader.Core.Session;

public enum SessionPhase
{
    // No Vader 5 Pro present.
    NoPad,
    // Space Station runs or more than one pad is present; the attention code says which.
    Blocked,
    // The pad is present and its command channel does not answer yet.
    Connecting,
    // Third-party control is off: the pad is a plain XInput pad.
    XInput,
    // Third-party control is on and Steam is not running.
    Ready,
    // Third-party control is on, Steam runs and has not taken the pad yet.
    WaitingForSteam,
    // Steam holds the pad (0x10 owner "SDL").
    Steam,
}

// What the service does after a step. Commands go out in this order: 0x01 (QueryInfo), 0x11 third-party on or off
// (SetThirdParty), 0x10 (QueryStatus); then the service steps again at once with their replies.
// Hide true: hold a rule covering the pad's XInput instances, taking it or extending it to new ones; false: release it.
// Close: end the command channel's session.
public sealed record SessionDecision(
    bool QueryInfo,
    bool? SetThirdParty,
    bool QueryStatus,
    bool Hide,
    bool Close,
    SessionPhase Phase,
    string Attention);
