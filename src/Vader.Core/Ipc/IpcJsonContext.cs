using System.Text.Json.Serialization;

namespace Vader.Core.Ipc;

// Source-generated, so NativeAOT needs no reflection.
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Request))]
[JsonSerializable(typeof(ServerMessage))]
[JsonSerializable(typeof(MessageHeader))]
[JsonSerializable(typeof(ServiceSettings))]
internal sealed partial class IpcJsonContext : JsonSerializerContext;
