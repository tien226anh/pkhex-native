using PKHeX.Core;

namespace PkhexBridge;

/// <summary>One open save.</summary>
internal sealed class Session(int id, OpenedSave opened, string name, History history)
{
    public int Id => id;
    public string Name => name;
    public OpenedSave Opened => opened;
    public History History => history;
    public SaveFile Save => history.Save;

    /// <summary>The box the app shows.</summary>
    public int Box { get; set; } = opened.Save.CurrentBox;

    /// <summary>Problems in the file as it was opened. Exporting repairs them. Null when there are none.</summary>
    public string? ChecksumProblems { get; } = opened.Save.ChecksumsValid ? null : opened.Save.ChecksumInfo;

    /// <summary>PKHeX judges legality by the trainer in static state, so call this before using it.</summary>
    public void Activate()
    {
        ParseSettings.InitFromSaveFileData(Save);
        RecentTrainerCache.SetRecentTrainer(Save);
        if (Save is SAV3 save3)
            EReaderBerrySettings.LoadFrom(save3);
    }
}

/// <summary>The open saves. Only used inside <see cref="Dispatcher"/> calls, which run one at a time.</summary>
internal static class Sessions
{
    private static readonly Dictionary<int, Session> Open = [];
    private static int _lastId;

    public static Session Add(OpenedSave opened, string name, int size, bool unsaved)
    {
        var session = new Session(++_lastId, opened, name, new History(opened.Save, size, unsaved));
        Open.Add(session.Id, session);
        return session;
    }

    public static Session Get(int id) =>
        Open.TryGetValue(id, out var session) ? session : throw new BridgeException("invalid_save", "This save is no longer open.");

    /// <summary>Unknown ids are ignored.</summary>
    public static void Close(int id) => Open.Remove(id);
}
