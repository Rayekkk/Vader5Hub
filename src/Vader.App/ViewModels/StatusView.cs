using System.Globalization;
using Vader.App.Services;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.App.ViewModels;

public enum StatusTone
{
    Good,
    Neutral,
    Problem,
}

public sealed record StatusCheck(string Text, bool Done);

// What the window shows about the bridge, derived only from the service's state.
public sealed record StatusView(
    string Headline,
    string Detail,
    string Pill,
    StatusTone Tone,
    IReadOnlyList<StatusCheck> Checks,
    string? Attention,
    string? ActionText,
    SteamMode? ActionMode)
{
    public static StatusView From(ServiceState state, UiTexts t)
    {
        if (!state.Online)
        {
            return Problem(t.ServiceOffline, t.ServiceOfflineDetail);
        }
        if (state.Status is not { } s)
        {
            return Problem(t.OtherVersion, t.OtherVersionDetail);
        }
        string? attention = t.Attention.GetValueOrDefault(s.Attention);
        if (!s.Connected)
        {
            return new StatusView(t.NoPad, t.NoPadDetail, t.NoPad, StatusTone.Neutral,
                [new(t.CheckConnected, false)], attention, null, null);
        }
        return ForPad(s, t) with { Attention = attention };
    }

    private static StatusView ForPad(BridgeStatus s, UiTexts t)
    {
        StatusCheck[] steamChecks =
        [
            new(t.CheckConnected, true),
            new(t.CheckSteamTook, s.SteamOwnsPad),
            new(t.CheckXboxHidden, s.XInputHidden),
        ];
        if (s.SteamOwnsPad)
        {
            return new StatusView(t.SteamReady, t.SteamReadyDetail, t.SteamHasPad, StatusTone.Good, steamChecks,
                null, t.PlayOutsideSteam, SteamMode.Never);
        }
        // Steam mode is on in the pad when Steam runs (Auto) or always (Always), unless the firmware is too old.
        bool steamWanted = s.SteamMode == SteamMode.Always || (s.SteamMode == SteamMode.Auto && s.SteamRunning);
        if (steamWanted && s.Attention != AttentionCode.OldFirmware)
        {
            return s.SteamRunning
                ? new StatusView(t.SteamWaiting, t.SteamWaitingDetail, t.SteamWaiting, StatusTone.Neutral, steamChecks,
                    null, t.PlayOutsideSteam, SteamMode.Never)
                : new StatusView(t.AlwaysReady, t.AlwaysReadyDetail, t.AlwaysReady, StatusTone.Neutral, steamChecks,
                    null, t.PlayOutsideSteam, SteamMode.Never);
        }
        bool never = s.SteamMode == SteamMode.Never;
        return new StatusView(t.XInputMode, never ? t.XInputDetailNever : t.XInputDetailAuto, t.XInputMode,
            StatusTone.Neutral, [new(t.CheckConnected, true)], null,
            never ? t.BackToSteam : null, never ? SteamMode.Auto : null);
    }

    private static StatusView Problem(string headline, string detail)
    {
        return new StatusView(headline, detail, headline, StatusTone.Problem, [], null, null, null);
    }

    // The 0x01 reply gives the battery as 0–5.
    public static string? Battery(BridgeStatus? s, UiTexts t)
    {
        if (s is not { Connected: true, BatteryLevel: { } level })
        {
            return null;
        }
        return string.Format(CultureInfo.InvariantCulture, t.PercentFormat, Math.Clamp(level, 0, 5) * 20);
    }

    // The rail's line under the pad's name: link, battery, charging.
    public static string PadLine(BridgeStatus? s, UiTexts t)
    {
        return Battery(s, t) is { } battery ? $"{Link(s, t, charging: false)} · {battery}{Charging(s, t)}" : Link(s, t, charging: true);
    }

    // The battery card's line: link and charging, the level being shown above it.
    public static string Link(BridgeStatus? s, UiTexts t, bool charging)
    {
        if (s is not { Connected: true })
        {
            return t.NotConnected;
        }
        string link = s.Connection == PadConnection.Cable ? t.Cable : t.Dongle;
        return charging ? link + Charging(s, t) : link;
    }

    private static string Charging(BridgeStatus? s, UiTexts t)
    {
        return s is { Charging: true } ? $" · {t.Charging}" : "";
    }

    // The 0x01 reply's 71 54 is firmware 7.1.5.4; the receiver reports 00 00 on the cable.
    public static string? Firmware(string? digits)
    {
        return string.IsNullOrEmpty(digits) || digits.All(c => c == '0') ? null : string.Join('.', digits.ToCharArray());
    }
}
