using System.Diagnostics.CodeAnalysis;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Names what differs between two versions of a Pokémon in the same format.</summary>
internal static class Changes
{
    private const string None = "None";
    private static readonly string[] Stats = ["HP", "Attack", "Defense", "Speed", "Sp. Atk", "Sp. Def"];

    /// <summary>All differences, with what the user may miss first.</summary>
    public static IReadOnlyList<PokemonChange> Find(PKM before, PKM after, Lists lists)
    {
        List<PokemonChange> changes = [];
        void Add(string label, string from, string to, bool important = false)
        {
            if (from != to)
                changes.Add(new PokemonChange(label, from.Length == 0 ? None : from, to.Length == 0 ? None : to, important));
        }
        void AddNumber(string label, long from, long to, bool important = false) => Add(label, $"{from}", $"{to}", important);
        void AddBool(string label, bool from, bool to, bool important = false) => Add(label, from ? "Yes" : "No", to ? "Yes" : "No", important);
        var strings = GameInfo.Strings;
        var format = before.Format;

        Add("Species", strings.Species[before.Species], strings.Species[after.Species], important: true);
        AddBool("Shiny", before.IsShiny, after.IsShiny, important: before.IsShiny);
        AddMoves(before, after, changes);
        Add("Trainer", GetTrainer(before), GetTrainer(after), important: true);
        AddNumber("Level", before.CurrentLevel, after.CurrentLevel, important: true);
        Add("Form", GetForm(before), GetForm(after), important: before.Species == after.Species);
        Add("Nickname", before.Nickname, after.Nickname, important: before.IsNicknamed);
        if (before is IHomeTrack tracked && after is IHomeTrack tracker)
            Add("HOME tracker", $"{tracked.Tracker:X16}", $"{tracker.Tracker:X16}", important: true);

        AddBool("Egg", before.IsEgg, after.IsEgg);
        if (format >= 2)
            Add("Gender", GetGender(before.Gender), GetGender(after.Gender));
        if (format >= 3)
        {
            Add("Nature", GetNature(before.Nature), GetNature(after.Nature));
            if (format >= 8)
                Add("Nature for stats", GetNature(before.StatAlignment), GetNature(after.StatAlignment));
            Add("Ability", strings.Ability[before.Ability], strings.Ability[after.Ability]);
            if (before.Ability == after.Ability)
                Add("Ability slot", GetAbilitySlot(before), GetAbilitySlot(after));
        }
        if (format >= 2)
            Add("Held item", GetItem(before), GetItem(after));
        for (var i = 0; i < 6; i++)
            AddNumber($"{Stats[i]} IV", before.GetIV(i), after.GetIV(i));
        if (before is IHyperTrain hyper && after is IHyperTrain nowHyper)
        {
            for (var i = 0; i < 6; i++)
                AddBool($"{Stats[i]} hyper trained", hyper.IsHyperTrained(i), nowHyper.IsHyperTrained(i));
        }
        for (var i = 0; i < 6; i++)
            AddNumber($"{Stats[i]} EV", before.GetEV(i), after.GetEV(i));
        if (before is IAwakened awakened && after is IAwakened nowAwakened)
        {
            for (var i = 0; i < 6; i++)
                AddNumber($"{Stats[i]} AV", awakened.GetAV(i), nowAwakened.GetAV(i));
        }
        if (before is IGanbaru effort && after is IGanbaru nowEffort)
        {
            for (var i = 0; i < 6; i++)
                AddNumber($"{Stats[i]} effort level", effort.GetGV(i), nowEffort.GetGV(i));
        }

        AddOrigin(before, after, lists, Add);
        AddDetails(before, after, Add);
        AddRibbons(before, after, changes);
        if (changes.Count == 0)
            changes.Add(new PokemonChange("Hidden values", "Wrong", "Right"));
        return [.. changes.OrderByDescending(change => change.Important)]; // keeps the order otherwise
    }

    private delegate void Adder(string label, string from, string to, bool important = false);

    private static void AddOrigin(PKM before, PKM after, Lists lists, Adder add)
    {
        var format = before.Format;
        if (format >= 3)
        {
            add("Game", GetGame(before, lists), GetGame(after, lists));
            add("Ball", GetBall(before, lists), GetBall(after, lists));
            add("Fateful encounter", before.FatefulEncounter ? "Yes" : "No", after.FatefulEncounter ? "Yes" : "No");
            add("Language", PokemonEditor.Name(lists.Languages, before.Language), PokemonEditor.Name(lists.Languages, after.Language));
        }
        if (format >= 2)
        {
            add("Met at", GetPlace(before, egg: false, lists), GetPlace(after, egg: false, lists));
            add("Met at level", $"{before.MetLevel}", $"{after.MetLevel}");
        }
        if (format >= 4)
        {
            add("Met on", GetDate(before.MetDate), GetDate(after.MetDate));
            add("Egg received at", GetPlace(before, egg: true, lists), GetPlace(after, egg: true, lists));
            add("Egg received on", GetDate(before.EggMetDate), GetDate(after.EggMetDate));
        }
        if (before is IGroundTile ground && after is IGroundTile nowGround)
            add("Encounter", PokemonEditor.Name(lists.GroundTiles, (int)ground.GroundTile), PokemonEditor.Name(lists.GroundTiles, (int)nowGround.GroundTile));
        if (before is IObedienceLevel obedience && after is IObedienceLevel nowObedience)
            add("Obedience level", $"{obedience.ObedienceLevel}", $"{nowObedience.ObedienceLevel}");
        if (format >= 6)
            add("Latest other trainer", before.HandlingTrainerName, after.HandlingTrainerName);
        if (format >= 3)
            add("PID", $"{before.PID:X8}", $"{after.PID:X8}");
        if (format >= 6)
            add("Encryption constant", $"{before.EncryptionConstant:X8}", $"{after.EncryptionConstant:X8}");
        if (before is PK1 rate && after is PK1 nowRate)
            add("Catch rate or held item", $"{rate.CatchRate}", $"{nowRate.CatchRate}");
    }

    private static void AddDetails(PKM before, PKM after, Adder add)
    {
        add("PP Ups", $"{before.Move1_PPUps}, {before.Move2_PPUps}, {before.Move3_PPUps}, {before.Move4_PPUps}", $"{after.Move1_PPUps}, {after.Move2_PPUps}, {after.Move3_PPUps}, {after.Move4_PPUps}");
        if (before.Format >= 2)
        {
            add("Friendship", $"{before.OriginalTrainerFriendship}", $"{after.OriginalTrainerFriendship}");
            add("Pokérus", $"{before.PokerusStrain}/{before.PokerusDays}", $"{after.PokerusStrain}/{after.PokerusDays}");
        }
        if (before.Format >= 6)
        {
            add("Friendship with the other trainer", $"{before.HandlingTrainerFriendship}", $"{after.HandlingTrainerFriendship}");
            add("Relearn moves", GetMoves(before.RelearnMoves), GetMoves(after.RelearnMoves));
        }
        if (before is ITeraType tera && after is ITeraType nowTera)
            add("Tera type", PokemonEditor.GetTeraName(tera.TeraType), PokemonEditor.GetTeraName(nowTera.TeraType));
        if (before is IDynamaxLevel dynamax && after is IDynamaxLevel nowDynamax)
            add("Dynamax level", $"{dynamax.DynamaxLevel}", $"{nowDynamax.DynamaxLevel}");
        if (before is IGigantamax giga && after is IGigantamax nowGiga)
            add("Can Gigantamax", giga.CanGigantamax ? "Yes" : "No", nowGiga.CanGigantamax ? "Yes" : "No", giga.CanGigantamax);
        if (before is IAlpha alpha && after is IAlpha nowAlpha)
            add("Alpha", alpha.IsAlpha ? "Yes" : "No", nowAlpha.IsAlpha ? "Yes" : "No", alpha.IsAlpha);
        if (before is IScaledSize size && after is IScaledSize nowSize)
        {
            add("Height", $"{size.HeightScalar}", $"{nowSize.HeightScalar}");
            add("Weight", $"{size.WeightScalar}", $"{nowSize.WeightScalar}");
        }
        if (before is IScaledSize3 scale and not PA8 && after is IScaledSize3 nowScale)
            add("Scale", $"{scale.Scale}", $"{nowScale.Scale}");
        if (before is IContestStats contest && after is IContestStats nowContest)
            add("Contest values", GetContest(contest), GetContest(nowContest));
        if (before is IPlusRecord plus && after is IPlusRecord nowPlus && before.PersonalInfo is IPermitPlus permit)
            add("Plus moves", $"{CountPlus(plus, permit)}", $"{CountPlus(nowPlus, permit)}");
        if (before is ITechRecord record && after is ITechRecord nowRecord)
            add("Technical records", $"{CountRecords(record)}", $"{CountRecords(nowRecord)}");
        if (before is IShadowCapture shadow && after is IShadowCapture nowShadow)
            add("Shadow Pokémon", shadow.IsShadow ? "Yes" : "No", nowShadow.IsShadow ? "Yes" : "No", shadow.IsShadow);
    }

    // Moves

    /// <summary>The moves that it knows only before.</summary>
    public static List<ushort> GetLostMoves(PKM before, PKM after)
    {
        List<ushort> lost = [];
        for (var i = 0; i < 4; i++)
        {
            if (before.GetMove(i) is > 0 and var move && !after.HasMove(move))
                lost.Add(move);
        }
        return lost;
    }

    private static void AddMoves(PKM before, PKM after, List<PokemonChange> changes)
    {
        var (lost, gained) = (GetLostMoves(before, after), GetLostMoves(after, before));
        for (var i = 0; i < Math.Max(lost.Count, gained.Count); i++)
            changes.Add(new PokemonChange("Move", i < lost.Count ? GetMove(lost[i]) : None, i < gained.Count ? GetMove(gained[i]) : None, i < lost.Count));
    }

    private static string GetMove(ushort move) => GameInfo.Strings.Move[move];
    private static string GetMoves(IEnumerable<ushort> moves) => string.Join(", ", moves.Where(move => move != 0).Select(GetMove));

    // Ribbons

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The project keeps all of PKHeX.Core.")]
    public static List<RibbonInfo> GetRibbons(PKM pk) => RibbonInfo.GetRibbonInfo(pk);

    private static void AddRibbons(PKM before, PKM after, List<PokemonChange> changes)
    {
        var now = GetRibbons(after).ToDictionary(ribbon => ribbon.Name, GetCount);
        foreach (var ribbon in GetRibbons(before))
        {
            var (from, to) = (GetCount(ribbon), now.GetValueOrDefault(ribbon.Name));
            if (from != to)
                changes.Add(new PokemonChange(GameInfo.Strings.Ribbons.GetName(ribbon.Name), Write(ribbon, from), Write(ribbon, to), to < from));
        }

        static int GetCount(RibbonInfo ribbon) => ribbon.Type == RibbonValueType.Boolean ? ribbon.HasRibbon ? 1 : 0 : ribbon.RibbonCount;
        static string Write(RibbonInfo ribbon, int count) => ribbon.Type != RibbonValueType.Boolean ? $"{count}" : count > 0 ? "Yes" : "No";
    }

    // Names

    private static string GetTrainer(PKM pk) => $"{pk.OriginalTrainerName} ({pk.DisplayTID.ToString(pk.TrainerIDDisplayFormat == TrainerIDFormat.SixDigit ? "000000" : "00000")}{(pk.Format >= 3 ? $"/{pk.DisplaySID}" : "")})";
    private static string GetNature(Nature nature) => nature.IsFixed ? GameInfo.Strings.Natures[(int)nature] : $"#{(int)nature}";
    private static string GetGender(byte gender) => gender switch { 0 => "Male", 1 => "Female", _ => None };
    private static string GetAbilitySlot(PKM pk) => PokemonEditor.GetAbilityIndex(pk) switch { 0 => "First", 1 => "Second", _ => "Hidden" };
    private static string GetGame(PKM pk, Lists lists) => PokemonEditor.Name(lists.Get("games"), (int)pk.Version);
    private static string GetBall(PKM pk, Lists lists) => pk.Ball == 0 ? None : PokemonEditor.Name(lists.Balls, pk.Ball);
    private static string GetDate(DateOnly? date) => date?.ToString("yyyy-MM-dd") ?? None;
    private static string GetContest(IContestStats contest) =>
        $"{contest.ContestCool}/{contest.ContestBeauty}/{contest.ContestCute}/{contest.ContestSmart}/{contest.ContestTough}/{contest.ContestSheen}";

    private static string GetItem(PKM pk)
    {
        var items = GameInfo.Strings.GetItemStrings(pk.Context, pk.Version);
        return pk.HeldItem == 0 ? None : pk.HeldItem < items.Length ? items[pk.HeldItem] : $"#{pk.HeldItem}";
    }

    private static string GetForm(PKM pk)
    {
        var strings = GameInfo.Strings;
        var forms = FormConverter.GetFormList(pk.Species, strings.types, strings.forms, GameInfo.GenderSymbolUnicode, pk.Context);
        return pk.Form < forms.Length && forms[pk.Form].Length > 0 ? forms[pk.Form] : pk.Form == 0 ? "Normal" : $"#{pk.Form}";
    }

    private static string GetPlace(PKM pk, bool egg, Lists lists)
    {
        var place = egg ? pk.EggLocation : pk.MetLocation;
        if (place == 0 || (egg && place == LocationEdits.GetNoneLocation(pk)))
            return None;
        return PokemonEditor.Name(lists.Get(Lists.Locations(PokemonEditor.GetLocationVersion(pk), pk.Context, egg)), place);
    }

    private static int CountPlus(IPlusRecord plus, IPermitPlus permit) => Enumerable.Range(0, permit.PlusCountUsed).Count(plus.GetMovePlusFlag);
    private static int CountRecords(ITechRecord record) => Enumerable.Range(0, record.Permit.RecordCountUsed).Count(record.GetMoveRecordFlag);
}
