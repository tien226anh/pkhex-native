using PKHeX.Core;

namespace PkhexBridge;

/// <param name="Choice">The answer that was needed to open it, if any.</param>
/// <param name="Zip">The archive the save came from, if any.</param>
internal sealed record OpenedSave(SaveFile Save, string? Choice, byte[]? Zip);

/// <summary>What to ask when PKHeX cannot tell what a file holds. The chosen id goes back into "save.open".</summary>
internal sealed record OpenQuestion(string Text, IReadOnlyList<OpenOption> Options);

internal sealed record OpenOption(string Id, string Label);

/// <summary>Turns file data into a save, or into a question. Follows Main.cs in PKHeX.WinForms.</summary>
internal static class SaveReader
{
    /// <summary>Asks for the save type instead of detecting it.</summary>
    private const string ChooseType = "type";

    /// <summary>Exactly one of the two results is set. <paramref name="data"/> may be changed.</summary>
    public static (OpenedSave? Opened, OpenQuestion? Question) Read(byte[] data, string name, string? choice)
    {
        try
        {
            if (choice == ChooseType)
                return (null, new OpenQuestion("Which game is this save from?", [.. SaveTypes.All.Select(type => new OpenOption(type.Id, type.Label))]));
            if (SaveTypes.All.FirstOrDefault(type => type.Id == choice) is { } forced)
                return (new OpenedSave(ReadAs(data, name, forced.Info), choice, null), null);
            return Detect(data, name, choice);
        }
        catch (Exception e) when (e is not BridgeException)
        {
            // Damaged data can pass detection and then fail while being parsed.
            throw Unrecognized($"This save file could not be read: {e.Message}");
        }
    }

    /// <summary>Opens another save, to compare it with one that is open. <paramref name="data"/> may be changed.</summary>
    public static SaveFile Open(byte[] data, string name, OpenedSave open) =>
        // What the user had to say about the open save probably also holds for the other one. The same goes for the version.
        Read(data, name, open.Choice ?? open.Save.Version.ToString()).Opened?.Save ?? throw Unrecognized("It is not clear which game this save is from.");

    private static (OpenedSave?, OpenQuestion?) Detect(byte[] data, string name, string? choice)
    {
        byte[]? zip = null;
        if (ZipReader.TryRead(data, out var save))
        {
            zip = data;
        }
        else if (!SaveUtil.TryGetSaveFile(data, out save, name) && FileUtil.TryGetMemoryCard(data, out var card))
        {
            if (SelectGame(card, choice) is { } question)
                return (null, question);
            SaveUtil.TryGetSaveFile(card, out save);
        }
        if (save is null)
            throw Unrecognized(Explain(data));

        save.Metadata.SetExtraInfo(name);
        if (save.Generation <= 3)
            SaveLanguage.TryRevise(save);
        if (save is SAV3 save3 && UnclearVersions(save3) is { Length: > 0 } versions)
        {
            if (versions.FirstOrDefault(version => version.ToString() == choice) is not (not 0 and var version))
                return (null, new OpenQuestion("Which game is this save from?", [.. versions.Select(v => new OpenOption(v.ToString(), GameInfo.GetVersionName(v)))]));
            save = SetVersion(save3, version);
        }
        if (!save.IsVersionValid())
            throw Unrecognized("This looks like a Pokémon save, but it does not say which game it is from.");
        return (new OpenedSave(save, choice, zip), null);
    }

    private static OpenQuestion? SelectGame(SAV3GCMemoryCard card, string? choice)
    {
        switch (card.GetMemoryCardState())
        {
            case MemoryCardSaveStatus.Invalid:
                throw Unrecognized("This GameCube memory card is damaged.");
            case MemoryCardSaveStatus.NoPkmSaveGame:
                throw Unrecognized("This GameCube memory card has no Pokémon saves on it.");
            case MemoryCardSaveStatus.DuplicateCOLO or MemoryCardSaveStatus.DuplicateXD or MemoryCardSaveStatus.DuplicateRSBOX:
                throw Unrecognized("This GameCube memory card has two saves of the same game. Delete one of them first.");
            case MemoryCardSaveStatus.MultipleSaveGame:
                List<SaveTypes.Entry> games = [];
                if (card.HasCOLO) games.Add(SaveTypes.Get(SaveFileType.Colosseum));
                if (card.HasXD) games.Add(SaveTypes.Get(SaveFileType.XD));
                if (card.HasRSBOX) games.Add(SaveTypes.Get(SaveFileType.RSBox));
                if (games.Find(game => $"card:{game.Id}" == choice) is not { } chosen)
                    return new OpenQuestion("This memory card has several saves. Which one do you want to open?", [.. games.Select(game => new OpenOption($"card:{game.Id}", game.Label))]);
                card.SelectSaveGame(chosen.Info.Type);
                break;
        }
        return null;
    }

    /// <summary>Generation 3 saves do not always say which game they are from.</summary>
    private static GameVersion[] UnclearVersions(SAV3 save) =>
        save.IsCorruptPokedexFF() ? [GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG] :
        save is SAV3FRLG && !save.Version.IsValidSavedVersion() ? [GameVersion.FR, GameVersion.LG] : [];

    private static SAV3 SetVersion(SAV3 save, GameVersion version)
    {
        if (save.IsCorruptPokedexFF())
        {
            var original = save.Metadata;
            save = save.ForceLoad(version);
            original.ShareExtraInfo(save.Metadata);
        }
        if (save is SAV3FRLG frlg)
            frlg.ResetPersonal(version);
        return save;
    }

    /// <summary>Reads data as a type the user chose, without checking that it looks like one.</summary>
    private static SaveFile ReadAs(byte[] data, string name, SaveTypeInfo type)
    {
        var split = SaveUtil.Handlers.Where(handler => handler.IsRecognized(data.Length))
            .Select(handler => handler.TrySplit(data)).FirstOrDefault(result => result is not null);
        if (!SaveUtil.TryGetSaveFileHandler(split?.Data ?? data, out var save, name, new WholeFile(), type))
            throw Unrecognized("This file cannot be opened as a save from that game.");
        if (split is not null)
            save.Metadata.SetExtraInfo(split.Header, split.Footer, split.Handler);
        return save;
    }

    /// <summary>Hands the data over as it is.</summary>
    private sealed class WholeFile : ISaveHandler
    {
        public bool IsRecognized(long dataLength) => true;
        public SaveHandlerSplitResult TrySplit(Memory<byte> input) => new(input, default, default, this);
        public void Finalize(Span<byte> input) { }
    }

    private static string Explain(ReadOnlySpan<byte> data)
    {
        if (data.Length > 0 && !data.ContainsAnyExcept((byte)0))
            return "This file is blank: it only contains zeros. Save in the game first, then copy the file again.";
        if (data.Length > 0 && !data.ContainsAnyExcept((byte)0xFF))
            return "This file is blank: it only contains FF bytes. Save in the game first, then copy the file again.";
        return "This file is not a Pokémon save that PKHeX recognises.";
    }

    private static BridgeException Unrecognized(string message) => new("unrecognized_save", message);
}
