using System.IO.Compression;
using PKHeX.Core;

namespace PkhexBridge;

/// <param name="Source">The file or text it came from.</param>
/// <param name="Pokemon">In the format of the save. Null if it cannot be used, and then <paramref name="Problem"/> says why.</param>
/// <param name="Notes">What was changed or left out to make it fit.</param>
internal sealed record ImportItem(string Source, PKM? Pokemon, string? Problem, IReadOnlyList<string> Notes);

/// <summary>Pokémon from files, text and pictures, converted for the open save but not in it yet.</summary>
internal sealed class ImportList(Session session)
{
    /// <summary>Limits for archives, so that a small file cannot fill the memory.</summary>
    private const int MaxFiles = 10_000, MaxBytes = 256 * 1024 * 1024;

    private readonly List<ImportItem> _items = [];
    private int _files;

    public IReadOnlyList<ImportItem> Items => _items;

    /// <summary>The content of one box, or of all of them, with its gaps. Null if something else was added too.</summary>
    public PKM[]? Slots => _files == 1 ? _slots : null;
    private PKM[]? _slots;

    private SaveFile Save => session.Save;

    public void AddFile(string name, byte[] data)
    {
        if (data.AsSpan().StartsWith("PK\x3\x4"u8))
            AddArchive(name, data);
        else
            Add(name, data);
    }

    private void AddArchive(string name, byte[] data)
    {
        try
        {
            using var archive = new ZipArchive(new MemoryStream(data));
            var (files, bytes) = (0, 0L);
            foreach (var entry in archive.Entries.Where(entry => entry.Name.Length > 0))
            {
                if (FileUtil.IsFileTooBig(entry.Length) || FileUtil.IsFileTooSmall(entry.Length))
                    continue;
                bytes += entry.Length;
                if (++files > MaxFiles || bytes > MaxBytes)
                    throw new InvalidDataException("It holds too much.");
                using var stream = entry.Open();
                var content = new byte[entry.Length];
                stream.ReadExactly(content);
                Add(entry.Name, content);
            }
            if (files == 0)
                throw new InvalidDataException("It holds no files with Pokémon.");
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            AddProblem(name, $"This archive could not be read. {e.Message}");
        }
    }

    private void Add(string name, byte[] data)
    {
        _files++;
        try
        {
            AddPokemon(name, SaveWriter.GetExtension(name), data);
        }
        catch (Exception e) when (e is not BridgeException)
        {
            AddProblem(name, "This file is damaged."); // PKHeX does not check everything it reads
        }
    }

    /// <summary>What can be in a file, in the order of PKHeX's FileUtil.</summary>
    private void AddPokemon(string name, string extension, byte[] data)
    {
        if (data.Length < 0x20)
            AddProblem(name, "This is not a file with Pokémon.");
        else if (ReadAs(extension, data) is { ChecksumValid: true } named)
            Add(name, named);
        else if (FileUtil.TryGetPKM(DecryptGen45(data), out var pk, extension, Save))
            Add(name, pk);
        else
            AddObject(name, FileUtil.GetSupportedFile(data, extension, Save));
    }

    /// <summary>PKHeX looks at the content to tell generations 4 and 5 apart, but does not decrypt it first.</summary>
    private static byte[] DecryptGen45(byte[] data)
    {
        PKM[] blanks = [new PK4(), new PK5()];
        var isBattleRevolution = data.AsSpan(4, 2).ContainsAnyExcept((byte)0);
        if (isBattleRevolution || !Array.Exists(blanks, pk => data.Length == pk.SIZE_STORED || data.Length == pk.SIZE_PARTY))
            return data;
        return new PK4(data.ToArray()) is { ChecksumValid: true } decrypted ? decrypted.Data[..data.Length].ToArray() : data;
    }

    /// <summary>
    /// Some formats have the same size, and PKHeX then goes by the content even if the file name is clear. That can
    /// be wrong for Pokémon with unusual values.
    /// </summary>
    private static PKM? ReadAs(string extension, byte[] data)
    {
        PKM? blank = extension.ToLowerInvariant() switch
        {
            ".pk4" => new PK4(),
            ".pk5" => new PK5(),
            ".pk6" => new PK6(),
            ".pk7" => new PK7(),
            ".pb7" => new PB7(),
            ".pk8" => new PK8(),
            ".pb8" => new PB8(),
            ".pk9" => new PK9(),
            ".pa9" => new PA9(),
            _ => null,
        };
        if (blank is null || (data.Length != blank.SIZE_STORED && data.Length != blank.SIZE_PARTY))
            return null;
        var copy = data.ToArray();
        return blank switch
        {
            PK4 => new PK4(copy),
            PK5 => new PK5(copy),
            PK6 => new PK6(copy),
            PK7 => new PK7(copy),
            PB7 => new PB7(copy),
            PK8 => new PK8(copy),
            PB8 => new PB8(copy),
            PK9 => new PK9(copy),
            _ => new PA9(copy),
        };
    }

    private void AddObject(string name, object? content)
    {
        switch (content)
        {
            case PKM pk:
                Add(name, pk);
                break;
            case SaveFile or SAV3GCMemoryCard:
                AddProblem(name, "This is a save, not a Pokémon. Open it on its own.");
                break;
            case MysteryGift { IsEntity: false }:
                AddProblem(name, "This Mystery Gift is not a Pokémon.");
                break;
            case IEncounterConvertible encounter: // Mystery Gifts and Pokémon from GO Park
                Add(name, encounter.ConvertToPKM(Save));
                break;
            case IPokeGroup group: // battle videos and rental teams
                var members = group.Contents.Where(member => member.Species != 0).ToArray();
                foreach (var member in members)
                    Add(name, member);
                if (members.Length == 0)
                    AddProblem(name, "There are no Pokémon in this file.");
                break;
            case ConcatenatedEntitySet set:
                AddBoxes(name, set);
                break;
            default:
                AddProblem(name, "This is not a file with Pokémon that PKHeX recognises.");
                break;
        }
    }

    private void AddBoxes(string name, ConcatenatedEntitySet set)
    {
        var slots = BoxData.Read(Save, set.Data, set.Count);
        var present = Array.FindAll(slots, pk => pk.Species != 0);
        if (Array.Exists(present, pk => !pk.ChecksumValid || pk.Species > Save.MaxSpeciesID))
        {
            AddProblem(name, "These boxes are from another game, or the file is damaged.");
            return;
        }
        _slots = slots;
        foreach (var pk in present)
            Add(name, pk.Clone());
        if (present.Length == 0)
            AddProblem(name, "These boxes are empty.");
    }

    public void AddText(string text)
    {
        _files++;
        var sets = ShowdownText.Split(text);
        foreach (var lines in sets)
        {
            var source = lines[0];
            var pk = PokemonEditor.CreateBlank(Save);
            try
            {
                var notes = ShowdownText.Apply(Save, pk, lines);
                Save.AdaptToSaveFile(pk);
                pk.RefreshChecksum();
                _items.Add(new ImportItem(source, pk, null, notes));
            }
            catch (BridgeException e)
            {
                AddProblem(source, e.Message);
            }
        }
        if (sets.Count == 0)
            AddProblem("Text", "There is no Showdown set in this text.");
    }

    /// <summary>What a QR code says. These codes hold a file, except that generation 7 has a format of its own.</summary>
    public void AddMessage(string name, string message)
    {
        const string gameCode = "POKE";
        if (message.StartsWith(gameCode, StringComparison.Ordinal) && QRMessageUtil.GetPKM(message, EntityContext.Gen7) is { } pk)
        {
            _files++;
            Add(name, pk);
        }
        else if (message.IndexOf('#') is >= 0 and var start && TryDecode(message[(start + 1)..]) is { } data)
        {
            AddFile(name, data);
        }
        else
        {
            AddProblem(name, "This QR code does not hold a Pokémon.");
        }

        static byte[]? TryDecode(string text)
        {
            var data = new byte[text.Length];
            return Convert.TryFromBase64String(text, data, out var length) ? data[..length] : null;
        }
    }

    public void AddProblem(string source, string problem) => _items.Add(new ImportItem(source, null, problem, []));

    /// <summary>Converts a Pokémon for this save, or finds out why that is impossible.</summary>
    private void Add(string source, PKM original)
    {
        if (original.Species == 0)
        {
            AddProblem(source, "There is no Pokémon in this file.");
            return;
        }
        List<string> notes = [];
        if (!original.ChecksumValid)
            notes.Add("Its checksum is wrong, so the file may be damaged.");

        var pk = EntityConverter.ConvertToType(original, Save.PKMType, out var result);
        if (pk is null)
        {
            AddProblem(source, $"{SlotMethods.GetSpeciesName(original)}: {GetReason(original, result)}");
            return;
        }
        if (GetLanguageProblem(original, pk) is { } language)
        {
            AddProblem(source, language);
            return;
        }
        if (pk.GetType() != original.GetType())
            notes.Add(original.Format == pk.Format ? "Converted from another game." : $"Converted from generation {original.Format}.");

        var problems = Save.EvaluateCompatibility(pk);
        if (problems.Count > 0 && pk.HeldItem != 0)
        {
            var item = pk.HeldItem;
            pk.HeldItem = 0;
            var others = Save.EvaluateCompatibility(pk);
            if (others.Count < problems.Count)
                notes.Add("Its held item cannot be held in this game, so it was left out.");
            else
                pk.HeldItem = item;
            problems = others;
        }
        if (problems.Count > 0)
        {
            AddProblem(source, $"{SlotMethods.GetSpeciesName(pk)}: {string.Join(' ', problems)}");
            return;
        }
        Save.AdaptToSaveFile(pk);
        pk.RefreshChecksum();
        _items.Add(new ImportItem(source, pk, null, notes));
    }

    /// <summary>PKHeX's own messages only name the file formats.</summary>
    private string GetReason(PKM original, EntityConverterResult result)
    {
        var (from, to) = (original.Format, Save.Generation);
        if (result == EntityConverterResult.IncompatibleForm)
            return "This form cannot leave its game.";
        if (!EntityConverter.IsConvertibleToFormat(original, to))
        {
            return from <= 2 && to > 2
                ? $"Pokémon from generation {from} can only move to games from generation 7 on."
                : $"Pokémon from generation {from} cannot go back to a game of generation {to}.";
        }
        if (!Save.Personal.IsSpeciesInGame(original.Species))
            return "This Pokémon does not exist in this game.";
        return "This Pokémon cannot be moved between these two games.";
    }

    /// <summary>The first two generations use other letters in each language, so these Pokémon cannot be traded either.</summary>
    private string? GetLanguageProblem(PKM original, PKM pk)
    {
        if (Save is ILangDeviantSave save && !EntityConverter.IsCompatibleGB(original, save.Japanese, pk.Japanese))
            return EntityConverterResult.IncompatibleLanguageGB.GetIncompatibleGBMessage(pk, save.Japanese);
        if (Save is SAV2 gold && original is PK2 && gold.Korean != original.Korean)
            return gold.Korean ? "Only Pokémon from Korean games can be in this save." : "Pokémon from Korean games cannot be in this save.";
        return null;
    }
}
