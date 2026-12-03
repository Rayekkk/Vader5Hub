using System.Globalization;
using System.Text;
using Vader.Core;
using Vader.Core.Ipc;

namespace Vader.Agent;

// The tray's words in every UiLanguage (Polish and English here, the others in Texts.Translations.cs).
internal sealed partial record Texts(
    string SteamMode,
    string Profile,
    string ProfileFormat,
    string Auto,
    string Always,
    string Never,
    string OpenSettings,
    string Exit,
    string ServiceOffline,
    string OtherVersion,
    string NoPad,
    string Cable,
    string Dongle,
    string Battery,
    string Charging,
    string SteamHasPad,
    string BatteryLowTitle,
    string BatteryLowText,
    IReadOnlyDictionary<string, string> Attention)
{
    public const string AppName = "Vader5 Hub";
    private const string PadName = "Vader 5 Pro";
    private const string Separator = " · ";
    // The battery level is 0..5; shown as percent, as the window shows it.
    private const int PercentPerLevel = 20;

    private static readonly Texts Polish = new(
        SteamMode: "Tryb Steam",
        Profile: "Profil",
        ProfileFormat: "Profil {0}",
        Auto: "Auto",
        Always: "Zawsze",
        Never: "Nigdy",
        OpenSettings: "Otwórz ustawienia",
        Exit: "Zakończ",
        ServiceOffline: "Usługa nie działa",
        OtherVersion: "Usługa jest w innej wersji",
        NoPad: "Pad niepodłączony",
        Cable: "kabel",
        Dongle: "odbiornik",
        Battery: "bateria",
        Charging: "ładuje się",
        SteamHasPad: "pada trzyma Steam",
        BatteryLowTitle: "Bateria pada: {0} %",
        BatteryLowText: "Podłącz kabel USB, zanim pad się wyłączy.",
        Attention: new Dictionary<string, string>
        {
            [AttentionCode.SpaceStation] = "Space Station zajmuje pada",
            [AttentionCode.MultiplePads] = "Podłączono więcej niż jednego pada",
            [AttentionCode.Relink] = "Połącz pada ponownie",
            [AttentionCode.SteamMissed] = "Steam nie przejął pada",
            [AttentionCode.OldFirmware] = "Za stary firmware pada",
            [AttentionCode.HidingFailed] = "Nie udało się ukryć pada XInput",
            [AttentionCode.HidHideMissing] = "Brak HidHide",
            [AttentionCode.SteamLostPad] = "Wyłącz i włącz pada, żeby Steam go zobaczył",
        });

    private static readonly Texts English = new(
        SteamMode: "Steam mode",
        Profile: "Profile",
        ProfileFormat: "Profile {0}",
        Auto: "Auto",
        Always: "Always",
        Never: "Never",
        OpenSettings: "Open settings",
        Exit: "Exit",
        ServiceOffline: "Service is not running",
        OtherVersion: "Service is a different version",
        NoPad: "Pad not connected",
        Cable: "cable",
        Dongle: "receiver",
        Battery: "battery",
        Charging: "charging",
        SteamHasPad: "Steam has the pad",
        BatteryLowTitle: "Pad battery: {0} %",
        BatteryLowText: "Plug in the USB cable before the pad switches off.",
        Attention: new Dictionary<string, string>
        {
            [AttentionCode.SpaceStation] = "Space Station is holding the pad",
            [AttentionCode.MultiplePads] = "More than one pad is connected",
            [AttentionCode.Relink] = "Reconnect the pad",
            [AttentionCode.SteamMissed] = "Steam did not take the pad",
            [AttentionCode.OldFirmware] = "Pad firmware is too old",
            [AttentionCode.HidingFailed] = "Could not hide the XInput pad",
            [AttentionCode.HidHideMissing] = "HidHide is not installed",
            [AttentionCode.SteamLostPad] = "Switch the pad off and on so Steam sees it",
        });

    public static Texts For(string code)
    {
        return code switch
        {
            "pl" => Polish,
            "de" => German,
            "fr" => French,
            "es" => Spanish,
            "pt" => Portuguese,
            "it" => Italian,
            "ru" => Russian,
            _ => English,
        };
    }

    public string ModeName(SteamMode mode)
    {
        return mode switch
        {
            Core.SteamMode.Always => Always,
            Core.SteamMode.Never => Never,
            _ => Auto,
        };
    }

    public string ProfileName(int slot)
    {
        return string.Format(CultureInfo.CurrentCulture, ProfileFormat, slot + 1);
    }

    public string Tooltip(LinkState link, ProfileNames names)
    {
        var text = new StringBuilder(AppName).Append('\n').Append(StatusLine(link, names));
        if (link.Status is not { } status)
        {
            return text.ToString();
        }
        text.Append('\n').Append(SteamMode).Append(": ").Append(ModeName(status.SteamMode));
        if (status.SteamOwnsPad)
        {
            text.Append(", ").Append(SteamHasPad);
        }
        if (AttentionLine(link) is { } attention)
        {
            text.Append('\n').Append(attention);
        }
        return text.ToString();
    }

    // A code this agent does not know yet is shown as it is.
    public string? AttentionLine(LinkState link)
    {
        return link.Status is { } status && status.Attention != AttentionCode.None ? Attention.GetValueOrDefault(status.Attention, status.Attention) : null;
    }

    // "Vader 5 Pro · receiver · battery 60 % · 2 · FPS", or why there is no pad.
    public string StatusLine(LinkState link, ProfileNames names)
    {
        if (!link.Online)
        {
            return ServiceOffline;
        }
        if (link.Status is not { } status)
        {
            return OtherVersion;
        }
        if (!status.Connected)
        {
            return NoPad;
        }
        var line = new StringBuilder(PadName).Append(Separator).Append(status.Connection == PadConnection.Dongle ? Dongle : Cable);
        if (status.BatteryLevel is { } level)
        {
            line.Append(Separator).Append(Battery).Append(' ').Append((Math.Clamp(level, 0, 5) * PercentPerLevel).ToString(CultureInfo.CurrentCulture)).Append(" %");
        }
        if (status.Charging)
        {
            line.Append(", ").Append(Charging);
        }
        if (status.ActiveSlot is { } slot && slot >= 0 && slot < ProfileNames.Count)
        {
            line.Append(Separator).Append(names.Label(slot));
        }
        return line.ToString();
    }
}
