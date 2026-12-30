using System.Text.Json;
using System.Text.RegularExpressions;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

public partial class FormTests
{
    public static TheoryData<SaveFileType> AllTypes => [.. Blanks.Types];

    private static SaveFile Data(int save) => Sessions.Get(save).Save;
    private static JsonElement[] Items(JsonElement list) => [.. list.EnumerateArray()];
    private static string Text(JsonElement json, string property) => json.GetProperty(property).GetString()!;

    internal static JsonElement TryOpenForm(int save, string editor) => Call("form.open", Json(new { save, editor }));
    internal static JsonElement OpenForm(int save, string editor) => Ok(TryOpenForm(save, editor));
    internal static JsonElement FormPage(int save, string page, string search = "", int limit = 100) => Ok(Call("form.page", Json(new { save, page, search, limit })));
    internal static JsonElement TryPut(int save, string page, string field, object? value, string search = "") => Call("form.set", Json(new { save, page, field, value, search }));
    internal static JsonElement Put(int save, string page, string field, object? value, string search = "") => Ok(TryPut(save, page, field, value, search));
    internal static JsonElement Do(int save, string page, string action) => Ok(Call("form.action", Json(new { save, page, action })));
    internal static JsonElement TryImport(int save, string page, string action, byte[] data, string name = "file") => Call("form.import", Json(new { save, page, action, name }), data);
    internal static JsonElement Commit(int save) => Ok(Call("form.commit", Json(new { save })));
    internal static void Cancel(int save) => Ok(Call("form.cancel", Json(new { save })));
    internal static (byte[] Data, string Name) ExportFile(int save, string page, string action)
    {
        var file = Ok(Call("form.export", Json(new { save, page, action })));
        return (Take(file), Text(file, "name"));
    }

    private static string[] Editors(int save) => [.. Items(Ok(Call("save.editors", Json(new { save }))).GetProperty("editors")).Select(editor => Text(editor, "id"))];

    /// <summary>Writes the save to a file and opens that.</summary>
    internal static int Reopen(int save, SaveFileType type)
    {
        var data = Export(save).Data;
        Close(save);
        return Open(data, "main", SaveTypes.Get(type).Id);
    }

    // What PKHeX shows for a save of each type, worked out by hand from ToggleViewMisc in SAVEditor.cs.
    private const string Gen4 = "trainer items pokedex flags gifts giftRibbons mail daycare chatter blocks boxLayout misc korean geonet";
    private const string Gen5 = "trainer items pokedex flags gifts mail daycare chatter blocks boxLayout misc downloads globalLink unityTower";
    private const string Gen6 = "trainer items pokedex flags gifts daycare blocks boxLayout hallOfFame pokePuffs photo linkData superTraining passersby oPowers";
    private const string Gen7 = "trainer items pokedex flags gifts daycare blocks boxLayout hallOfFame pokeBeans cells festivalPlaza";
    private const string Hoenn = "trainer items pokedex flags giftRibbons mail daycare blocks boxLayout hallOfFame misc clock roamer secretBase";

    [Theory]
    [InlineData(SaveFileType.RBY, "trainer items pokedex flags blocks hallOfFame")]
    [InlineData(SaveFileType.GSC, "trainer items pokedex flags mail daycare blocks boxLayout clock")]
    [InlineData(SaveFileType.RS, Hoenn)]
    [InlineData(SaveFileType.Emerald, Hoenn)]
    [InlineData(SaveFileType.FRLG, "trainer items pokedex flags giftRibbons mail daycare blocks boxLayout hallOfFame misc roamer")]
    [InlineData(SaveFileType.DP, Gen4 + " honeyTree underground")]
    [InlineData(SaveFileType.Pt, Gen4 + " honeyTree underground downloads")]
    [InlineData(SaveFileType.HGSS, Gen4 + " apricorns pokeathlon safariZone downloads")]
    [InlineData(SaveFileType.BW, Gen5)]
    [InlineData(SaveFileType.B2W2, Gen5 + " joinAvenue medals")]
    [InlineData(SaveFileType.XY, Gen6 + " berryField friendSafari roamer")]
    [InlineData(SaveFileType.AO, Gen6 + " pokeblocks secretBase")]
    [InlineData(SaveFileType.AODemo, "trainer items flags blocks")]
    [InlineData(SaveFileType.SM, Gen7)]
    [InlineData(SaveFileType.USUM, Gen7)]
    [InlineData(SaveFileType.LGPE, "trainer items pokedex flags gifts blocks")]
    [InlineData(SaveFileType.SWSH, "trainer items pokedex blocks boxLayout raids raids1 raids2")]
    [InlineData(SaveFileType.BDSP, "trainer items pokedex flags daycare blocks boxLayout misc underground sealStickers poffins")]
    [InlineData(SaveFileType.LA, "trainer items pokedex blocks boxLayout")]
    [InlineData(SaveFileType.SV, "trainer items pokedex blocks boxLayout raids raids1 raids2 raids7 fashion")]
    [InlineData(SaveFileType.ZA, "trainer items pokedex flags blocks boxLayout fashion donuts")]
    [InlineData(SaveFileType.Colosseum, "trainer items giftRibbons daycare blocks boxLayout")]
    [InlineData(SaveFileType.XD, "trainer items giftRibbons daycare blocks boxLayout")]
    [InlineData(SaveFileType.RSBox, "blocks boxLayout wallpaper")]
    [InlineData(SaveFileType.BattleRevolution, "trainer blocks boxLayout battlePasses gear")]
    [InlineData(SaveFileType.Ranch, "")]
    [InlineData(SaveFileType.Stadium1J, "blocks otherSlots")]
    [InlineData(SaveFileType.Stadium1, "blocks otherSlots")]
    [InlineData(SaveFileType.Stadium2, "mail blocks boxLayout otherSlots")]
    [InlineData(SaveFileType.Bulk3, "")]
    [InlineData(SaveFileType.Bulk4, "")]
    [InlineData(SaveFileType.Bulk7, "")]
    public void Every_save_offers_the_editors_of_PKHeX(SaveFileType type, string expected)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries).Order(), SaveEditors.GetOffered(Data(save)).Select(editor => editor.Id).Order());
        Close(save);
    }

    /// <summary>Fields that only belong to the editor.</summary>
    [GeneratedRegex("^(amount|type|flag|value|custom|number|numberReceived|add|dataOnly|with[A-Z].*)$")]
    private static partial Regex ViewOnly();

    private static string? ValueOf(JsonElement field) => field.TryGetProperty("value", out var value) ? value.ToString() : null;

    /// <summary>All tabs, some pages that these link to, and some pages that those link to.</summary>
    private static List<string> PagesOf(int save, JsonElement state)
    {
        List<string> pages = [];
        foreach (var tab in Items(state.GetProperty("pages")).Select(page => Text(page, "id")))
            Add(tab, depth: 0);
        return pages;

        void Add(string page, int depth)
        {
            if (pages.Contains(page))
                return;
            pages.Add(page);
            if (depth == 2)
                return;
            var links = Fields(FormPage(save, page)).Values.Where(field => Text(field, "kind") == "page").Select(field => Text(field, "id")).ToList();
            foreach (var link in links.Count <= 4 ? links : [links[0], links[1], links[^2], links[^1]])
                Add(link, depth + 1);
        }
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Every_field_can_be_changed_and_stays_changed_in_the_file(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var problems = new List<string>();
        foreach (var editor in Editors(save).Where(id => id != "blocks"))
        {
            save = AddParty(save);
            var expected = new Dictionary<string, Dictionary<string, string?>>();
            var pages = PagesOf(save, OpenForm(save, editor));
            foreach (var page in pages)
            {
                var seen = new HashSet<string>();
                var fields = Fields(FormPage(save, page));
                // A change can bring new fields.
                while (fields.Keys.FirstOrDefault(name => !seen.Contains(name)) is { } id)
                {
                    seen.Add(id);
                    var field = fields[id];
                    var kind = Text(field, "kind");
                    if (kind is "info" or "page" or "picture" || field.GetProperty("disabled").GetBoolean() || ViewOnly().IsMatch(id))
                        continue;
                    var value = PokemonEditorTests.Different(save, field);
                    var result = TryPut(save, page, id, value);
                    if (result.TryGetProperty("error", out var error))
                        problems.Add($"{editor} {page} {id} = {value}: {error}");
                    else if ((fields = Fields(Ok(result))).TryGetValue(id, out var after) && !Same(ValueOf(after), value) && id != "move")
                        problems.Add($"{editor} {page} {id}: set {value}, shown {ValueOf(after)}");
                }
            }
            foreach (var page in pages)
                expected[page] = Fields(FormPage(save, page)).Where(field => !ViewOnly().IsMatch(field.Key)).ToDictionary(field => field.Key, field => ValueOf(field.Value));
            var before = Info(save).GetProperty("canUndo").GetBoolean();
            Assert.True(Commit(save).GetProperty("canUndo").GetBoolean() || !before);

            save = Reopen(save, type);
            OpenForm(save, editor);
            foreach (var page in pages)
            {
                var stored = Fields(FormPage(save, page));
                foreach (var (id, value) in expected[page])
                {
                    if (!stored.TryGetValue(id, out var field) || ValueOf(field) != value)
                        problems.Add($"{editor} {page} {id}: was {value}, in the file {(stored.ContainsKey(id) ? ValueOf(field) : "missing")}");
                }
            }
            Cancel(save);
        }
        Close(save);
        Assert.True(problems.Count == 0, string.Join('\n', problems.Take(60)));
    }

    private static bool Same(string? shown, object? value) => string.Equals(shown, Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);

    /// <summary>Some editors show more when there are Pokémon in the party.</summary>
    private static int AddParty(int save)
    {
        if (!Data(save).HasParty || Data(save).PartyCount > 0)
            return save;
        for (var i = 0; i < 2; i++)
        {
            var at = Data(save).HasBox ? At(0, i) : Party(i);
            Load(save, at);
            Set(save, "main", "species", (int)Species.Pikachu + i);
            Set(save, "main", "level", 20);
            Store(save);
            if (Data(save).HasBox)
                TryMove(save, at, Party(i), copy: true);
        }
        return save;
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Every_action_works_and_cancelling_changes_nothing(SaveFileType type)
    {
        var save = AddParty(PokemonEditorTests.OpenBlank(type));
        var (before, version) = Export(save);
        foreach (var editor in Editors(save))
        {
            foreach (var page in PagesOf(save, OpenForm(save, editor)))
            {
                foreach (var section in Items(FormPage(save, page).GetProperty("page").GetProperty("sections")))
                {
                    foreach (var action in Items(section.GetProperty("actions")).Where(action => !action.GetProperty("disabled").GetBoolean()))
                    {
                        var id = Text(action, "id");
                        var file = action.TryGetProperty("file", out var kind) ? kind.GetString() : null;
                        // Garbage must be refused with an explanation.
                        var method = file switch { null => "form.action", "import" or "picture" or "colorPicture" => "form.import", _ => "form.export" };
                        object args = file is "picture" or "colorPicture" ? new { save, page, action = id, name = "x.png", width = 1, height = 1 } : new { save, page, action = id, name = "x" };
                        var result = Call(method, Json(args), [1]);
                        if (result.TryGetProperty("error", out var error))
                            Assert.True(error.GetProperty("code").GetString() != "internal", $"{editor} {page} {id}: {error}");
                        else if (method == "form.export")
                            Take(Ok(result));
                    }
                }
            }
            Cancel(save);
        }
        var (after, sameVersion) = Export(save);
        Assert.Equal(version, sameVersion);
        Assert.True(before.AsSpan().SequenceEqual(after));
        Close(save);
    }

    /// <param name="missing">The keys of blocks that only updates of the game add.</param>
    [Theory]
    [InlineData(SaveFileType.SWSH, "raids raids1 raids2", new uint[0])]
    [InlineData(SaveFileType.SWSH, "raids raids1", new[] { 0x3C9366F0u })]
    [InlineData(SaveFileType.SWSH, "raids", new[] { 0x3C9366F0u, 0x3F936BA9u })]
    [InlineData(SaveFileType.SV, "raids raids1 raids2 raids7", new uint[0])]
    [InlineData(SaveFileType.SV, "raids raids1 raids7", new[] { 0x66A33824u })]
    [InlineData(SaveFileType.SV, "raids raids7", new[] { 0x66A33824u, 0x100B93DAu })]
    public void Raids_depend_on_the_revision(SaveFileType type, string expected, uint[] missing)
    {
        var all = (ISCBlockArray)Data(PokemonEditorTests.OpenBlank(type));
        var save = Open(SwishCrypto.Encrypt([.. all.AllBlocks.Where(block => !missing.Contains(block.Key))]), "main", SaveTypes.Get(type).Id);
        Assert.Equal(expected.Split(' '), SaveEditors.GetOffered(Data(save)).Select(editor => editor.Id).Where(id => id.StartsWith("raids")));
        Close(save);
    }

    [Fact]
    public void Some_editors_depend_on_the_version()
    {
        string[] All(SaveFile save) => [.. SaveEditors.GetOffered(save).Select(editor => editor.Id)];
        var gold = Data(PokemonEditorTests.OpenBlank(SaveFileType.GSC));
        gold.Version = GameVersion.GD;
        Assert.DoesNotContain("misc", All(gold));
        gold.Version = GameVersion.C;
        Assert.Contains("misc", All(gold));
        var legends = (SAV9ZA)Data(PokemonEditorTests.OpenBlank(SaveFileType.ZA));
        var revision = legends.Accessor.GetBlock(SaveBlockAccessor9ZA.KSaveRevision);
        revision.SetValue(0ul);
        Assert.DoesNotContain("donuts", All(legends));
        revision.SetValue(1ul);
        Assert.Contains("donuts", All(legends));
    }

    [Fact]
    public void What_the_app_lacks_is_listed()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.XY);
        var list = Ok(Call("save.editors", Json(new { save })));
        var later = Items(list.GetProperty("later")).Select(title => title.GetString()).ToList();
        Assert.Contains("Berry Field", later);
        Assert.DoesNotContain("Box Layout", later); // the Boxes screen has it
        Assert.Equal("unknown_editor", ErrorCode(TryOpenForm(save, "berryField")));
        Close(save);
    }

    [Fact]
    public void An_editor_is_one_step_to_undo()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        var before = Export(save).Data;
        OpenForm(save, "trainer");
        Put(save, "main", "ot", "Ada");
        Assert.True(Dirty(Put(save, "main", "money", 1234)));
        Assert.Equal(before, Export(save).Data); // nothing is in the save yet
        Assert.True(Dirty(Commit(save)));
        Assert.Equal("no_editor", ErrorCode(Call("form.page", Json(new { save }))));
        Assert.Equal(("Ada", 1234u), (Data(save).OT, Data(save).Money));
        Undo(save);
        Assert.Equal(before, Export(save).Data);
        Redo(save);
        Assert.Equal("Ada", Data(save).OT);
        Close(save);
    }

    [Fact]
    public void An_editor_that_changed_nothing_leaves_no_step_to_undo()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "flags");
        Assert.False(Dirty(Put(save, "main", "flag", 7))); // only chooses which flag to show
        Assert.False(Dirty(Commit(save)));
        Close(save);
    }

    [Fact]
    public void An_editor_does_not_overwrite_newer_changes()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "trainer");
        Put(save, "main", "ot", "Ada");
        Load(save);
        Set(save, "main", "species", (int)Species.Pikachu);
        Store(save);
        Assert.Equal("save_changed", ErrorCode(Call("form.commit", Json(new { save }))));
        Assert.Single(InBox(save, 0));
        Close(save);
    }

    [Fact]
    public void The_recovery_copy_has_the_open_editor()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "trainer");
        Put(save, "main", "ot", "Ada");
        var copy = Open(Export(save, includeEditor: true).Data, "main", SaveTypes.Get(SaveFileType.Emerald).Id);
        Assert.Equal("Ada", Data(copy).OT);
        Assert.NotEqual("Ada", Data(save).OT);
        Put(save, "main", "money", 5); // the editor goes on
        Commit(save);
        Assert.Equal(5u, Data(save).Money);
        Close(copy);
        Close(save);
    }

    [Fact]
    public void Lists_can_be_searched_and_shortened()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "flags");
        var known = new EventWorkspace<IEventFlag37, ushort>((SAV3)Data(save), GameVersion.E).Labels.Flag;
        var page = FormPage(save, "main", limit: 5);
        Assert.Equal(known.Count, page.GetProperty("page").GetProperty("found").GetInt32());
        Assert.Equal(5, Fields(page).Keys.Count(id => id.StartsWith("flag") && id != "flag"));
        var name = known[^1].Name;
        Assert.Contains($"flag{known[^1].Index}", Fields(FormPage(save, "main", name.ToUpperInvariant(), 5)).Keys);
        Assert.Equal(0, FormPage(save, "main", "nothing has this name").GetProperty("page").GetProperty("found").GetInt32());
        Close(save);
    }

    private static string AllText(JsonElement state) => state.GetProperty("page").GetProperty("sections").ToString();

    [Theory]
    [InlineData(SaveFileType.Emerald)]
    [InlineData(SaveFileType.GSC)]
    [InlineData(SaveFileType.B2W2)]
    [InlineData(SaveFileType.USUM)]
    public void Flags_of_two_saves_can_be_compared(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var old = Export(save).Data;
        OpenForm(save, "flags");
        Put(save, "main", "flag", 21);
        Put(save, "main", "custom", true);
        Put(save, "values", "value", 9);
        Put(save, "values", "custom", 77);
        var compared = Ok(TryImport(save, "compare", "compare", old, "old.sav"));
        var text = AllText(compared);
        Assert.Contains("0021", text);
        Assert.Matches("0009.*0 → 77", text.Replace("\\u2192", "→"));
        Close(save);
    }

    [Fact]
    public void Only_saves_of_the_same_game_can_be_compared()
    {
        var save = Open(Blanks.Create(SaveFileType.BW));
        OpenForm(save, "flags");
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, "compare", "compare", Blanks.Create(SaveFileType.B2W2))));
        Assert.Equal("unrecognized_save", ErrorCode(TryImport(save, "compare", "compare", [1, 2, 3])));
        Assert.False(Dirty(Ok(TryImport(save, "compare", "compare", Blanks.Create(SaveFileType.BW)))));
        Close(save);
    }

    // Gifts

    private static DataMysteryGift Gift(SaveFile save, int id)
    {
        switch (save)
        {
            case SAV4:
                var card = new PCD { CardID = id };
                card.Gift.CardType = (byte)GiftType4.Item;
                card.Gift.ItemID = id;
                card.CardTitle = $"Gift {id}";
                System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(card.Data[0x14C..], 0xFFFF); // for all games
                return card;
            case SAV5:
                return new PGF { CardID = id, CardType = 2, ItemID = id, CardTitle = $"Gift {id}" };
            case SAV6:
                return new WC6 { CardID = id, CardType = 1, ItemID = id, CardTitle = $"Gift {id}", RestrictVersion = 0xF, Date = new DateOnly(2014, 5, 6) };
            default:
                return new WC7 { CardID = id, CardType = 1, ItemID = id, CardTitle = $"Gift {id}", RestrictVersion = 0xF };
        }
    }

    [Theory]
    [InlineData(SaveFileType.B2W2)]
    [InlineData(SaveFileType.XY)]
    [InlineData(SaveFileType.USUM)]
    public void Gifts_can_be_imported_moved_exported_and_deleted(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        OpenForm(save, "gifts");
        foreach (var id in (int[])[11, 12, 13])
            Ok(TryImport(save, "main", "import", Gift(Data(save), id).Write().ToArray()));
        Assert.Contains("received12", Fields(FormPage(save, "received")).Keys);
        Put(save, "gift:0", "move", 2); // 13, 12, 11
        Put(save, "gift:1", "used", true);
        Assert.Equal(Gift(Data(save), 13).Write().ToArray(), ExportFile(save, "gift:0", "export").Data);
        var picture = ExportFile(save, "gift:0", "exportQr");
        Assert.EndsWith(".png", picture.Name);
        var (pixels, width, height) = Png.Read(picture.Data);
        Assert.Equal("invalid_value", ErrorCode(Call("form.import", Json(new { save, page = "main", action = "importQr", width = 10, height = 10 }), new byte[100])));
        Ok(Call("form.import", Json(new { save, page = "main", action = "importQr", width, height }), pixels));
        Assert.Contains("0013", Value(FormPage(save, "gift:3"), "move") is "3" ? AllText(FormPage(save, "gift:3")) : "");
        Do(save, "gift:3", "delete");
        Do(save, "gift:0", "delete"); // 12, 11
        Commit(save);
        save = Reopen(save, type);

        var album = ((IMysteryGiftStorageProvider)Data(save)).MysteryGiftStorage;
        Assert.Equal([12, 11, 0], Enumerable.Range(0, 3).Select(i => album.GetMysteryGift(i).CardID));
        Assert.True(album.GetMysteryGift(0).GiftUsed);
        Assert.False(album.GetMysteryGift(1).GiftUsed);
        var flags = (IMysteryGiftFlags)album;
        Assert.Equal([11, 12, 13], Enumerable.Range(1, 100).Where(flags.GetMysteryGiftReceivedFlag));
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.DP)]
    [InlineData(SaveFileType.HGSS)]
    public void Generation_4_gifts_go_where_they_belong(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        OpenForm(save, "gifts");
        // Three places for cards. Then only the gifts without their cards fit.
        foreach (var id in (int[])[11, 12, 13, 14])
            Ok(TryImport(save, "main", "import", Gift(Data(save), id).Write().ToArray()));
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, "gift:8", "import", [1, 2, 3])));
        Do(save, "gift:8", "delete");
        Commit(save);
        save = Reopen(save, type);
        var album = ((IMysteryGiftStorageProvider)Data(save)).MysteryGiftStorage;
        Assert.Equal([12, 13, 0], Enumerable.Range(8, 3).Select(i => album.GetMysteryGift(i).CardID));
        Assert.Equal(14, ((PGT)album.GetMysteryGift(0)).ItemID);
        if (Data(save) is SAV4HGSS hgss)
            Assert.True(hgss.LockCapsuleSlot.IsEmpty);
        Close(save);
    }

    // Mail

    [Theory]
    [InlineData(SaveFileType.GSC)]
    [InlineData(SaveFileType.Stadium2)]
    [InlineData(SaveFileType.RS)]
    public void Mail_can_be_swapped_and_deleted(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var kind = type == SaveFileType.RS ? 121 : 0xB5;
        OpenForm(save, "mail");
        for (var i = 0; i < 2; i++)
        {
            Put(save, $"mail:{i}", "type", kind);
            Put(save, $"mail:{i}", "author", i == 0 ? "Ann" : "Bob");
            Put(save, $"mail:{i}", "tid", 100 + i);
        }
        Do(save, "mail:0", "down");
        Assert.Equal(("Bob", "101"), (Value(FormPage(save, "mail:0"), "author"), Value(FormPage(save, "mail:0"), "tid")));
        Do(save, "mail:0", "delete");
        Commit(save);
        save = Reopen(save, type);
        OpenForm(save, "mail");
        Assert.Equal("0", Value(FormPage(save, "mail:0"), "type"));
        Assert.Equal("Ann", Value(FormPage(save, "mail:1"), "author"));
        Close(save);
    }

    [Fact]
    public void Deleting_mail_can_take_it_from_its_Pokemon()
    {
        var save = AddParty(PokemonEditorTests.OpenBlank(SaveFileType.Pt));
        Load(save, Party(1));
        Set(save, "main", "item", 137);
        Store(save);
        OpenForm(save, "mail");
        Put(save, "mail:1", "type", 255);
        Assert.Contains("holds mail that is empty", AllText(FormPage(save, "main")));
        Put(save, "mail:1", "type", 0);
        Assert.DoesNotContain("holds mail that is empty", AllText(FormPage(save, "main")));
        Do(save, "mail:1", "deleteHeld");
        Commit(save);
        Assert.Equal(0, Data(save).GetPartySlotAtIndex(1).HeldItem);
        Assert.True(Data(save).GetPartySlotAtIndex(1).ChecksumValid);
        Assert.Equal((int)Species.Raichu, Data(save).GetPartySlotAtIndex(1).Species);
        Close(save);
    }

    // Chatter

    [Theory]
    [InlineData(SaveFileType.DP)]
    [InlineData(SaveFileType.BW)]
    public void Recordings_can_be_exchanged(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        OpenForm(save, "chatter");
        byte[] recording = [.. Enumerable.Range(0, 1000).Select(i => (byte)(i * 7))];
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, "main", "import", new byte[999])));
        Assert.Equal("True", Value(Ok(TryImport(save, "main", "import", recording)), "initialized"));
        Assert.Equal(recording, ExportFile(save, "main", "exportPcm").Data);
        var (wav, name) = ExportFile(save, "main", "exportWav");
        Assert.Equal(44 + 8000, ExportFile(save, "main", "play").Data.Length);
        Assert.Equal(("Recording.wav", 2044), (name, wav.Length));
        Assert.Equal([0x70, 0x00], wav[46..48]); // 07: first the lower half
        Commit(save);
        save = Reopen(save, type);
        IChatter chatter = Data(save) is SAV4 sinnoh ? sinnoh.Chatter : ((SAV5)Data(save)).Chatter;
        Assert.Equal(recording, chatter.Recording);
        Close(save);
    }

    // Blocks

    [Theory, MemberData(nameof(AllTypes))]
    public void Block_data_can_be_changed(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        if (!Editors(save).Contains("blocks"))
            return;
        var problems = new List<string>();
        var state = OpenForm(save, "blocks");
        var count = 0;
        foreach (var page in (string[])["main", .. Fields(FormPage(save, "main", limit: 10_000)).Values.Where(field => Text(field, "kind") == "page").Select(field => Text(field, "id"))])
        {
            var reply = Call("form.page", Json(new { save, page, limit = 1000 }));
            if (reply.TryGetProperty("error", out var error))
            {
                problems.Add($"{page}: {error}");
                continue;
            }
            foreach (var (id, field) in Fields(Ok(reply)).Where(field => Text(field.Value, "kind") is not ("info" or "page") && !field.Value.GetProperty("disabled").GetBoolean()).Take(5))
            {
                var value = Text(field, "kind") == "text" ? ValueOf(field) : PokemonEditorTests.Different(save, field);
                var result = Call("form.set", Json(new { save, page, field = id, value, limit = 1000 }));
                count++;
                if (result.TryGetProperty("error", out error) && error.GetProperty("code").GetString() == "internal")
                    problems.Add($"{page} {id} = {value}: {error}");
            }
        }
        Assert.True(count > 0 || type is SaveFileType.RSBox, "Nothing could be changed.");
        Close(save);
        Assert.True(problems.Count == 0, string.Join('\n', problems.Take(60)));
    }

    [Fact]
    public void A_named_block_can_be_exchanged()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.XY);
        OpenForm(save, "blocks");
        var block = Fields(FormPage(save, "main", "Status")).Keys.Single(id => id == "block:Status");
        var (data, name) = ExportFile(save, block, "export");
        Assert.EndsWith(".bin", name);
        data[4] ^= 0xFF;
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, block, "import", data[1..])));
        Ok(TryImport(save, block, "import", data));
        Commit(save);
        save = Reopen(save, SaveFileType.XY);
        Assert.Equal(data, ((SAV6XY)Data(save)).Status.Data.ToArray());
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.SWSH)]
    [InlineData(SaveFileType.LA)]
    [InlineData(SaveFileType.SV)]
    [InlineData(SaveFileType.ZA)]
    public void Blocks_with_keys_can_be_exchanged_and_compared(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var old = Export(save).Data;
        var block = ((ISCBlockArray)Data(save)).AllBlocks.First(block => block.Type == SCTypeCode.UInt32);
        var page = $"block:{block.Key:X8}";
        OpenForm(save, "blocks");
        Put(save, page, "value", 123456);
        var (zip, _) = ExportFile(save, "files", "exportZip");
        var (raw, _) = ExportFile(save, "files", "exportRaw");
        Assert.True(raw.Length > 1000);
        Put(save, page, "value", 5);
        Assert.Contains("blocks were imported.", Text(Ok(TryImport(save, "files", "importZip", zip)), "message"));
        Assert.Equal("123456", Value(FormPage(save, page), "value"));
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, "files", "importZip", [1, 2, 3])));
        Assert.Contains("123456", AllText(Ok(TryImport(save, "compare", "compare", old))));
        Commit(save);
        save = Reopen(save, type);
        Assert.Equal(123456u, ((ISCBlockArray)Data(save)).Accessor.GetBlock(block.Key).GetValue());
        Close(save);
    }
}
