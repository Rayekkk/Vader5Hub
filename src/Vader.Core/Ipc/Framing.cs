using System.Buffers.Binary;

namespace Vader.Core.Ipc;

// One message per frame: a 4-byte little-endian length, then the payload.
public static class Framing
{
    private const int HeaderBytes = 4;

    public static async Task WriteAsync(Stream stream, ReadOnlyMemory<byte> payload, CancellationToken cancel)
    {
        if (payload.Length > IpcProtocol.MaxFrameBytes)
        {
            throw new ArgumentException($"Frame of {payload.Length} bytes is over the limit.", nameof(payload));
        }
        // Header and payload in one write, so a reader never sees half a frame from a single write.
        byte[] frame = new byte[HeaderBytes + payload.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, payload.Length);
        payload.CopyTo(frame.AsMemory(HeaderBytes));
        await stream.WriteAsync(frame, cancel).ConfigureAwait(false);
        await stream.FlushAsync(cancel).ConfigureAwait(false);
    }

    // Null when the peer closed the stream between frames. A stream cut inside a frame or a length over the limit
    // throws, because the reader can no longer find the next frame.
    public static async Task<byte[]?> ReadAsync(Stream stream, CancellationToken cancel)
    {
        byte[] header = new byte[HeaderBytes];
        int got = await stream.ReadAtLeastAsync(header, HeaderBytes, throwOnEndOfStream: false, cancel).ConfigureAwait(false);
        if (got == 0)
        {
            return null;
        }
        if (got < HeaderBytes)
        {
            throw new EndOfStreamException("Stream ended inside a frame header.");
        }
        int length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length < 0 || length > IpcProtocol.MaxFrameBytes)
        {
            throw new InvalidDataException($"Frame length {length} is out of range.");
        }
        byte[] payload = new byte[length];
        await stream.ReadExactlyAsync(payload, cancel).ConfigureAwait(false);
        return payload;
    }
}
