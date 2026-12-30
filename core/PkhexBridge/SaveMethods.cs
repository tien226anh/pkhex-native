using PKHeX.Core;

namespace PkhexBridge;

internal sealed record SaveArgs(int Save);

internal sealed record SaveInfo(int Save, string Game, int Generation, string TrainerName, uint TrainerId, int BoxCount, int CurrentBox);

internal static class SaveMethods
{
    public static void Register(MethodTable methods)
    {
        methods.Add("save.open", BridgeJson.Default.Nothing, BridgeJson.Default.ResultSaveInfo, (_, data) => Open(data));
        methods.Add("save.close", BridgeJson.Default.SaveArgs, BridgeJson.Default.ResultNothing, (args, _) =>
        {
            Sessions.Close(args.Save);
            return new Nothing();
        });
    }

    private static SaveInfo Open(byte[] data)
    {
        SaveFile? save;
        try
        {
            SaveUtil.TryGetSaveFile(data, out save);
        }
        catch (Exception e)
        {
            // Damaged data can pass detection and then fail while being parsed.
            throw new BridgeException("unrecognized_save", $"This save file could not be read: {e.Message}");
        }
        if (save is null)
            throw new BridgeException("unrecognized_save", "This file is not a Pokémon save that PKHeX recognises.");

        return Describe(Sessions.Add(save));
    }

    private static SaveInfo Describe(Session session)
    {
        var save = session.Save;
        return new SaveInfo(session.Id, GameInfo.GetVersionName(save.Version), save.Generation, save.OT, save.DisplayTID,
            save.BoxCount, Math.Clamp(save.CurrentBox, 0, Math.Max(0, save.BoxCount - 1)));
    }
}
