using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>What matters about a Pokémon is on one page, and the rest in sections.</summary>
public class CardTests
{
    public static TheoryData<SaveFileType> AllTypes => [.. Blanks.Types];

    private static SaveFile Data(int save) => Sessions.Get(save).Save;
    private static SlotRef First(int save) => Data(save).HasBox ? At(0, 0) : Party(0);
    private static IEnumerable<JsonElement> Items(JsonElement list) => list.EnumerateArray();

    private static JsonElement OpenPikachu(SaveFileType type, out int save, string page = "")
    {
        save = PokemonEditorTests.OpenBlank(type);
        Load(save, First(save));
        Set(save, "main", "species", (int)Species.Pikachu);
        return Load(save, First(save), page);
    }

    private static List<string> Ids(JsonElement page) =>
    [
        .. Items(page.GetProperty("sections")).SelectMany(section => Items(section.GetProperty("fields"))
            .Concat(section.TryGetProperty("table", out var table) ? Items(table.GetProperty("rows")).SelectMany(row => Items(row.GetProperty("cells"))).Where(cell => cell.ValueKind != JsonValueKind.Null) : []))
            .Select(field => field.GetProperty("id").GetString()!),
    ];

    [Theory, MemberData(nameof(AllTypes))]
    public void The_card_has_what_the_game_has(SaveFileType type)
    {
        var state = OpenPikachu(type, out var save);
        Assert.False(state.TryGetProperty("page", out var page) && page.ValueKind != JsonValueKind.Null); // no section is open
        var ids = Ids(state.GetProperty("card"));
        Assert.Contains("nickname", ids);
        Assert.Contains("level", ids);
        Assert.Contains("species", ids);
        var pk = Data(save).HasBox ? Data(save).GetBoxSlotAtIndex(0, 0) : Data(save).GetPartySlotAtIndex(0);
        Assert.Equal(pk.Format >= 3, ids.Contains("nature"));
        Assert.Equal(pk.Format >= 3, ids.Contains("ability"));
        Assert.Equal(pk.Format >= 2 && pk is not (PB7 or PA8) && type != SaveFileType.Bulk7, ids.Contains("item"));
        Assert.Equal(pk.Format == 1 ? 5 : 6, ids.Count(id => id.StartsWith("total.")));
        Assert.Equal(pk.Format == 1 ? 5 : 6, ids.Count(id => id.StartsWith("iv.")));
        Assert.Equal(pk.Format == 1 ? 5 : 6, ids.Count(id => id.StartsWith(pk is IAwakened ? "av." : "ev.")));
        Assert.Equal(pk is IGanbaru ? 6 : 0, ids.Count(id => id.StartsWith("gv.")));
        Assert.Equal(["move0", "move1", "move2", "move3"], ids.Where(id => id.StartsWith("move")));
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Every_section_says_what_is_in_it_and_repeats_nothing(SaveFileType type)
    {
        var state = OpenPikachu(type, out var save);
        var card = Ids(state.GetProperty("card"));
        foreach (var info in Items(state.GetProperty("pages")).Where(info => !info.TryGetProperty("parent", out var parent) || parent.ValueKind == JsonValueKind.Null))
        {
            var id = info.GetProperty("id").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(info.GetProperty("summary").GetString()), id);
            Assert.Empty(Ids(Page(save, id).GetProperty("page")).Intersect(card));
        }
        Close(save);
    }

    [Fact]
    public void Summaries_tell_the_values()
    {
        var state = OpenPikachu(SaveFileType.B2W2, out var save);
        Set(save, "met", "metLevel", 5);
        Set(save, "met", "ball", 4);
        Set(save, "trainer", "ot", "Ash");
        state = Set(save, "trainer", "tid", 345);
        string Summary(string id) => Items(state.GetProperty("pages")).Single(page => page.GetProperty("id").GetString() == id).GetProperty("summary").GetString()!;
        Assert.EndsWith("level 5, Poké Ball", Summary("met"));
        Assert.Equal("Ash, 00345", Summary("trainer"));
        Assert.StartsWith("No ribbons", Summary("cosmetic"));
        Assert.Contains("friendship", Summary("main"));
        Close(save);
    }

    [Fact]
    public void The_first_problem_comes_with_its_solution()
    {
        var save = PokemonRulesTests.OpenSample(GameVersion.B2);
        Assert.True(Load(save).GetProperty("legal").GetBoolean());
        var state = Set(save, "moves", "move1", (int)Move.Spore);
        var issue = state.GetProperty("issue");
        Assert.Contains("Move", issue.GetProperty("text").GetString());
        var fix = issue.GetProperty("fix");
        Assert.Equal("suggestMoves", fix.GetProperty("id").GetString());
        var text = issue.GetProperty("text").GetString();
        var question = fix.GetProperty("confirm").GetString()!;
        state = Act(save, "card", "suggestMoves");
        // What it said is what it did.
        Assert.All(Enumerable.Range(0, 4), i => Assert.Contains(Data(save).GetBoxSlotAtIndex(0, 0).GetMove(i) is var move and > 0 ? GameInfo.Strings.Move[move] : "", question));
        Assert.False(state.TryGetProperty("issue", out var next) && next.ValueKind != JsonValueKind.Null && next.GetProperty("text").GetString() == text);
        Close(save);
    }

    [Fact]
    public void A_problem_without_a_solution_has_no_button()
    {
        var save = PokemonRulesTests.OpenSample(GameVersion.B2);
        var state = Load(save);
        foreach (var stat in (string[])["hp", "atk", "def"])
            state = Set(save, "stats", $"ev.{stat}", 252);
        var issue = state.GetProperty("issue");
        Assert.False(issue.TryGetProperty("fix", out var fix) && fix.ValueKind != JsonValueKind.Null, issue.ToString());
        Close(save);
    }

    [Fact]
    public void Boxes_say_how_many_Pokemon_they_have()
    {
        foreach (var type in Blanks.Types)
        {
            var save = PokemonEditorTests.OpenBlank(type);
            if (Data(save).HasBox)
            {
                var before = Items(Ok(Call("boxes.layout", Json(new { save }))).GetProperty("boxes")).Select(box => box.GetProperty("count").GetInt32()).ToList();
                Load(save, 0);
                Set(save, "main", "species", (int)Species.Pikachu);
                var after = Items(Ok(Call("boxes.layout", Json(new { save }))).GetProperty("boxes")).Select(box => box.GetProperty("count").GetInt32()).ToList();
                Assert.All(before, count => Assert.Equal(0, count));
                Assert.Equal((type, 1, 1), (type, after[0], after.Sum()));
            }
            Close(save);
        }
    }
}
