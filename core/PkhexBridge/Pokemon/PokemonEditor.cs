using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// Edits one Pokémon. Every change is stored in the save at once. The rules follow PKHeX's own editor (PKMEditor.cs and
/// StatEditor.cs in PKHeX.WinForms), including what else changes along with a field. Each page is in its own file.
/// </summary>
internal sealed partial class PokemonEditor
{
    private static int _editors;

    private readonly Session _session;
    private readonly int _id = ++_editors;
    private SlotRef _at;
    private bool _isNew;
    private PKM _pk;

    /// <summary>
    /// The Pokémon as the user edited it, if storing it changed something else, as when it now counts as traded. That
    /// is always worked out from here, so that several edits have the same result as one.
    /// </summary>
    private PKM? _own;

    /// <summary>The original trainer when the Pokémon was opened.</summary>
    private readonly string _firstTrainer;

    /// <summary>The state before the last change, for when another change of the same field replaces it.</summary>
    private Snapshot? _before;

    /// <summary>Whether the original trainer or anything about the latest other trainer was edited.</summary>
    private bool _trainerChanged;
    private bool _handlerChanged;

    /// <summary>Kept until the Pokémon changes, because every page needs it.</summary>
    private LegalityAnalysis? _legality;

    /// <summary>Suggestions are partly random, so the ones that were shown are kept until the Pokémon changes.</summary>
    private Suggested _suggested = new();

    private sealed class Suggested
    {
        public ushort[]? Moves { get; set; }
        public ushort[]? RelearnMoves { get; set; }
        public byte? Ball { get; set; }
    }

    private void Forget() => (_legality, _suggested) = (null, new Suggested());

    public PokemonEditor(Session session, SlotRef at)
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
        _firstTrainer = GetTrainer(_pk);
    }

    /// <summary>Puts a Pokémon from outside in a slot, as one step to undo, and opens it.</summary>
    public static PokemonEditor Import(Session session, SlotRef at, PKM imported)
    {
        var editor = new PokemonEditor(session, at) { _pk = imported.Clone(), _isNew = true };
        editor._trainerChanged = editor._handlerChanged = true; // both were settled when it was imported
        if (!editor._pk.PartyStatsPresent)
            editor.UpdateStats();
        editor.Store(null, changed: true);
        editor._trainerChanged = editor._handlerChanged = false;
        return editor;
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
    public PokemonImported Import(string? open, string text)
    {
        var lines = ShowdownText.Split(text).FirstOrDefault() ?? throw new BridgeException("invalid_set", "There is no Showdown set in this text.");
        List<string> notes = [];
        Change(Card, _ => notes = ShowdownText.Apply(Save, _pk, lines));
        return new PokemonImported(SaveMethods.Describe(_session), Describe(open), notes);
    }

    private SaveFile Save => _session.Save;
    private Lists Lists => _session.Lists;
    private byte Format => _pk.Format;
    private LegalityAnalysis Legality => _legality ??= new LegalityAnalysis(_pk, Save.Personal, SlotAccess.GetStorageType(Save, _at));

    /// <summary>Everything that is stored. Old formats keep names and the egg flag apart from the rest.</summary>
    private static byte[] GetContent(PKM pk) =>
    [
        .. pk.Data, .. pk.NicknameTrash, .. pk.OriginalTrainerTrash, pk.IsEgg ? (byte)1 : (byte)0,
        .. BitConverter.GetBytes(pk is IShadowCapture shadow ? shadow.Purification : 0),
    ];

    private static bool IsSame(PKM a, PKM b) => GetContent(a).AsSpan().SequenceEqual(GetContent(b));

    private static string GetTrainer(PKM pk) => $"{pk.ID32} {pk.OriginalTrainerName}";

    /// <summary>Stadium 2 does not store which letters a name uses, and PKHeX can guess wrong.</summary>
    private static void MatchLanguage(SK2 pk, bool japanese)
    {
        if (pk.Japanese == japanese || !pk.IsPossible(japanese) || new LegalityAnalysis(pk).Valid)
            return;
        pk.SwapLanguage();
    }

    private List<PageInfo> GetPages()
    {
        List<PageInfo> pages = [new("main", "Details"), new("stats", "More stats"), new("moves", "More moves")];
        if (Format >= 2)
            pages.Add(new("met", "Origin"));
        pages.Add(new("trainer", "Trainer"));
        if (Format >= 3)
            pages.Add(new("cosmetic", "Looks"));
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
        if (page != Card && !GetPages().Exists(info => info.Id == page))
            throw new BridgeException("invalid_page", "This Pokémon does not have that page.");
        var form = new FormBuilder(Lists.Get);
        Action<FormBuilder> add = page switch
        {
            Card => AddCard,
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

    /// <param name="open">The page to show besides the card.</param>
    public PokemonState Describe(string? open)
    {
        var pages = GetPages();
        for (var i = 0; i < pages.Count; i++)
            pages[i] = pages[i] with { Summary = Summarize(pages[i].Id) };
        // A change of species can take away the page that is shown.
        if (!pages.Exists(info => info.Id == open))
            open = null;
        var card = Create(Card);
        return new PokemonState(_at, SlotAccess.Describe(_at), _isNew, _pk.Species, SlotMethods.GetSpeciesName(_pk), _pk.Nickname, _pk.CurrentLevel, _pk.IsShiny, _pk.IsEgg,
            Legality.Valid, Legality.Valid ? 0 : Lines(Legality.Report()).Length, SpriteName.Get(_pk, Save), TypeInfo.Get(Save, _pk),
            GenderName, _pk.Species == 0 ? null : Legalizer.GetProblem(Legality) is { } problem ? new PokemonIssue(problem) : null, pages, card.Build(Card), open is null ? null : Create(open).Build(open));
    }

    /// <summary>All that an edit can change. The Pokémon in it are never modified.</summary>
    private sealed record Snapshot(PKM Pokemon, PKM? Own, SlotRef At, bool IsNew, bool TrainerChanged, bool HandlerChanged, Suggested Suggested);

    private Snapshot Remember() => new(_pk.Clone(), _own?.Clone(), _at, _isNew, _trainerChanged, _handlerChanged, _suggested);

    private void Restore(Snapshot memory)
    {
        (_pk, _own, _at, _isNew, _trainerChanged, _handlerChanged, _suggested) =
            (memory.Pokemon.Clone(), memory.Own?.Clone(), memory.At, memory.IsNew, memory.TrainerChanged, memory.HandlerChanged, memory.Suggested);
        _legality = null;
    }

    /// <summary>Makes one change and stores it. If either fails, nothing changes.</summary>
    /// <param name="field">The field that is changed. Changing it again directly afterwards replaces this change.</param>
    public void Change(string page, Action<FormBuilder> change, string? field = null)
    {
        var step = field is null ? null : $"pokemon {_id} {field}";
        var now = Remember();
        var before = _before is not null && _session.History.Replaces(step) ? _before : now;
        try
        {
            // Also work out the rest for the state before, so that only what the user changed counts.
            Restore(before with { Pokemon = before.Own ?? before.Pokemon });
            Complete();
            var unchanged = _pk;
            Restore(before);
            Apply(page, change);
            var changed = before.IsNew || !IsSame(unchanged, _pk);
            if (Store(step, changed))
                _before = before;
            else
                Restore(before);
        }
        catch
        {
            Restore(now);
            throw;
        }
    }

    /// <summary>Does something that is always a step of its own.</summary>
    public void Run(string page, string action) => Change(page, form => form.Run(action));

    /// <summary>What a change would do. It is not stored.</summary>
    public PokemonState Preview(string page, Action<FormBuilder> change, string? open)
    {
        var now = Remember();
        try
        {
            Apply(page, change);
            return Describe(open);
        }
        finally
        {
            Restore(now);
        }
    }

    private void Apply(string page, Action<FormBuilder> change)
    {
        var (shown, handlerChanged) = (_pk, _handlerChanged);
        if (_own is not null)
        {
            _pk = _own.Clone();
            _legality = null;
        }
        try
        {
            change(Create(page));
        }
        catch (BridgeException e) when (_own is not null && e.Code is "invalid_field" or "invalid_action")
        {
            _handlerChanged = !handlerChanged; // this only exists because of the latest trainer
        }
        if (_own is not null && _handlerChanged != handlerChanged)
        {
            // From now on the latest trainer is what the user chose, no longer what follows from the original one.
            (_pk, _own, _legality) = (shown, null, null);
            change(Create(page));
            _handlerChanged = true;
        }
        Complete();
        var data = GetEncrypted(_pk);
        if (!GetEncrypted(_pk.Clone()).SequenceEqual(data))
        {
            // PKHeX takes some bytes that are normally zero as a sign of encryption and would scramble the Pokémon.
            throw new BridgeException("invalid_value", "With this value the Pokémon could not be read again.");
        }
        Forget();
    }

    /// <summary>Works out everything that follows from the rest.</summary>
    private void Complete() => Complete(_pk, Save);

    /// <inheritdoc cref="Complete()"/>
    internal static void Complete(PKM pk, SaveFile save)
    {
        if (HasPidAsConstant(pk) && PIDVerifier.GetTransferEC(pk, out var ec))
            pk.EncryptionConstant = ec;
        UpdateStats(pk, save);
        UpdateSize(pk);
        pk.RefreshChecksum();
    }

    /// <summary>The part of the data that newer formats encrypt, which starts after the PID and the checksum.</summary>
    private static ReadOnlySpan<byte> GetEncrypted(PKM pk) => pk.Data[8..Math.Min(pk.Data.Length, pk.SIZE_STORED)];

    /// <summary>Works out the stats again. This also restores HP, as in PKHeX.</summary>
    private void UpdateStats() => UpdateStats(_pk, Save);

    private static void UpdateStats(PKM pk, SaveFile save)
    {
        Span<ushort> stats = stackalloc ushort[6];
        pk.LoadStats(save.Personal.GetFormEntry(pk.Species, pk.Form), stats);
        pk.SetStats(stats);
        pk.Stat_Level = pk.CurrentLevel;
    }

    /// <summary>Works out what depends on the size and the stats.</summary>
    private void UpdateSize() => UpdateSize(_pk);

    private static void UpdateSize(PKM pk)
    {
        if (pk is IScaledSizeValue size)
        {
            size.ResetHeight();
            size.ResetWeight();
        }
        if (pk is ICombatPower power)
            power.ResetCP();
    }

    /// <summary>A copy that is ready to be put in a save.</summary>
    public PKM Finish()
    {
        var pk = _pk.Clone();
        if (pk.Species == 0)
            throw new BridgeException("no_species", "Choose a species first.");
        Tidy(pk);
        return pk;
    }

    /// <summary>Closes the gaps that a game would not leave.</summary>
    internal static void Tidy(PKM pk)
    {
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
    }

    /// <summary>Puts the Pokémon in its slot. Returns false if there is nothing to store.</summary>
    /// <param name="step">See <see cref="History.TryEdit"/>.</param>
    /// <param name="changed">Whether the Pokémon differs from the one before the step.</param>
    private bool Store(string? step, bool changed)
    {
        var pk = Finish();
        int? box = _at.Area == SlotAccess.Box ? _at.Group : null;
        var at = _at;
        PKM? stored = null;
        var isStored = _session.History.TryEdit(box, save =>
        {
            if (!changed)
                return false;
            at = WriteTo(save, pk, SlotAccess.Read(save, at));
            stored = SlotAccess.Read(save, at);
            return true;
        }, step);
        if (!isStored)
            return false;
        _at = SlotAccess.Find(Save, at, stored!);
        _session.Box = box is null ? _session.Box : _at.Group;
        // PKHeX may adapt the Pokémon to the save, so show what is really there.
        _pk = SlotAccess.Read(Save, _at).Clone();
        if (!_pk.PartyStatsPresent)
            UpdateStats();
        _own = IsSame(_pk, pk) ? null : pk;
        _isNew = false;
        Forget();
        return true;
    }

    /// <param name="replaced">What is in the slot now.</param>
    private SlotRef WriteTo(SaveFile save, PKM pk, PKM replaced)
    {
        var flags = EntityImportFlags.Condition | EntityImportFlags.Checksum;
        // By default PKHeX makes the trainer of the save the latest one, as if the Pokémon had just been traded.
        // For one that is already here, that would undo what was edited.
        if (Format < 6 || (_trainerChanged && !_handlerChanged && GetTrainer(pk) != _firstTrainer))
            flags |= EntityImportFlags.Adapt;
        // Every write with this counts as one more Pokémon caught, hatched or traded.
        if (_isNew)
            flags |= EntityImportFlags.Records;
        if (_isNew || !HasSameDexEntry(pk, replaced))
            flags |= EntityImportFlags.Dex;
        var stored = pk.Clone();
        var at = SlotAccess.Write(save, _at, stored, EntityImportSettings.FromFlags(flags));

        // It also heals the Pokémon, like the games do, but these can be edited too.
        (stored.Move1_PP, stored.Move2_PP, stored.Move3_PP, stored.Move4_PP) = (pk.Move1_PP, pk.Move2_PP, pk.Move3_PP, pk.Move4_PP);
        stored.Status_Condition = pk.Status_Condition;
        return SlotAccess.Write(save, at, stored, EntityImportSettings.FromFlags(EntityImportFlags.Checksum));
    }

    private static bool HasSameDexEntry(PKM a, PKM b) =>
        a.Species == b.Species && a.Form == b.Form && a.Gender == b.Gender && a.IsShiny == b.IsShiny && a.Language == b.Language
        && a.IsEgg == b.IsEgg && a.PID == b.PID;
}
