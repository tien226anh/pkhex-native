using System.Text.Json;
using System.Text.RegularExpressions;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

public partial class PokemonEditorTests(ITestOutputHelper output)
{
    /// <summary>Every kind of save with boxes, which covers every Pokémon format.</summary>
    public static TheoryData<SaveFileType> AllTypes
    {
        get
        {
            var types = new TheoryData<SaveFileType>();
            foreach (var type in Blanks.Types)
            {
                if (SaveReader.Read(Blanks.Create(type), "main", SaveTypes.Get(type).Id).Opened!.Save.HasBox)
                    types.Add(type);
            }
            return types;
        }
    }

    internal static int OpenBlank(SaveFileType type) => Open(Blanks.Create(type), "main", SaveTypes.Get(type).Id);

    /// <summary>A new Pokémon that shows as many fields as possible.</summary>
    private static JsonElement Prepare(int save)
    {
        var state = Load(save);
        Set(save, "main", "species", (int)Species.Pikachu);
        Set(save, "main", "level", 20);
        for (var i = 0; i < 4; i++)
        {
            // Empty moves are moved to the end, so fill them all.
            var move = GetList(save, "moves")[i + 1];
            Set(save, "moves", $"move{i}", move);
            TrySet(save, "moves", $"relearn{i}", move);
        }
        foreach (var (page, field, value) in ((string, string, object)[])[("trainer", "ht", "Misty"), ("main", "pokerus", 1), ("met", "metAsEgg", true),
            ("main", "shadowId", 5), ("cosmetic", "leaf0", true), ("cosmetic", "leaf1", true), ("cosmetic", "leaf2", true), ("cosmetic", "leaf3", true),
            ("cosmetic", "leaf4", true), ("memories", "otMemory", 4), ("memories", "htMemory", 4), ("memories", "country0", 49), ("memories", "country1", 1), ("memories", "country2", 1), ("memories", "country3", 1), ("memories", "country4", 1), ("training", "secretUnlocked", true)])
        {
            if (Pages(state).Contains(page))
                TrySet(save, page, field, value); // fails when the format does not have it
        }
        return Page(save, "main");
    }

    internal static int[] GetList(int save, string list) =>
        [.. Ok(Call("list.get", JsonSerializer.Serialize(new { save, list }))).GetProperty("options").EnumerateArray().Select(option => option.GetProperty("value").GetInt32())];

    /// <summary>A value that differs from the current one and that the field accepts.</summary>
    internal static object? Different(int save, JsonElement field)
    {
        var value = field.TryGetProperty("value", out var v) ? v : default;
        switch (field.GetProperty("kind").GetString())
        {
            case "int":
                var max = field.GetProperty("max").GetInt64();
                return value.GetInt64() == max ? field.GetProperty("min").GetInt64() : max;
            case "text": return value.GetString() == "アイ" ? "ウエ" : Sessions.Get(save).Save is SAV1StadiumJ ? "アイ" : "Ab";
            case "hex": return (value.GetString()![0] == '1' ? '2' : '1') + value.GetString()![1..];
            case "bool": return !value.GetBoolean();
            case "date": return "2023-04-05";
            case "time": return "18:05:09";
            default:
                var options = field.TryGetProperty("list", out var list)
                    ? Ok(Call("list.get", JsonSerializer.Serialize(new { save, list = list.GetString() }))).GetProperty("options")
                    : field.GetProperty("options");
                return options.EnumerateArray().Select(option => option.GetProperty("value").GetInt32()).LastOrDefault(option => option != value.GetInt32(), value.GetInt32());
        }
    }

    [GeneratedRegex(@"^(record|bought|mastered|plus|regimen|special|byte|Ribbon)")]
    private static partial Regex Repeated();

    /// <summary>Fields that belong to the editor or that PKHeX corrects when the Pokémon is stored.</summary>
    private static readonly string[] NotStored = ["layerSpecies", "layerLanguage", "layerGeneration"];

    [Theory, MemberData(nameof(AllTypes))]
    public void Storing_and_deleting_leave_the_next_slot_alone(SaveFileType type)
    {
        var save = OpenBlank(type);
        for (var slot = 0; slot < 2; slot++)
        {
            Load(save, slot);
            Set(save, "main", "species", (int)Species.Pikachu + slot);
            Store(save);
        }
        var next = Load(save, 1).ToString();
        Load(save, 0);
        Set(save, "main", "level", 77);
        Store(save);
        Assert.Equal(next, Load(save, 1).ToString());
        if (Sessions.Get(save).Save.Generation > 2 && type != SaveFileType.LGPE) // these close the gap
        {
            Ok(Delete(save, 0, 0));
            Assert.Equal(next, Load(save, 1).ToString());
        }
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Every_field_can_be_changed_and_stays_changed_in_the_save(SaveFileType type)
    {
        var save = OpenBlank(type);
        Prepare(save);
        var stored = Store(save).GetProperty("pokemon");
        var problems = new List<string>();
        var count = 0;
        foreach (var page in Pages(stored))
        {
            var fields = Fields(Page(save, page)).Values.Where(field =>
                field.GetProperty("kind").GetString() != "info" && !field.GetProperty("disabled").GetBoolean()).ToList();
            // Ribbons and records are all alike, so the first and last few are enough.
            var repeated = fields.Where(field => Repeated().IsMatch(field.GetProperty("id").GetString()!)).ToList();
            foreach (var field in fields.Except(repeated).Concat(repeated.Take(3)).Concat(repeated.TakeLast(3)).Distinct())
            {
                var id = field.GetProperty("id").GetString()!;
                if (id == "version" && type is (SaveFileType.Colosseum or SaveFileType.XD))
                    continue; // "None" cannot be stored in these games
                var value = Different(save, field);
                var expected = JsonSerializer.SerializeToElement(value).ToString();
                if (expected == (field.TryGetProperty("value", out var before) ? before.ToString() : null))
                    continue; // only one option
                count++;
                Load(save);
                var reply = TrySet(save, page, id, value);
                if (reply.TryGetProperty("error", out var error))
                {
                    problems.Add($"{page}.{id} = {expected}: {error}");
                    continue;
                }
                var shown = Fields(reply.GetProperty("ok"));
                if (!shown.TryGetValue(id, out var now) || now.GetProperty("value").ToString() != expected)
                    problems.Add($"{page}.{id} = {expected}, but it shows {(shown.ContainsKey(id) ? Value(reply.GetProperty("ok"), id) : "nothing")}");
                else if (!NotStored.Contains(id))
                {
                    var storedReply = Call("pokemon.store", JsonSerializer.Serialize(new { save }));
                    if (storedReply.TryGetProperty("error", out var storeError))
                        problems.Add($"{page}.{id} = {expected}, store: {storeError}");
                    else
                    {
                        var again = Fields(Load(save, 0, page));
                        if (!again.TryGetValue(id, out var kept) || kept.GetProperty("value").ToString() != expected)
                            problems.Add($"{page}.{id} = {expected}, but the save has {(again.ContainsKey(id) ? kept.ToString() : "nothing")}");
                        if (reply.GetProperty("ok").GetProperty("dirty").GetBoolean())
                            Undo(save);
                    }
                }
            }
        }
        output.WriteLine($"{count} fields");
        Assert.True(problems.Count == 0, string.Join('\n', problems));
        Assert.True(count > 15);
        Close(save);
    }
}
