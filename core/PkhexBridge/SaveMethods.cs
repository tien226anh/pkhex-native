using PKHeX.Core;

namespace PkhexBridge;

internal sealed record OpenArgs(string Name = "", string? Choice = null, bool Unsaved = false);

/// <summary>Either the opened save, or a question to answer first.</summary>
internal sealed record OpenResult(SaveInfo? Save, OpenQuestion? Question);

internal sealed record SaveArgs(int Save);

/// <param name="Name">The suggested file name.</param>
/// <param name="CurrentBox">The box to show.</param>
/// <param name="Slots">The trainers in a file that holds several saves, otherwise empty.</param>
internal sealed record SaveInfo(
    int Save, string Name, string Game, int Generation, string TrainerName, uint TrainerId, string PlayTime,
    int BoxCount, int CurrentBox, IReadOnlyList<string> Slots, int CurrentSlot, string? ChecksumProblems,
    bool CanUndo, bool CanRedo, bool Dirty);

internal sealed record SaveSlotArgs(int Save, int Slot);

/// <param name="IncludeEditor">For the recovery copy: also includes the Pokémon and the save editor that are open.</param>
internal sealed record ExportArgs(int Save, string Name, bool IncludeEditor = false);

/// <param name="Version">Pass this to "save.exported" once the file has been written.</param>
internal sealed record ExportInfo(int Blob, int Length, int Version, string BackupName);

internal sealed record ExportedArgs(int Save, int Version);

internal sealed record CandidateArgs(string Name, long Size);

internal sealed record Candidate(bool Possible);

internal sealed record SavePreview(string Game, string TrainerName, string PlayTime);

internal static class SaveMethods
{
    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("save.open", json.OpenArgs, json.ResultOpenResult, Open);
        methods.Add("save.info", json.SaveArgs, json.ResultSaveInfo, (args, _) => Describe(Sessions.Get(args.Save)));
        methods.Add("save.undo", json.SaveArgs, json.ResultSaveInfo, (args, _) => Move(args, history => history.Undo()));
        methods.Add("save.redo", json.SaveArgs, json.ResultSaveInfo, (args, _) => Move(args, history => history.Redo()));
        methods.Add("save.slot", json.SaveSlotArgs, json.ResultSaveInfo, (args, _) => SelectSlot(args));
        methods.Add("save.export", json.ExportArgs, json.ResultExportInfo, (args, _) => Export(args));
        methods.Add("save.exported", json.ExportedArgs, json.ResultSaveInfo, (args, _) => Exported(args));
        methods.Add("save.candidate", json.CandidateArgs, json.ResultCandidate, (args, _) =>
            new Candidate(!SaveUtil.IsBackupFilePath(args.Name) && SaveUtil.IsSizeValid(args.Size)));
        methods.Add("save.preview", json.OpenArgs, json.ResultSavePreview, Preview);
        methods.Add("save.close", json.SaveArgs, json.ResultNothing, (args, _) =>
        {
            Sessions.Close(args.Save);
            return new Nothing();
        });
    }

    private static OpenResult Open(OpenArgs args, byte[] data)
    {
        var (opened, question) = SaveReader.Read(data, args.Name, args.Choice);
        if (opened is null)
            return new OpenResult(null, question);
        return new OpenResult(Describe(Sessions.Add(opened, args.Name, data.Length, args.Unsaved)), null);
    }

    public static SaveInfo Describe(Session session)
    {
        var (save, history) = (session.Save, session.History);
        var slots = save is SAV4BR br ? br.SaveNames : [];
        return new SaveInfo(
            session.Id, save.Metadata.FileName ?? session.Name, GameInfo.GetVersionName(save.Version), save.Generation,
            save.OT, save.DisplayTID, save.PlayTimeString,
            save.BoxCount, Math.Clamp(session.Box, 0, Math.Max(0, save.BoxCount - 1)),
            slots, (save as SAV4BR)?.CurrentSlot ?? 0, session.ChecksumProblems,
            history.CanUndo, history.CanRedo, history.Dirty);
    }

    private static SaveInfo Move(SaveArgs args, Func<History, int?> move)
    {
        var session = Sessions.Get(args.Save);
        if (move(session.History) is { } box)
            session.Box = box;
        return Describe(session);
    }

    private static SaveInfo SelectSlot(SaveSlotArgs args)
    {
        var session = Sessions.Get(args.Save);
        if (session.Save is not SAV4BR save || (uint)args.Slot >= (uint)save.SaveNames.Count)
            throw new BridgeException("invalid_slot", "This file does not have that save.");
        save.CurrentSlot = args.Slot;
        session.Box = 0;
        (session.Editor, session.Import, session.Form) = (null, null, null); // they belong to the other save
        return Describe(session);
    }

    private static ExportInfo Export(ExportArgs args)
    {
        var session = Sessions.Get(args.Save);
        session.Activate();
        var edited = args.IncludeEditor ? GetUnfinished(session) : null;
        var blob = Blobs.Add(SaveWriter.Write(session, args.Name, edited));
        return new ExportInfo(blob.Blob, blob.Length, session.History.Version, PathUtil.CleanFileName(session.Save.Metadata.BAKName));
    }

    /// <summary>The save with everything that is being edited, or null if there is no such edit.</summary>
    private static SaveFile? GetUnfinished(Session session)
    {
        var edited = session.Form is { Dirty: true } form ? form.TryFinish() : null;
        return session.Editor is { Dirty: true } editor ? editor.StoreInCopy(edited) ?? edited : edited;
    }

    private static SaveInfo Exported(ExportedArgs args)
    {
        var session = Sessions.Get(args.Save);
        session.History.MarkSaved(args.Version);
        return Describe(session);
    }

    private static SavePreview Preview(OpenArgs args, byte[] data)
    {
        var (opened, _) = SaveReader.Read(data, args.Name, null);
        return opened is null
            ? new SavePreview("Several games possible", "", "")
            : new SavePreview(GameInfo.GetVersionName(opened.Save.Version), opened.Save.OT, opened.Save.PlayTimeString);
    }
}
