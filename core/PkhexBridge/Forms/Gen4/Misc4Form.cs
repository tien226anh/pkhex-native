using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Everything in generation 4 without an editor of its own, from SAV_Misc4.cs.</summary>
internal sealed partial class Misc4Form : SaveForm
{
    private const int MaxCount = 9999;
    private const int MaxWalkerCount = 9_999_999;

    /// <summary>The first event flag for places to fly to.</summary>
    private const int FlyFlag = 2480;

    /// <summary>The flags after <see cref="FlyFlag"/>, and the locations they are for.</summary>
    private static readonly (byte[] Flags, byte[] Locations) SinnohPlaces = (
        [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 67, 68],
        [1, 2, 3, 4, 5, 82, 83, 6, 7, 8, 9, 10, 11, 12, 13, 14, 54, 81, 55, 15]);

    private static readonly (byte[] Flags, byte[] Locations) JohtoPlaces = (
        [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 27, 30, 33, 35],
        [138, 139, 140, 141, 142, 143, 144, 145, 146, 147, 148, 126, 127, 128, 129, 130, 131, 132, 133, 134, 135, 136, 137, 229, 227, 221, 225]);

    private static readonly IReadOnlyList<ComboItem> Maps = FormBuilder.Items("Johto", "Johto, expanded", "Johto and Kanto");

    private readonly SAV4 _save;
    private readonly Record4 _records;

    public Misc4Form(SAV4 save)
    {
        _save = save;
        _records = save.Records;
        List<PageInfo> pages = [new(Main, "Main")];
        if (save is SAV4Sinnoh)
            pages.AddRange([new("poketch", "Pokétch"), new("poffins", "Poffins")]);
        else
            pages.AddRange([new("walker", "Pokéwalker"), new("phone", "Pokégear")]);
        pages.AddRange([new("frontier", save is SAV4DP ? "Battle Tower" : "Battle Frontier"), new("seals", "Seals"),
            new("accessories", "Accessories"), new("backdrops", "Backdrops"), new("records", "Records")]);
        Pages = pages;
    }

    public override IReadOnlyList<PageInfo> Pages { get; }

    /// <summary>Reading the records decrypts them in the save.</summary>
    public override void Finish() => _records.EndAccess();

    public override void Add(FormBuilder form, string page)
    {
        switch (page.Split(':')[0], _save)
        {
            case (Main, _):
                AddMain(form);
                break;
            case ("poketch", SAV4Sinnoh sinnoh):
                AddPoketch(form, sinnoh);
                break;
            case ("poffins", SAV4Sinnoh sinnoh):
                AddPoffins(form, sinnoh);
                break;
            case ("poffin", SAV4Sinnoh sinnoh):
                AddPoffin(form, sinnoh, GetNumber(page, new PoffinCase4(sinnoh).Poffins.Length));
                break;
            case ("walker", SAV4HGSS johto):
                AddWalker(form, johto);
                break;
            case ("phone", SAV4HGSS johto):
                AddPhone(form, johto);
                break;
            case ("frontier", _):
                AddFrontier(form);
                break;
            case ("facility", not SAV4DP):
                AddFacility(form, GetNumber(page, FacilityTitles.Length));
                break;
            case ("hall", not SAV4DP):
                AddHallRanks(form, GetNumber(page, Modes.Length));
                break;
            case ("hallRecords", not SAV4DP):
                AddHallRecords(form);
                break;
            case ("seals", _):
                AddSeals(form);
                break;
            case ("accessories", _):
                AddAccessories(form);
                break;
            case ("backdrops", _):
                AddBackdrops(form);
                break;
            case ("records", _):
                AddRecords(form);
                break;
            default:
                throw NoPage();
        }
    }

    private void AddMain(FormBuilder form)
    {
        var fields = form.Section("",
            form.Int("coins", "Coins", _save.Coin, 0, _save.MaxCoins, coins => _save.Coin = (uint)coins),
            form.Int("bp", "Battle Points", _save.BP, 0, MaxCount, points => _save.BP = (int)points)).Fields;
        if (_save is SAV4HGSS johto)
        {
            fields.Add(form.Int("athletePoints", "Athlete Points", johto.Pokeathlon.Points, 0, Pokeathlon4.MaxPoints, points => johto.Pokeathlon.Points = (uint)points));
            fields.Add(form.Choice("map", "Map", (int)johto.MapUnlockState, Maps, map => johto.MapUnlockState = (MapUnlockState4)map));
        }

        var (flags, locations) = _save is SAV4Sinnoh ? SinnohPlaces : JohtoPlaces;
        form.Section("Places to fly to", [.. flags.Select((flag, i) =>
            form.Bool($"fly{i}", GameInfo.Strings.Gen4.Met0[locations[i]], _save.GetEventFlag(FlyFlag + flag), on => _save.SetEventFlag(FlyFlag + flag, on)))])
            .Actions.Add(form.Action("flyAll", "All places", () =>
            {
                foreach (var flag in flags)
                    _save.SetEventFlag(FlyFlag + flag, true);
            }));
    }

    private static void AddWalker(FormBuilder form, SAV4HGSS save)
    {
        form.Section("",
            form.Int("watts", "Watts", save.PokewalkerWatts, 0, MaxWalkerCount, watts => save.PokewalkerWatts = (uint)watts),
            form.Int("steps", "Steps", save.PokewalkerSteps, 0, MaxWalkerCount, steps => save.PokewalkerSteps = (uint)steps));

        var courses = new bool[SAV4HGSS.PokewalkerCourseFlagCount];
        save.GetPokewalkerCoursesUnlocked(courses);
        form.Section("Courses", [.. GameInfo.Strings.walkercourses.Select((name, i) => form.Bool($"course{i}", name, courses[i], on =>
        {
            courses[i] = on;
            save.SetPokewalkerCoursesUnlocked(courses);
        }))]).Actions.Add(form.Action("courseAll", "All courses", save.PokewalkerCoursesUnlockAll));
    }

    private static readonly IReadOnlyList<ComboItem> Callers =
        [.. Enum.GetValues<PokegearNumber>().Select(caller => new ComboItem(caller.ToString().Replace('_', ' '), (int)caller)).OrderBy(item => item.Value)];

    private static void AddPhone(FormBuilder form, SAV4HGSS save)
    {
        var section = form.Section("Phone numbers, in order");
        section.Actions.Add(form.Action("phoneAll", "Add everyone", save.PokeGearUnlockAllCallers, "Replace the list with everyone who gives a number?"));
        section.Actions.Add(form.Action("phoneFriends", "Only without trainers", save.PokeGearUnlockAllCallersNoTrainers, "Replace the list with everyone who is not a trainer to battle?"));
        section.Actions.Add(form.Action("phoneNone", "Delete all", () => save.PokeGearClearAllCallers(), "Delete all phone numbers?"));
        var numbers = save.GetPokeGearRoloDex().ToArray();
        form.AddList(form.Section(), "caller", [.. numbers.Where(number => number != PokegearNumber.None).Select(number => (int)number)], numbers.Length, (int)PokegearNumber.None, Callers, chosen =>
        {
            save.PokeGearClearAllCallers();
            var list = save.GetPokeGearRoloDex();
            for (var i = 0; i < chosen.Length; i++)
                list[i] = (PokegearNumber)chosen[i];
        }, isUnique: true);
    }

    /// <summary>The names that PKHeX has for some of the records of HeartGold and SoulSilver.</summary>
    private static readonly Dictionary<int, string> RecordNames = Enum.GetValues<Record4.Record4HGSSIndex>()
        .Where(record => record != Record4.Record4HGSSIndex.FirstU16)
        .ToDictionary(record => (int)record, record => string.Concat(record.ToString().Select((letter, i) => i > 0 && char.IsUpper(letter) ? $" {char.ToLowerInvariant(letter)}" : $"{letter}")));

    private void AddRecords(FormBuilder form)
    {
        var fields = form.Section("Records").Fields;
        foreach (var index in form.Find(Enumerable.Range(0, _records.Record32 + Record4.Record16), GetName))
        {
            var small = index - _records.Record32;
            fields.Add(small < 0
                ? form.Int($"record{index}", GetName(index), _records.GetRecord32(index), 0, _records.GetMax32(index), value => _records.SetRecord32(index, (uint)value))
                : form.Int($"record{index}", GetName(index), _records.GetRecord16(small), 0, _records.GetMax16(small), value => _records.SetRecord16(small, (ushort)value)));
        }

        string GetName(int index) => index == _records.ScoreIndex ? "Score" : _save is SAV4HGSS && RecordNames.TryGetValue(index, out var name) ? name : $"Record {index + 1}";
    }
}
