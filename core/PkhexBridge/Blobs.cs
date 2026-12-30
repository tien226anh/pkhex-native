namespace PkhexBridge;

internal sealed record BlobInfo(int Blob, int Length);

/// <summary>Holds binary results until the caller collects them.</summary>
public static class Blobs
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, byte[]> Pending = [];
    private static int _lastId;

    internal static BlobInfo Add(byte[] data)
    {
        lock (Gate)
        {
            Pending.Add(++_lastId, data);
            return new BlobInfo(_lastId, data.Length);
        }
    }

    /// <summary>Copies a blob out and forgets it. Returns its length, or -1 if it is unknown or does not fit.</summary>
    public static int Take(int id, Span<byte> buffer)
    {
        lock (Gate)
        {
            if (!Pending.TryGetValue(id, out var data) || data.Length > buffer.Length)
                return -1;
            data.CopyTo(buffer);
            Pending.Remove(id);
            return data.Length;
        }
    }
}
