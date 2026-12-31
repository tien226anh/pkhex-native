using PKHeX.Core;

namespace PkhexBridge;

/// <param name="Peek">Only look, without making it the box the app shows.</param>
internal sealed record BoxArgs(int Save, int Index, bool Peek = false);

internal sealed record SlotArgs(int Save, SlotRef At);

/// <param name="Copy">Leave the Pokémon where it is and put a copy in the other slot.</param>
/// <param name="Overwrite">Replace a Pokémon in the other slot instead of trading places with it.</param>
internal sealed record SlotMoveArgs(int Save, SlotRef From, SlotRef To, bool Copy = false, bool Overwrite = false);

/// <param name="At">Where the Pokémon is now. Some places have no gaps, so this can differ from where it was put.</param>
internal sealed record SlotMoved(SaveInfo Save, SlotRef At);

internal sealed record BoxInfo(int Index, string Name, IReadOnlyList<SlotInfo> Slots);

/// <param name="Notes">Facts about the group that belong to no slot.</param>
internal sealed record SlotGroupInfo(string Title, IReadOnlyList<SlotInfo> Slots, IReadOnlyList<string> Notes);

internal sealed record SlotGroups(IReadOnlyList<SlotGroupInfo> Groups);

/// <param name="Editable">Whether Pokémon can be put here and changed here.</param>
/// <param name="Marks">What the game uses the slot for, such as "Team 1".</param>
internal sealed record SlotInfo(SlotRef At, bool Editable, IReadOnlyList<string> Marks, PokemonInfo? Pokemon = null);

/// <param name="Legal">Null where it cannot be judged, because the game stores only part of the Pokémon.</param>
/// <param name="Sprite">See <see cref="SpriteName"/>. Items have their own.</param>
internal sealed record PokemonInfo(
    int SpeciesId, string Species, string Nickname, int Level, bool Shiny, bool Egg, bool? Legal, string Sprite, string? ItemSprite);

/// <summary>What there is to know about a Pokémon at a glance.</summary>
internal sealed record PokemonPreview(
    string Place, PokemonInfo Pokemon, string? BallSprite, IReadOnlyList<string> Details, IReadOnlyList<PreviewMove> Moves,
    IReadOnlyList<string> Problems, IReadOnlyList<string> Encounter, IReadOnlyList<TypeInfo> Types);

/// <param name="Id">As in <see cref="MoveType"/>.</param>
internal sealed record TypeInfo(int Id, string Name)
{
    /// <summary>The one or two types of a Pokémon in the game of the save.</summary>
    public static IReadOnlyList<TypeInfo> Get(SaveFile save, PKM pk)
    {
        if (pk.Species == 0)
            return [];
        var info = save.Personal.GetFormEntry(pk.Species, pk.Form);
        var names = GameInfo.Strings.Types;
        // The first two generations count types in their own way.
        return [.. new[] { info.Type1, info.Type2 }.Distinct().Select(type => (int)((MoveType)type).GetMoveTypeGeneration(pk.Format))
            .Where(type => type >= 0 && type < names.Count).Select(type => new TypeInfo(type, names[type]))];
    }
}

internal sealed record PreviewMove(string Name, string Type, int TypeId, bool Legal);

internal static class SlotMethods
{
    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("slots.box", json.BoxArgs, json.ResultBoxInfo, (args, _) => Box(args));
        methods.Add("slots.groups", json.SaveArgs, json.ResultSlotGroups, (args, _) => Groups(args));
        methods.Add("slots.preview", json.SlotArgs, json.ResultPokemonPreview, (args, _) => Preview(args));
        methods.Add("slots.move", json.SlotMoveArgs, json.ResultSlotMoved, (args, _) => Move(args));
        methods.Add("slots.delete", json.SlotArgs, json.ResultSaveInfo, (args, _) => Delete(args));
    }

    private static BoxInfo Box(BoxArgs args)
    {
        var session = Sessions.Get(args.Save);
        var (save, index) = (session.Save, args.Index);
        SlotAccess.CheckBox(save, index);
        session.Activate();
        if (!args.Peek)
            session.Box = index;
        var slots = Enumerable.Range(0, save.BoxSlotCount).Select(slot => Describe(save, new SlotRef(SlotAccess.Box, index, slot)));
        return new BoxInfo(index, BoxMethods.GetName(save, index), [.. slots]);
    }

    /// <summary>All places outside the boxes. Those that hold nothing and cannot be filled are left out.</summary>
    private static SlotGroups Groups(SaveArgs args)
    {
        var session = Sessions.Get(args.Save);
        var save = session.Save;
        session.Activate();
        List<SlotGroupInfo> groups = [];

        if (save.HasParty)
            Add("Party", SlotAccess.Party, 0, SlotAccess.PartySize);

        var daycares = SlotAccess.GetDaycares(save);
        for (var i = 0; i < daycares.Count; i++)
            Add(daycares.Count == 1 ? "Daycare" : $"Daycare {i + 1}", SlotAccess.Daycare, i, daycares[i].DaycareSlotCount, notes: GetNotes(daycares[i]));

        var others = save.GetExtraSlots(true);
        for (var first = 0; first < others.Count;)
        {
            var count = others.Skip(first).TakeWhile(slot => slot.Type == others[first].Type).Count();
            Add(GetTitle(save, others[first].Type), SlotAccess.Other, 0, count, first);
            first += count;
        }

        if (save is SAV_STADIUM stadium)
        {
            var teams = stadium.GetRegisteredTeams();
            for (var i = 0; i < teams.Length; i++)
                Add(teams[i].GroupName, SlotAccess.Team, i, teams[i].Slots.Length);
        }
        return new SlotGroups(groups);

        void Add(string title, string area, int group, int count, int first = 0, IReadOnlyList<string>? notes = null)
        {
            SlotInfo[] slots = [.. Enumerable.Range(first, count).Select(slot => Describe(save, new SlotRef(area, group, slot)))];
            if (Array.Exists(slots, slot => slot.Editable || slot.Pokemon is not null))
                groups.Add(new SlotGroupInfo(title, slots, notes ?? []));
        }
    }

    private static List<string> GetNotes(IDaycareStorage daycare)
    {
        List<string> notes = [];
        if (daycare is IDaycareExperience experience)
        {
            for (var i = 0; i < daycare.DaycareSlotCount; i++)
            {
                if (daycare.IsDaycareOccupied(i))
                    notes.Add($"Slot {i + 1} gained {experience.GetDaycareEXP(i)} Exp.");
            }
        }
        if (daycare is IDaycareEggState { IsEggAvailable: true })
            notes.Add("An egg is waiting.");
        return notes;
    }

    private static string GetTitle(SaveFile save, StorageSlotType type) => type switch
    {
        StorageSlotType.Daycare when save is SAV2 => "Daycare egg",
        StorageSlotType.Daycare when save is SAV3FRLG => "Route 5 Daycare",
        StorageSlotType.Daycare => "Daycare",
        StorageSlotType.BattleBox => "Battle Box",
        StorageSlotType.Scripted => "Given in the story",
        StorageSlotType.GTS => "Global Trade Station",
        StorageSlotType.PGL => "Global Link",
        StorageSlotType.SurpriseTrade => "Surprise Trade",
        StorageSlotType.Shiny => "Shiny Pokémon nearby",
        StorageSlotType.Underground => "Grand Underground",
        StorageSlotType.FusedKyurem => "Fused with Kyurem",
        StorageSlotType.FusedNecrozmaS => "Fused with Necrozma (Dusk Mane)",
        StorageSlotType.FusedNecrozmaM => "Fused with Necrozma (Dawn Wings)",
        StorageSlotType.FusedCalyrex => "Fused with Calyrex",
        StorageSlotType.Resort => "Poké Pelago",
        StorageSlotType.Ride => "Ride Pokémon",
        StorageSlotType.BattleAgency => "Battle Agency",
        _ => type.ToString(),
    };

    private static SlotMoved Move(SlotMoveArgs args)
    {
        var session = Sessions.Get(args.Save);
        session.Activate();
        SlotAccess.Locate(session.Save, args.From);
        SlotAccess.Locate(session.Save, args.To);
        var at = args.To;
        if (args.From != args.To)
        {
            PKM? moved = null;
            int? box = at.Area == SlotAccess.Box ? at.Group : args.From.Area == SlotAccess.Box ? args.From.Group : null;
            session.History.Edit(box, save =>
            {
                at = SlotAccess.Move(save, args.From, args.To, args.Copy, args.Overwrite);
                moved = SlotAccess.Read(save, at);
            });
            at = SlotAccess.Find(session.Save, at, moved!);
            if (at.Area == SlotAccess.Box)
                session.Box = at.Group;
        }
        return new SlotMoved(SaveMethods.Describe(session), at);
    }

    private static SaveInfo Delete(SlotArgs args)
    {
        var session = Sessions.Get(args.Save);
        SlotAccess.Locate(session.Save, args.At);
        int? box = args.At.Area == SlotAccess.Box ? args.At.Group : null;
        session.History.Edit(box, save => SlotAccess.Write(save, args.At, save.BlankPKM, EntityImportSettings.Verbatim));
        session.Box = box ?? session.Box;
        return SaveMethods.Describe(session);
    }

    private static SlotInfo Describe(SaveFile save, SlotRef at)
    {
        var pk = SlotAccess.Read(save, at);
        return new SlotInfo(at, SlotAccess.CanWrite(save, at), GetMarks(save, at), pk.Species == 0 ? null : Describe(save, at, pk));
    }

    private static List<string> GetMarks(SaveFile save, SlotRef at)
    {
        List<string> marks = [];
        if (at.Area != SlotAccess.Box)
            return marks;
        var flags = save.GetBoxSlotFlags(at.Group, at.Slot);
        if (flags.HasFlag(StorageSlotSource.Locked))
            marks.Add("Locked");
        if (flags.IsBattleTeam() is >= 0 and var team)
            marks.Add($"Team {team + 1}");
        if (flags.IsParty() is >= 0 and var member)
            marks.Add($"Party {member + 1}");
        if (flags.HasFlag(StorageSlotSource.Starter))
            marks.Add("Partner");
        return marks;
    }

    private static PokemonInfo Describe(SaveFile save, SlotRef at, PKM pk) => Describe(save, pk, IsLegal(save, at, pk));

    public static PokemonInfo Describe(SaveFile save, PKM pk, bool? legal) => new(
        pk.Species, GetSpeciesName(pk), pk.Nickname, pk.CurrentLevel, pk.IsShiny, pk.IsEgg, legal,
        SpriteName.Get(pk, save), SpriteName.GetItem(pk));

    public static string GetSpeciesName(PKM pk) =>
        pk.Species < GameInfo.Strings.Species.Count ? GameInfo.Strings.Species[pk.Species] : $"#{pk.Species}";

    private static bool? IsLegal(SaveFile save, SlotRef at, PKM pk) =>
        at.Area == SlotAccess.Team || SlotAccess.Locate(save, at) is SlotInfoMisc { HideLegality: true } ? null : Analyze(save, at, pk).Valid;

    private static LegalityAnalysis Analyze(SaveFile save, SlotRef at, PKM pk) => new(pk, save.Personal, SlotAccess.GetStorageType(save, at));

    /// <summary>The type of a move that a Pokémon knows, which for Hidden Power depends on its IVs.</summary>
    public static int GetMoveType(PKM pk, ushort move) =>
        move == (int)PKHeX.Core.Move.HiddenPower && pk.Context != EntityContext.Gen8a && HiddenPower.TryGetTypeIndex(pk.HPType, out var hidden)
            ? hidden : MoveInfo.GetType(move, pk.Context);

    /// <summary>The same as PKHeX shows when the mouse rests on a slot.</summary>
    private static PokemonPreview Preview(SlotArgs args)
    {
        var session = Sessions.Get(args.Save);
        var save = session.Save;
        var pk = SlotAccess.Read(save, args.At);
        if (pk.Species == 0)
            throw new BridgeException("empty_slot", "There is no Pokémon in this slot.");
        session.Activate();

        var legality = Analyze(save, args.At, pk);
        var strings = GameInfo.Strings;
        List<PreviewMove> moves = [];
        Span<ushort> known = stackalloc ushort[4];
        pk.GetMoves(known);
        for (var i = 0; i < known.Length; i++)
        {
            if (known[i] == 0 || known[i] >= strings.Move.Count)
                continue;
            var type = GetMoveType(pk, known[i]);
            moves.Add(new PreviewMove(strings.Move[known[i]], strings.Types[type], type, legality.Info.Moves[i].Valid));
        }

        var judged = IsLegal(save, args.At, pk) is not null || args.At.Area == SlotAccess.Team;
        List<string> encounter = [];
        if (judged)
            LegalityFormatting.AddEncounterInfo(LegalityLocalizationContext.Create(legality), encounter);
        var details = ShowdownParsing.GetLocalizedPreviewText(pk, new BattleTemplateExportSettings(PreviewOrder));
        return new PokemonPreview(
            SlotAccess.Describe(args.At), Describe(save, args.At, pk), pk.Format > 2 ? pk.Ball.ToString() : null, Lines(details), moves,
            judged && !legality.Valid ? Lines(legality.Report()) : [], encounter, TypeInfo.Get(save, pk));
    }

    private static readonly BattleTemplateToken[] PreviewOrder =
    [
        BattleTemplateToken.HeldItem, BattleTemplateToken.Ability, BattleTemplateToken.Nature, BattleTemplateToken.TeraType,
        BattleTemplateToken.Friendship, BattleTemplateToken.IVs, BattleTemplateToken.EVs, BattleTemplateToken.AVs, BattleTemplateToken.GVs,
    ];

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
