using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vader.Core;

public sealed record FirmwareChip(string Version, IReadOnlyList<string> Notes);

// What the server offers for the pad (main chip) and the 2.4 GHz receiver (dongle chip); null where it names none.
public sealed record FirmwareAnswer(FirmwareChip? Pad, FirmwareChip? Receiver);

// Space Station's firmware update check, asked the same way. Only the model and the firmware versions go
// out. The update itself stays with Space Station.
public static class FirmwareCheck
{
    public const string Url = "https://api.flydigi.com/pc/Update/firmware";
    public const string DeviceCode = "f5";
    // A real answer is a few kilobytes.
    public const int MaxAnswerBytes = 1 << 20;

    // PadInfo.FirmwareText ("7154") as Space Station writes it, one nibble per part: "7.1.5.4".
    public static string Dotted(string hex)
    {
        return string.Join('.', hex.Select(c => int.Parse(c.ToString(), NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
    }

    // All zeros is no chip (the receiver on the cable); Space Station leaves it out.
    public static string? Known(string? hex)
    {
        return hex is not null && hex.Any(c => c != '0') ? hex : null;
    }

    // appVersion is the installed Space Station's, since it is the program that would do the update.
    public static byte[] Request(int deviceId, string? appVersion, string? pad, string? receiver)
    {
        var body = new JsonObject { ["device_code"] = DeviceCode, ["device_id"] = deviceId };
        if (appVersion is not null)
        {
            body["app_version"] = appVersion;
        }
        if (pad is not null)
        {
            body["main_chip"] = Dotted(pad);
        }
        if (Known(receiver) is { } dongle)
        {
            body["dongle_chip"] = Dotted(dongle);
        }
        return Encoding.UTF8.GetBytes(body.ToJsonString());
    }

    // Null when the answer is not one Space Station would accept.
    public static FirmwareAnswer? Parse(byte[] json)
    {
        try
        {
            JsonNode? root = JsonNode.Parse(json);
            if (Code(root?["code"]) is not (0 or 200) || root?["data"]?["chip_list"] is not JsonObject chips)
            {
                return null;
            }
            return new FirmwareAnswer(Chip(chips["main_chip"]), Chip(chips["dongle_chip"]));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    // Space Station calls any version other than the installed one an update.
    public static bool Differs(FirmwareChip? offered, string? installed)
    {
        return offered is not null && installed is not null && offered.Version != Dotted(installed);
    }

    // Full editing is for 7.1.4.1 up to 7.2; a 7.2 or other main chip is the 5.0 line or later.
    public static bool OtherLine(string version)
    {
        return !version.StartsWith("7.1.", StringComparison.Ordinal);
    }

    private static int? Code(JsonNode? node)
    {
        if (node is null)
        {
            return 0;
        }
        if (node is JsonValue value && value.TryGetValue(out int number))
        {
            return number;
        }
        return int.TryParse(node.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;
    }

    private static FirmwareChip? Chip(JsonNode? node)
    {
        string? version = node?["version"] is JsonValue v && v.TryGetValue(out string? text) ? text : null;
        if (string.IsNullOrWhiteSpace(version))
        {
            return null;
        }
        string info = node?["info"] is JsonValue i && i.TryGetValue(out string? notes) ? notes : "";
        return new FirmwareChip(version.Trim(), info.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
