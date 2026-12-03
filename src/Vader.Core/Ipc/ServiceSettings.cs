using System.Text.Json;

namespace Vader.Core.Ipc;

// What the service keeps across restarts (settings.json). Any file it cannot read gives the defaults.
public sealed record ServiceSettings(SteamMode SteamMode = SteamMode.Auto)
{
    public static ServiceSettings Parse(byte[] json)
    {
        try
        {
            ServiceSettings? settings = JsonSerializer.Deserialize(json, IpcJsonContext.Default.ServiceSettings);
            if (settings is null || !Enum.IsDefined(settings.SteamMode))
            {
                return new ServiceSettings();
            }
            return settings;
        }
        catch (JsonException)
        {
            return new ServiceSettings();
        }
    }

    public byte[] ToJson()
    {
        return JsonSerializer.SerializeToUtf8Bytes(this, IpcJsonContext.Default.ServiceSettings);
    }
}
