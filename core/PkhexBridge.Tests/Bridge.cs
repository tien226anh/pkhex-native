using System.Text.Json;
using System.Text.RegularExpressions;
using PkhexBridge;

// PKHeX keeps settings in static fields. The bridge takes care of that, but tests also use PKHeX directly.
[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

/// <summary>Calls the bridge the way the apps do.</summary>
internal static partial class Bridge
{
    public static JsonElement Call(string method, string json = "{}", byte[]? data = null) =>
        JsonDocument.Parse(Dispatcher.Call(method, json, data)).RootElement;

    public static JsonElement Ok(JsonElement result) =>
        result.TryGetProperty("ok", out var ok) ? ok : throw new Exception(result.ToString());

    public static string? ErrorCode(JsonElement result) => result.GetProperty("error").GetProperty("code").GetString();

    public static JsonElement TryOpen(byte[] data, string name = "main", string? choice = null, bool unsaved = false) =>
        Call("save.open", JsonSerializer.Serialize(new { name, choice, unsaved }), data);

    public static int Open(byte[] data, string name = "main", string? choice = null, bool unsaved = false) =>
        Ok(TryOpen(data, name, choice, unsaved)).GetProperty("save").GetProperty("save").GetInt32();

    public static JsonElement Info(int save) => Ok(Call("save.info", $$"""{"save":{{save}}}"""));
    public static JsonElement Undo(int save) => Ok(Call("save.undo", $$"""{"save":{{save}}}"""));
    public static JsonElement Redo(int save) => Ok(Call("save.redo", $$"""{"save":{{save}}}"""));
    public static JsonElement Close(int save) => Call("save.close", $$"""{"save":{{save}}}""");
    public static JsonElement Box(int save, int index) => Call("slots.box", $$"""{"save":{{save}},"index":{{index}}}""");
    public static JsonElement[] InBox(int save, int index) => Pokemon(Ok(Box(save, index)));
    /// <summary>The Pokémon in a box or another group of slots.</summary>
    public static JsonElement[] Pokemon(JsonElement group) =>
        [.. group.GetProperty("slots").EnumerateArray().Where(slot => slot.TryGetProperty("pokemon", out _)).Select(slot => slot.GetProperty("pokemon"))];
    public static SlotRef At(int box, int slot) => new("box", box, slot);
    public static SlotRef Party(int slot) => new("party", 0, slot);
    public static JsonElement Delete(int save, int box, int slot) => Delete(save, At(box, slot));
    public static JsonElement Delete(int save, SlotRef at) => Call("slots.delete", Json(new { save, at }));
    public static JsonElement TryMove(int save, SlotRef from, SlotRef to, bool copy = false, bool overwrite = false) =>
        Call("slots.move", Json(new { save, from, to, copy, overwrite }));
    public static SlotRef MoveTo(int save, SlotRef from, SlotRef to, bool copy = false, bool overwrite = false) =>
        Ok(TryMove(save, from, to, copy, overwrite)).GetProperty("at").Deserialize<SlotRef>(JsonSerializerOptions.Web)!;

    public static string Json(object value) => JsonSerializer.Serialize(value, JsonSerializerOptions.Web);

    public static JsonElement Load(int save, int slot = 0, string page = "main") => Load(save, At(0, slot), page);
    public static JsonElement Load(int save, SlotRef at, string page = "main") => Ok(Call("pokemon.load", Json(new { save, at, page })));
    public static JsonElement Page(int save, string page) => Ok(Call("pokemon.page", JsonSerializer.Serialize(new { save, page })));
    public static JsonElement TrySet(int save, string page, string field, object? value) =>
        Part(Call("pokemon.set", JsonSerializer.Serialize(new { save, page = PageOf(page, field), open = page, field, value })), "pokemon");

    /// <summary>The most important fields of the first three pages are on the card.</summary>
    private static string PageOf(string page, string field) => OnCard(page).IsMatch(field) ? "card" : page;

    private static Regex OnCard(string page) => page switch
    {
        "main" => MainOnCard(),
        "stats" => StatsOnCard(),
        "moves" => MovesOnCard(),
        _ => Nothing(),
    };

    [GeneratedRegex("^(species|nickname|level|nature|ability|item)$")]
    private static partial Regex MainOnCard();
    [GeneratedRegex(@"^(evTotal|(total|iv|ev|av|gv)\..*)$")]
    private static partial Regex StatsOnCard();
    [GeneratedRegex(@"^move\d$")]
    private static partial Regex MovesOnCard();
    [GeneratedRegex("(?!)")]
    private static partial Regex Nothing();

    /// <summary>One part of a result that has several.</summary>
    public static JsonElement Part(JsonElement result, string name) =>
        result.TryGetProperty("ok", out var ok) ? JsonSerializer.SerializeToElement(new { ok = ok.GetProperty(name) }) : result;
    public static JsonElement Set(int save, string page, string field, object? value) => Ok(TrySet(save, page, field, value));
    public static JsonElement Act(int save, string page, string action) =>
        Ok(Call("pokemon.action", JsonSerializer.Serialize(new { save, page, open = page, action }))).GetProperty("pokemon");

    /// <summary>All fields of the page in an editor state, including those in tables. For a Pokémon also those on the card.</summary>
    public static Dictionary<string, JsonElement> Fields(JsonElement state)
    {
        var fields = new Dictionary<string, JsonElement>();
        var open = state.TryGetProperty("page", out var shown) && shown.ValueKind != JsonValueKind.Null ? shown.GetProperty("id").GetString()! : null;
        if (open is not null)
            Add(shown, _ => true);
        if (state.TryGetProperty("card", out var card))
            Add(card, id => open is null || OnCard(open).IsMatch(id));

        void Add(JsonElement page, Func<string, bool> isWanted)
        {
            foreach (var field in page.GetProperty("sections").EnumerateArray().SelectMany(section => section.GetProperty("fields").EnumerateArray()
                .Concat(section.TryGetProperty("table", out var table)
                    ? table.GetProperty("rows").EnumerateArray().SelectMany(row => row.GetProperty("cells").EnumerateArray()).Where(cell => cell.ValueKind != JsonValueKind.Null)
                    : [])))
            {
                if (isWanted(field.GetProperty("id").GetString()!))
                    fields.Add(field.GetProperty("id").GetString()!, WithOptions(field, page));
            }
        }
        return fields;
    }

    /// <summary>Puts the options that fields of a page share into the field.</summary>
    private static JsonElement WithOptions(JsonElement field, JsonElement page)
    {
        if (!field.TryGetProperty("list", out var list) || !page.TryGetProperty("lists", out var lists) || !lists.TryGetProperty(list.GetString()!, out var options))
            return field;
        var copy = System.Text.Json.Nodes.JsonObject.Create(field)!;
        copy.Remove("list");
        copy["options"] = System.Text.Json.Nodes.JsonNode.Parse(options.GetRawText());
        return JsonSerializer.SerializeToElement(copy);
    }

    public static JsonElement? Action(JsonElement state, string id)
    {
        foreach (var section in state.GetProperty("page").GetProperty("sections").EnumerateArray())
        {
            foreach (var action in section.GetProperty("actions").EnumerateArray())
            {
                if (action.GetProperty("id").GetString() == id)
                    return action;
            }
        }
        return null;
    }

    public static string? Value(JsonElement state, string field) => Fields(state)[field].TryGetProperty("value", out var value) ? value.ToString() : null;

    public static string[] Pages(JsonElement state) => [.. state.GetProperty("pages").EnumerateArray().Select(page => page.GetProperty("id").GetString()!)];

    public static (byte[] Data, int Version) Export(int save, string name = "main")
    {
        var reply = Ok(Call("save.export", JsonSerializer.Serialize(new { save, name })));
        return (Take(reply), reply.GetProperty("version").GetInt32());
    }

    /// <summary>The binary part of a result.</summary>
    public static byte[] Take(JsonElement reply)
    {
        var buffer = new byte[reply.GetProperty("length").GetInt32()];
        Xunit.Assert.Equal(buffer.Length, Blobs.Take(reply.GetProperty("blob").GetInt32(), buffer));
        return buffer;
    }

    public static bool Dirty(JsonElement info) => info.GetProperty("dirty").GetBoolean();
}
