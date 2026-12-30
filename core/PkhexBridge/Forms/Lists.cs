using PKHeX.Core;

namespace PkhexBridge;

internal sealed record ListArgs(int Save, string List);
internal sealed record ListResult(IReadOnlyList<FormOption> Options);

/// <summary>The long lists to choose from, limited to what the open save supports. A name can have parameters after colons.</summary>
internal sealed class Lists(SaveFile save)
{
    private readonly FilteredGameDataSource _source = new(save, GameInfo.Sources);
    private readonly Dictionary<string, IReadOnlyList<ComboItem>> _lists = [];

    public static void Register(MethodTable methods) =>
        methods.Add("list.get", BridgeJson.Default.ListArgs, BridgeJson.Default.ResultListResult, (args, _) =>
            new ListResult([.. Sessions.Get(args.Save).Lists.Get(args.List).Select(item => new FormOption(item.Value, item.Text))]));

    public static MemoryStrings Memory { get; } = new(GameInfo.Strings);

    public IReadOnlyList<ComboItem> Languages => _source.Languages;
    public IReadOnlyList<ComboItem> Balls => _source.Balls;
    public IReadOnlyList<ComboItem> Natures => _source.Natures;
    public IReadOnlyList<ComboItem> GroundTiles => _source.G4GroundTiles;
    public IReadOnlyList<ComboItem> ConsoleRegions => _source.ConsoleRegions;
    public IReadOnlyList<ComboItem> GetAbilities(IPersonalAbility info) => _source.GetAbilityList(info);

    public IReadOnlyList<ComboItem> Get(string name)
    {
        if (!_lists.TryGetValue(name, out var list))
            _lists[name] = list = Create(name);
        return list;
    }

    public static string Locations(GameVersion version, EntityContext context, bool egg) =>
        $"locations:{(int)version}:{(int)context}:{(egg ? 1 : 0)}";

    public static string Regions(int country) => $"regions:{country}";

    /// <summary>The countries of the DS games, which have numbers of their own.</summary>
    public static string OldCountries(int generation) => $"oldCountries:{generation}";

    public static string OldRegions(int generation, int country) => $"oldRegions:{generation}:{country}";

    public static string MemoryArguments(MemoryArgType type, int generation) => $"memoryArguments:{(int)type}:{generation}";

    private IReadOnlyList<ComboItem> Create(string name)
    {
        var parts = name.Split(':');
        var numbers = new int[parts.Length - 1];
        for (var i = 0; i < numbers.Length; i++)
        {
            if (!int.TryParse(parts[i + 1], out numbers[i]))
                throw Unknown(name);
        }
        return (parts[0], numbers) switch
        {
            ("species", []) => _source.Species,
            ("allSpecies", []) => GameInfo.Sources.SpeciesDataSource,
            ("moves", []) => _source.Moves,
            ("relearnMoves", []) => _source.Relearn,
            ("items", []) => _source.Items,
            ("abilities", []) => _source.Abilities,
            ("games", []) => _source.Games,
            ("battleGames", []) => [new ComboItem("None", 0), .. _source.Games.Where(game => game.Value > 0)],
            ("locations", [var version, var context, var egg]) => GameInfo.GetLocationList((GameVersion)version, (EntityContext)context, egg != 0),
            ("countries", []) => Util.GetCountryRegionList("countries", GameInfo.CurrentLanguage),
            ("regions", [0]) => [new ComboItem("", 0)],
            ("regions", [> 0 and < 256 and var country]) => Util.GetCountryRegionList($"sr_{country:000}", GameInfo.CurrentLanguage),
            ("oldCountries", [(4 or 5) and var generation]) => Util.GetCountryRegionList($"gen{generation}_countries", GameInfo.CurrentLanguage),
            ("oldRegions", [(4 or 5) and var generation, >= 0 and < 256 and var country]) => GetOldRegions(generation, country),
            ("memories", []) => [.. Memory.Memory.Select(item => item with { Text = item.Value == 0 ? "None" : DescribeMemory(item.Text) })],
            ("memoryArguments", [var type, var generation]) => Memory.GetArgumentStrings((MemoryArgType)type, generation),
            ("ribbons", []) => Ribbons(),
            _ => throw Unknown(name),
        };
    }

    private static List<ComboItem> GetOldRegions(int generation, int country)
    {
        var regions = Util.GetCountryRegionList($"gen{generation}_sr_{country:000}", GameInfo.CurrentLanguage);
        return regions.Count > 0 ? regions : Util.GetCountryRegionList($"gen{generation}_sr_default", GameInfo.CurrentLanguage);
    }

    /// <summary>The sentences have gaps for names that are only known once a memory is chosen.</summary>
    private static string DescribeMemory(string text) =>
        text.Replace("{0}", "It").Replace("{1}", "the trainer").Replace("{2}", "…").Replace("{3}", "…").Replace("{4}", "…");

    private static List<ComboItem> Ribbons()
    {
        var names = GameInfo.Strings.Ribbons;
        return
        [
            new ComboItem("None", AffixedRibbon.None),
            .. Enumerable.Range(0, AffixedRibbon.Max + 1)
                .Select(i => new ComboItem(names.GetName($"Ribbon{(RibbonIndex)i}"), i))
                .OrderBy(item => item.Text, StringComparer.Ordinal),
        ];
    }

    private static BridgeException Unknown(string name) => new("unknown_list", $"There is no list named {name}.");
}
