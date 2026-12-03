using System.Text.Json.Serialization;

namespace Vader.Core.PcSide;

// Source-generated, so the NativeAOT tray needs no reflection.
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    WriteIndented = true)]
[JsonSerializable(typeof(PcSettings))]
[JsonSerializable(typeof(LightPresetList))]
internal sealed partial class PcJsonContext : JsonSerializerContext;
