using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Vader.Core.Blocks;
using Vader.Protocol;

namespace Vader.Core.Ipc;

// The outcome of reading a request: the request, or the reply that explains why it was refused.
public readonly record struct DecodedRequest(Request? Request, int Id, ResultKind Failure);

// JSON in UTF-8 for one frame. Decoding never throws: the service sits on a trust boundary and a newer or older
// peer must get an answer, not a dropped connection.
public static class MessageCodec
{
    public static byte[] Encode(Request request)
    {
        return JsonSerializer.SerializeToUtf8Bytes(request, IpcJsonContext.Default.Request);
    }

    public static byte[] Encode(ServerMessage message)
    {
        return JsonSerializer.SerializeToUtf8Bytes(message, IpcJsonContext.Default.ServerMessage);
    }

    public static DecodedRequest DecodeRequest(byte[] frame)
    {
        MessageHeader? header = TryDecode(frame, IpcJsonContext.Default.MessageHeader);
        if (header is null)
        {
            return new DecodedRequest(null, 0, ResultKind.BadRequest);
        }
        if (header.Version != IpcProtocol.Version)
        {
            return new DecodedRequest(null, header.Id, ResultKind.UnsupportedVersion);
        }
        Request? request = TryDecode(frame, IpcJsonContext.Default.Request);
        if (request is null || !IsValid(request))
        {
            return new DecodedRequest(null, header.Id, ResultKind.BadRequest);
        }
        return new DecodedRequest(request, request.Id, ResultKind.Ok);
    }

    // A message from another protocol version comes back as UnsupportedVersion with its Id and no status;
    // null only when the frame is not a message at all.
    public static ServerMessage? DecodeServerMessage(byte[] frame)
    {
        MessageHeader? header = TryDecode(frame, IpcJsonContext.Default.MessageHeader);
        if (header is null)
        {
            return null;
        }
        if (header.Version != IpcProtocol.Version)
        {
            return new ServerMessage(header.Version, MessageKind.Response, header.Id, ResultKind.UnsupportedVersion, null);
        }
        return TryDecode(frame, IpcJsonContext.Default.ServerMessage);
    }

    // The string enum converter also accepts numbers, so out-of-range values are refused here, as is any slot, block
    // or backup time the service could not use.
    private static bool IsValid(Request request)
    {
        return request.Kind switch
        {
            RequestKind.GetStatus or RequestKind.ReadSlots or RequestKind.ReadHardware or RequestKind.ListBackups or RequestKind.Shutdown
                or RequestKind.ReadDock => true,
            RequestKind.SetDockOption => request.DockOption is { } option && Enum.IsDefined(option) && request.Value is 0 or 1,
            RequestKind.UploadDock => DockBlob.IsValid(request.Data),
            RequestKind.ReleaseDock => request.Value is 0 or 1,
            RequestKind.SetSteamMode => request.Mode is { } mode && Enum.IsDefined(mode),
            RequestKind.ReadBlock => IsSlotBlock(request),
            RequestKind.WriteBlock => IsSlotBlock(request) && request.Data?.Length == Protocol.Blocks.Layout(request.Block!.Value).Length,
            RequestKind.SwitchSlot => request.Slot is >= 0 and < SlotVersions.SlotCount,
            RequestKind.WatchInput => request.Value is { } feed && Enum.IsDefined((InputFeed)feed),
            RequestKind.SetSpaceStation => request.Value is 0 or 1,
            RequestKind.ChangeHardware => request.Setting is { } setting && Enum.IsDefined(setting) && request.Value is not null,
            RequestKind.RestoreBackup => IsSlotBlock(request) && request.Stamp is { } stamp && BlockBackups.FileName(stamp, request.Block!.Value, 0) is not null,
            _ => false,
        };
    }

    private static bool IsSlotBlock(Request request)
    {
        return request.Slot is >= 0 and < SlotVersions.SlotCount && request.Block is { } block && Enum.IsDefined(block);
    }

    private static T? TryDecode<T>(byte[] frame, JsonTypeInfo<T> type)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize(frame, type);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
