using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using Xunit;
using static Bridge;

/// <summary>What the bridge adds so that the app can show Pokémon and editors at a glance.</summary>
public class LookTests
{
    private static JsonElement Field(JsonElement state, string id) => state.GetProperty("page").GetProperty("sections").EnumerateArray()
        .SelectMany(section => section.GetProperty("fields").EnumerateArray()).Single(field => field.GetProperty("id").GetString() == id);

    private static List<JsonElement> Items(JsonElement array) => [.. array.EnumerateArray()];

    [Theory]
    [MemberData(nameof(PokemonEditorTests.AllTypes), MemberType = typeof(PokemonEditorTests))]
    public void Every_format_tells_picture_and_types(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        Load(save);
        var state = Set(save, "main", "species", (int)Species.Magikarp);
        Assert.Equal("129", state.GetProperty("sprite").GetString()!.TrimEnd('s')); // the first one can be shiny
        Assert.Equal([(int)MoveType.Water], Items(state.GetProperty("types")).Select(t => t.GetProperty("id").GetInt32()));
        Assert.Equal("Water", state.GetProperty("types")[0].GetProperty("name").GetString());

        state = Set(save, "main", "species", (int)Species.Gengar);
        Assert.Equal(["Ghost", "Poison"], Items(state.GetProperty("types")).Select(t => t.GetProperty("name").GetString()!));
        Close(save);
    }

    [Theory]
    [MemberData(nameof(PokemonEditorTests.AllTypes), MemberType = typeof(PokemonEditorTests))]
    public void Totals_are_known_right_after_storing(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        Load(save);
        Set(save, "main", "species", (int)Species.Magikarp);
        CheckTotals(save);
        Store(save);
        CheckTotals(save); // the editor stays open
        Load(save);
        CheckTotals(save);
        Close(save);
    }

    /// <summary>What an empty slot offers at first has stats too.</summary>
    [Theory]
    [MemberData(nameof(PokemonEditorTests.AllTypes), MemberType = typeof(PokemonEditorTests))]
    public void Totals_are_known_before_any_change(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        if (Load(save).GetProperty("speciesId").GetInt32() != 0)
            CheckTotals(save);
        Close(save);
    }

    private static void CheckTotals(int save)
    {
        var rows = Items(Page(save, "stats").GetProperty("page").GetProperty("sections")[0].GetProperty("table").GetProperty("rows"));
        Assert.All(rows, row => Assert.NotEqual("0", row.GetProperty("cells")[0].GetProperty("value").GetString()));
    }

    [Fact]
    public void Problems_are_counted_and_gender_is_told()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.B2W2);
        Load(save, slot: 7);
        var state = Set(save, "main", "species", (int)Species.Jynx);
        Assert.Equal("Female", state.GetProperty("gender").GetString());
        Assert.False(state.GetProperty("legal").GetBoolean());
        Assert.True(state.GetProperty("problems").GetInt32() > 0);
        Set(save, "main", "species", (int)Species.Starmie);
        Assert.False(Page(save, "main").TryGetProperty("gender", out var none) && none.ValueKind != JsonValueKind.Null);

        Ok(Call("pokemon.store", JsonSerializer.Serialize(new { save, page = "main" })));
        var preview = Ok(Call("slots.preview", JsonSerializer.Serialize(new { save, at = new { area = "box", group = 0, slot = 7 } })));
        Assert.Equal(["Water", "Psychic"], Items(preview.GetProperty("types")).Select(t => t.GetProperty("name").GetString()!));
        Close(save);
    }

    [Fact]
    public void Stats_have_a_scale_and_show_what_the_nature_does()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.B2W2);
        Load(save);
        Set(save, "main", "species", (int)Species.Volcarona);
        Set(save, "main", "nature", (int)Nature.Timid);
        Set(save, "stats", "ev.spe", 252);
        var page = Page(save, "stats").GetProperty("page");
        var rows = Items(page.GetProperty("sections")[0].GetProperty("table").GetProperty("rows"));
        var total = rows.Select(row => row.GetProperty("cells")[0]).ToList();
        Assert.All(total, cell => Assert.StartsWith("total.", cell.GetProperty("id").GetString()));
        Assert.All(total, cell => Assert.True(cell.GetProperty("max").GetInt64() >= int.Parse(cell.GetProperty("value").GetString()!)));
        Assert.Equal([null, "down", null, null, null, "up"], rows.Select(row => row.TryGetProperty("trend", out var trend) ? trend.GetString() : null));

        var evs = Items(page.GetProperty("sections")).SelectMany(section => Items(section.GetProperty("fields"))).Single(field => field.GetProperty("id").GetString() == "evTotal");
        Assert.Equal(("252", 510), (evs.GetProperty("value").GetString(), evs.GetProperty("max").GetInt32()));
        Close(save);
    }

    [Fact]
    public void Moves_items_and_balls_have_pictures()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.B2W2);
        Load(save);
        Set(save, "main", "species", (int)Species.Volcarona);
        Set(save, "main", "item", 234);
        Set(save, "moves", "move0", (int)Move.FieryDance);
        var rows = Items(Page(save, "moves").GetProperty("page").GetProperty("sections")[0].GetProperty("table").GetProperty("rows"));
        Assert.Equal("type/09", rows[0].GetProperty("picture").GetString());
        Assert.False(rows[1].TryGetProperty("picture", out var picture) && picture.ValueKind != JsonValueKind.Null);
        Assert.Equal("item/234", Field(Page(save, "main"), "item").GetProperty("picture").GetString());
        Set(save, "met", "ball", (int)Ball.Ultra);
        Assert.Equal("ball/2", Field(Page(save, "met"), "ball").GetProperty("picture").GetString());
        Close(save);
    }

    [Fact]
    public void Every_editor_is_explained_and_grouped()
    {
        foreach (var editor in SaveEditors.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(editor.About), editor.Id);
            Assert.True(editor.About.Length <= 48, $"{editor.Id}: too long for a line on a phone");
            Assert.False(string.IsNullOrWhiteSpace(editor.Icon), editor.Id);
        }
        var save = PokemonEditorTests.OpenBlank(SaveFileType.B2W2);
        var editors = Items(Ok(Call("save.editors", JsonSerializer.Serialize(new { save }))).GetProperty("editors"));
        Assert.All(editors, editor => Assert.All(["group", "about", "icon"], name => Assert.NotEqual("", editor.GetProperty(name).GetString())));
        // Groups are not torn apart.
        var groups = editors.Select(editor => editor.GetProperty("group").GetString()).ToList();
        Assert.Equal(groups.Distinct().Count(), groups.Where((group, i) => i == 0 || groups[i - 1] != group).Count());
        Close(save);
    }
}
