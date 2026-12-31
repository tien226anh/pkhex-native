using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// Edits a copy of one Pokémon. The rules follow PKHeX's own editor (PKMEditor.cs and StatEditor.cs in
/// PKHeX.WinForms), including what else changes along with a field. Each page is in its own file.
/// </summary>
internal sealed partial class PokemonEditor
{
    private readonly Session _session;
    private SlotRef _at;
    private bool _isNew;
    private byte[] _stored;
    private PKM _pk;

    /// <summary>Whether the original trainer or anything about the latest other trainer was edited.</summary>
    private bool _trainerChanged;
    private bool _handlerChanged;

    /// <summary>Kept until the Pokémon changes, because every page needs it.</summary>
    private LegalityAnalysis? _legality;

    /// <summary>Suggestions are partly random, so the ones that were shown are kept until the Pokémon changes.</summary>
    private ushort[]? _suggestedMoves;
    private ushort[]? _suggestedRelearnMoves;
    private byte? _suggestedBall;

    private void Forget() => (_legality, _suggestedMoves, _suggestedRelearnMoves, _suggestedBall) = (null, null, null, null);

    /// <param name="imported">Shown as an edit of what is in the slot now.</param>
    public PokemonEditor(Session session, SlotRef at, PKM? imported = null)
    {
        (_session, _at) = (session, at);
        _pk = SlotAccess.Read(session.Save, at).Clone();
        _isNew = _pk.Species == 0;
        if (_isNew)
        {
            _pk = CreateBlank(Save);
            UpdateStats();
            UpdateSize();
        }
        else if (_pk is SK2 sk2)
        {
            MatchLanguage(sk2, Save.Language == (int)LanguageID.Japanese);
        }
        if (!_pk.PartyStatsPresent)
            UpdateStats(); // most games do not store them in boxes
        _stored = GetContent();
        if (imported is null)
            return;
        _pk = imported.Clone();
        _trainerChanged = _handlerChanged = true; // both were settled when it was imported
        if (!_pk.PartyStatsPresent)
            UpdateStats();
    }

    /// <summary>A Pokémon of the save's trainer that has no species yet.</summary>
    public static PKM CreateBlank(SaveFile save)
    {
        var pk = save.BlankPKM;
        EntityTemplates.TemplateFields(pk, save);
        // PKHeX picks any game at all if the save does not say which one it is.
        if (pk.Format >= 3 && (pk.Version.Generation != pk.Format || pk.Version == GameVersion.BATREV) && Array.Find(GameUtil.GetVersionsInGeneration(pk.Context, save.Version), v => v != GameVersion.BATREV) is > 0 and var version)
            pk.Version = version;
        return pk;
    }

    /// <summary>Changes the Pokémon to the first Showdown set in a text.</summary>
    public PokemonImported Import(string page, string text)
    {
        var lines = ShowdownText.Split(text).FirstOrDefault() ?? throw new BridgeException("invalid_set", "There is no Showdown set in this text.");
        List<string> notes = [];
        var state = Change(page, _ => notes = ShowdownText.Apply(Save, _pk, lines));
        return new PokemonImported(state, notes);
    }

    private SaveFile Save => _session.Save;
    private Lists Lists => _session.Lists;
    private byte Format => _pk.Format;
    private LegalityAnalysis Legality => _legality ??= new LegalityAnalysis(_pk, Save.Personal, SlotAccess.GetStorageType(Save, _at));

    public bool Dirty => !GetContent().AsSpan().SequenceEqual(_stored);

    /// <summary>Everything that is stored. Old formats keep names and the egg flag apart from the rest.</summary>
    private byte[] GetContent() =>
    [
        .. _pk.Data, .. _pk.NicknameTrash, .. _pk.OriginalTrainerTrash, _pk.IsEgg ? (byte)1 : (byte)0,
        .. BitConverter.GetBytes(_pk is IShadowCapture shadow ? shadow.Purification : 0),
    ];

    /// <summary>Stadium 2 does not store which letters a name uses, and PKHeX can guess wrong.</summary>
    private static void MatchLanguage(SK2 pk, bool japanese)
    {
        if (pk.Japanese == japanese || !pk.IsPossible(japanese) || new LegalityAnalysis(pk).Valid)
            return;
        pk.SwapLanguage();
    }

    private List<PageInfo> GetPages()
    {
        List<PageInfo> pages = [new("main", "Main"), new("stats", "Stats"), new("moves", "Moves")];
        if (Format >= 2)
            pages.Add(new("met", "Met"));
        pages.Add(new("trainer", "Trainer"));
        if (Format >= 3)
            pages.Add(new("cosmetic", "Cosmetic"));
        pages.Add(new("legality", "Legality"));

        pages.Add(new("text", "Special text", "main"));
        if (_pk is ITechRecord)
            pages.Add(new("records", "Technical records", "moves"));
        if (_pk is IMoveShop8Mastery)
            pages.Add(new("shop", "Move shop", "moves"));
        if (_pk is IPlusRecord && _pk.PersonalInfo is IPermitPlus)
            pages.Add(new("plus", "Plus moves", "moves"));
        if (Format >= 3)
            pages.Add(new("ribbons", "Ribbons", "cosmetic"));
        if (Format >= 6 && _pk is not PB7)
            pages.Add(new("memories", "Memories", "cosmetic"));
        if (_pk is ISuperTrainRegimen)
            pages.Add(new("training", "Super Training", "cosmetic"));
        return pages;
    }

    private FormBuilder Create(string page)
    {
        if (!GetPages().Exists(info => info.Id == page))
            throw new BridgeException("invalid_page", "This Pokémon does not have that page.");
        var form = new FormBuilder(Lists.Get);
        Action<FormBuilder> add = page switch
        {
            "main" => AddMain,
            "met" => AddMet,
            "stats" => AddStats,
            "moves" => AddMoves,
            "cosmetic" => AddCosmetic,
            "trainer" => AddTrainer,
            "legality" => AddLegality,
            "text" => AddSpecialText,
            "records" => AddTechnicalRecords,
            "shop" => AddMoveShop,
            "plus" => AddPlusMoves,
            "ribbons" => AddRibbons,
            "memories" => AddMemories,
            _ => AddTraining,
        };
        add(form);
        return form;
    }

    public PokemonState Describe(string? page)
    {
        page ??= "main";
        // A change of species can take away the page that is shown.
        var pages = GetPages();
        if (!pages.Exists(info => info.Id == page))
            page = "main";
        return new PokemonState(_at, SlotAccess.Describe(_at), _isNew, Dirty, _pk.Species, SlotMethods.GetSpeciesName(_pk), _pk.Nickname, _pk.CurrentLevel, _pk.IsShiny, _pk.IsEgg,
            Legality.Valid, Legality.Valid ? 0 : Lines(Legality.Report()).Length, SpriteName.Get(_pk, Save), TypeInfo.Get(Save, _pk),
            _pk.Species == 0 || Format < 2 ? null : _pk.Gender switch { 0 => "Male", 1 => "Female", _ => null }, pages, Create(page).Build(page));
    }

    /// <summary>Applies one change. If it fails, nothing changes.</summary>
    public PokemonState Change(string page, Action<FormBuilder> change)
    {
        var before = _pk.Clone();
        try
        {
            change(Create(page));
            if (SharesPid && PIDVerifier.GetTransferEC(_pk, out var ec))
                _pk.EncryptionConstant = ec;
            UpdateStats();
            UpdateSize();
            _pk.RefreshChecksum();
            var data = GetEncrypted(_pk);
            if (!GetEncrypted(_pk.Clone()).SequenceEqual(data))
            {
                // PKHeX takes some bytes that are normally zero as a sign of encryption and would scramble the Pokémon.
                throw new BridgeException("invalid_value", "With this value the Pokémon could not be read again.");
            }
            Forget();
            return Describe(page);
        }
        catch
        {
            _pk = before;
            Forget();
            throw;
        }
    }

    /// <summary>The part of the data that newer formats encrypt, which starts after the PID and the checksum.</summary>
    private static ReadOnlySpan<byte> GetEncrypted(PKM pk) => pk.Data[8..Math.Min(pk.Data.Length, pk.SIZE_STORED)];

    /// <summary>Works out the stats again. This also restores HP, as in PKHeX.</summary>
    private void UpdateStats()
    {
        Span<ushort> stats = stackalloc ushort[6];
        _pk.LoadStats(Save.Personal.GetFormEntry(_pk.Species, _pk.Form), stats);
        _pk.SetStats(stats);
        _pk.Stat_Level = _pk.CurrentLevel;
    }

    /// <summary>Works out what depends on the size and the stats.</summary>
    private void UpdateSize()
    {
        if (_pk is IScaledSizeValue size)
        {
            size.ResetHeight();
            size.ResetWeight();
        }
        if (_pk is ICombatPower power)
            power.ResetCP();
    }

    /// <summary>A copy that is ready to be put in a save.</summary>
    public PKM Finish()
    {
        var pk = _pk.Clone();
        if (pk.Species == 0)
            throw new BridgeException("no_species", "Choose a species first.");
        pk.FixMoves();
        if (pk.Format >= 6)
        {
            switch (pk)
            {
                case PK6 pk6: pk6.FixRelearn(); pk6.FixMemories(); break;
                case PK7 pk7: pk7.FixRelearn(); pk7.FixMemories(); break;
                case PB7 pb7: pb7.FixRelearn(); pb7.FixMemories(); break;
                case PK8 pk8: pk8.FixRelearn(); pk8.FixMemories(); break;
                case PB8 pb8: pb8.FixRelearn(); pb8.FixMemories(); break;
                case PA8 pa8: pa8.FixRelearn(); pa8.FixMemories(); break;
                case PK9 pk9: pk9.FixRelearn(); pk9.FixMemories(); break;
                case PA9 pa9: pa9.FixRelearn(); pa9.FixMemories(); break;
            }
        }
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Puts the Pokémon in its slot as one undo step.</summary>
    public void Store()
    {
        if (!Dirty && !_isNew)
            return;
        var pk = Finish();
        int? box = _at.Area == SlotAccess.Box ? _at.Group : null;
        var at = _at;
        PKM? stored = null;
        _session.History.Edit(box, save =>
        {
            at = WriteTo(save, pk);
            stored = SlotAccess.Read(save, at);
        });
        _at = SlotAccess.Find(Save, at, stored!);
        _session.Box = box is null ? _session.Box : _at.Group;
        // PKHeX may adapt the Pokémon to the save, so show what is really there.
        _pk = SlotAccess.Read(Save, _at).Clone();
        if (!_pk.PartyStatsPresent)
            UpdateStats();
        (_stored, _isNew) = (GetContent(), false);
        Forget();
        _trainerChanged = _handlerChanged = false;
    }

    /// <summary>For the recovery copy: a save with the unfinished edit already in its slot, or null if it cannot be stored yet.</summary>
    /// <param name="save">The save to put it in, by default the open one.</param>
    public SaveFile? StoreInCopy(SaveFile? save = null)
    {
        try
        {
            var copy = History.Copy(save ?? Save);
            WriteTo(copy, Finish());
            return copy;
        }
        catch (BridgeException)
        {
            return null; // the rest of the save still needs its recovery copy
        }
    }

    private SlotRef WriteTo(SaveFile save, PKM pk)
    {
        // By default PKHeX makes the trainer of the save the latest one, as if the Pokémon had just been traded.
        // For one that is already here, that would undo what was edited.
        var flags = EntityImportFlags.Condition | EntityImportFlags.Checksum | EntityImportFlags.Dex | EntityImportFlags.Records;
        if (Format < 6 || (_trainerChanged && !_handlerChanged))
            flags |= EntityImportFlags.Adapt;
        var stored = pk.Clone();
        var at = SlotAccess.Write(save, _at, stored, EntityImportSettings.FromFlags(flags));

        // It also heals the Pokémon, like the games do, but these can be edited too.
        (stored.Move1_PP, stored.Move2_PP, stored.Move3_PP, stored.Move4_PP) = (pk.Move1_PP, pk.Move2_PP, pk.Move3_PP, pk.Move4_PP);
        stored.Status_Condition = pk.Status_Condition;
        return SlotAccess.Write(save, at, stored, EntityImportSettings.FromFlags(EntityImportFlags.Checksum));
    }
}
