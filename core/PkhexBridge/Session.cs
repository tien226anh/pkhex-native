using PKHeX.Core;

namespace PkhexBridge;

/// <summary>One open save.</summary>
internal sealed class Session(int id, SaveFile save)
{
    public int Id => id;
    public SaveFile Save => save;
}

/// <summary>The open saves. Only used inside <see cref="Dispatcher"/> calls, which run one at a time.</summary>
internal static class Sessions
{
    private static readonly Dictionary<int, Session> Open = [];
    private static int _lastId;

    public static Session Add(SaveFile save)
    {
        var session = new Session(++_lastId, save);
        Open.Add(session.Id, session);
        return session;
    }

    public static Session Get(int id) =>
        Open.TryGetValue(id, out var session) ? session : throw new BridgeException("invalid_save", "This save is no longer open.");

    /// <summary>Unknown ids are ignored.</summary>
    public static void Close(int id) => Open.Remove(id);
}
