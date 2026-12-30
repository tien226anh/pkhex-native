using System.Buffers.Binary;
using System.IO.Compression;
using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;
using static FormTests;

/// <summary>The editors that only generations 4 and 5 and Battle Revolution have.</summary>
public class Gen45FormTests
{
    private static SaveFile Data(int save) => Sessions.Get(save).Save;

    private static int OpenEditor(SaveFileType type, string editor)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        OpenForm(save, editor);
        return save;
    }

    /// <summary>Puts the changes in the save, and opens the same editor for the file of it.</summary>
    private static int Again(int save, SaveFileType type, string editor)
    {
        Commit(save);
        save = Reopen(save, type);
        OpenForm(save, editor);
        return save;
    }

    private static string Display(int save, string page, string field) => Fields(FormPage(save, page))[field].GetProperty("display").GetString()!;

    private static string TextOf(int save, string page) => FormPage(save, page).GetProperty("page").GetProperty("sections").ToString();

    /// <summary>The size of a picture, and the colour of one of its pixels.</summary>
    private static (int Width, int Height, int Color) Look(byte[] png, int x, int y)
    {
        var (width, height) = (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
        using var lines = new ZLibStream(new MemoryStream(png, 41, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(33))), CompressionMode.Decompress);
        using var pixels = new MemoryStream();
        lines.CopyTo(pixels);
        var at = (y * (1 + (width * 4))) + 1 + (x * 4);
        var data = pixels.ToArray();
        return (width, height, (data[at] << 16) | (data[at + 1] << 8) | data[at + 2]);
    }

    private static (int Width, int Height, int Color) Look(int save, string page, string field, int x, int y) =>
        Look(Convert.FromBase64String(Value(FormPage(save, page), field)!), x, y);

    private static JsonElement TryImportPicture(int save, string page, string action, byte[] pixels, int width, int height) =>
        Call("form.import", Json(new { save, page, action, name = "", width, height }), pixels);

    // Generation 4

    [Fact]
    public void The_Pokedex_of_generation_4_knows_forms_and_genders()
    {
        const string page = "species:201"; // Unown
        var save = OpenEditor(SaveFileType.Pt, "pokedex");
        Put(save, page, "seen", true);
        Put(save, "species:25", "caught", true);
        Assert.Equal("True", Value(FormPage(save, "species:25"), "seen"));
        var forms = Fields(FormPage(save, page)).Keys.Count(id => id.StartsWith("form"));
        Assert.True(forms > 1);
        for (var i = 1; i < forms; i++)
            Put(save, page, "form1", -1);
        Assert.Equal("invalid_value", ErrorCode(TryPut(save, page, "form0", -1)));
        Put(save, page, "form0", 3);
        Put(save, page, "add", 5);

        save = Again(save, SaveFileType.Pt, "pokedex");
        Assert.Equal(("3", "5"), (Value(FormPage(save, page), "form0"), Value(FormPage(save, page), "form1")));
        Assert.Equal([3, 5], ((SAV4)Data(save)).Dex.GetForms(201).Where(form => form != byte.MaxValue).Select(form => (int)form));
        Put(save, page, "seen", false);
        Assert.DoesNotContain("form0", Fields(FormPage(save, page)).Keys);
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.DP)]
    [InlineData(SaveFileType.Pt)]
    [InlineData(SaveFileType.HGSS)]
    public void The_version_of_the_Pokedex_is_kept(SaveFileType type)
    {
        var save = OpenEditor(type, "pokedex");
        var modes = Fields(FormPage(save, "main"))["mode"].GetProperty("options").GetArrayLength();
        for (var mode = 0; mode < modes; mode++)
        {
            Put(save, "main", "mode", mode);
            save = Again(save, type, "pokedex");
            Assert.Equal($"{mode}", Value(FormPage(save, "main"), "mode"));
        }
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.Pt)]
    [InlineData(SaveFileType.HGSS)]
    public void Ranks_of_the_Battle_Castle_do_not_touch_each_other(SaveFileType type)
    {
        const string page = "facility:3";
        var save = OpenEditor(type, "misc");
        var ids = Fields(FormPage(save, page)).Keys.Where(id => id.StartsWith("rank")).ToList();
        Assert.Equal(0, ids.Count % 3);
        foreach (var id in ids.AsEnumerable().Reverse())
            Put(save, page, id, 2);
        save = Again(save, type, "misc");
        Assert.All(ids, id => Assert.Equal("2", Value(FormPage(save, page), id)));
        Close(save);
    }

    [Fact]
    public void The_Dot_Artist_can_be_drawn_on_and_replaced()
    {
        const int width = 24, height = 20, scale = 8;
        var save = OpenEditor(SaveFileType.DP, "misc");
        Assert.Equal((width * scale, height * scale, 0xF8F8F8), Look(save, "poketch", "dots", 0, 0));
        void Tap(int x, int y) => Put(save, "poketch", "dots", (((y * scale) + 5) * width * scale) + (x * scale) + 3);
        Tap(23, 19);
        Tap(23, 19);
        Tap(0, 19);
        Assert.Equal(0x585858, Look(save, "poketch", "dots", 191, 159).Color);
        Assert.Equal(0xA8A8A8, Look(save, "poketch", "dots", 0, 159).Color);
        Assert.Equal(0xF8F8F8, Look(save, "poketch", "dots", 8, 159).Color);
        Assert.Equal("invalid_value", ErrorCode(TryPut(save, "poketch", "dots", width * height * scale * scale)));

        // A picture replaces what was drawn.
        var pixels = Enumerable.Range(0, width * height).Select(i => (byte)(i % width < 12 ? 255 : 0)).ToArray();
        Assert.Equal("invalid_value", ErrorCode(TryImportPicture(save, "poketch", "dotsImport", pixels, height, width)));
        Ok(TryImportPicture(save, "poketch", "dotsImport", pixels, width, height));
        save = Again(save, SaveFileType.DP, "misc");
        Assert.Equal((0xF8F8F8, 0x080808), (Look(save, "poketch", "dots", 0, 159).Color, Look(save, "poketch", "dots", 191, 159).Color));
        Close(save);
    }

    [Fact]
    public void Records_stay_encrypted_in_the_file()
    {
        var save = OpenEditor(SaveFileType.HGSS, "misc");
        var id = Fields(FormPage(save, "records")).Keys.First(id => id.StartsWith("record"));
        Put(save, "records", id, 123);
        Commit(save);
        OpenForm(save, "misc");
        Assert.Equal("123", Value(FormPage(save, "records"), id));
        Commit(save); // reads only, which must not leave them open
        save = Reopen(save, SaveFileType.HGSS);
        OpenForm(save, "misc");
        Assert.Equal("123", Value(FormPage(save, "records"), id));
        Close(save);
    }

    [Fact]
    public void Objects_can_be_placed_in_the_Safari_Zone()
    {
        const string page = "self:0";
        const int scale = 16;
        var save = OpenEditor(SaveFileType.HGSS, "safariZone");
        Do(save, page, "clear");
        var map = ((SAV4HGSS)Data(save)).Safari.Self.Configurations[0].Map;
        var (width, _, _) = Look(save, page, "picture", 0, 0);
        var world = width / scale;
        var free = Enumerable.Range(0, world * world).First(i => SafariZoneMap4.IsPlaceable(map, i % world, i / world));
        void Tap() => Put(save, page, "picture", (((free / world * scale) + 1) * width) + (free % world * scale) + 1);
        Tap();
        Tap(); // says what is there
        var fields = Fields(FormPage(save, page));
        Assert.Equal(($"{free % world}", $"{free / world}"), (fields["x0"].GetProperty("value").ToString(), fields["z0"].GetProperty("value").ToString()));
        Assert.DoesNotContain("x1", fields.Keys);
        var (data, _) = ExportFile(save, page, "export");
        Ok(TryImport(save, "self:1", "import", data));
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, "self:1", "import", data[1..])));

        save = Again(save, SaveFileType.HGSS, "safariZone");
        var set = ((SAV4HGSS)Data(save)).Safari.Self;
        Assert.Equal((1, 1), (set.Configurations[0].Count, set.Configurations[1].Count));
        Close(save);
    }

    [Fact]
    public void Poffins_and_seals_can_all_be_filled()
    {
        var save = OpenEditor(SaveFileType.Pt, "misc");
        Do(save, "poffins", "poffinAll");
        Put(save, "poffin:0", "stat0", 7);
        Do(save, "poffin:1", "delete");
        Do(save, "seals", "sealAll");
        save = Again(save, SaveFileType.Pt, "misc");
        Assert.Equal("7", Value(FormPage(save, "poffin:0"), "stat0"));
        Assert.DoesNotContain("Empty", Display(save, "poffins", "poffin:0"));
        Close(save);
    }

    [Fact]
    public void Korean_saves_can_be_converted_and_back()
    {
        const uint before = SAV4.MAGIC_JAPAN_INTL;
        var save = OpenEditor(SaveFileType.HGSS, "korean");
        Do(save, "main", "convert");
        save = Again(save, SaveFileType.HGSS, "korean");
        Assert.Equal(SAV4.MAGIC_KOREAN, ((SAV4)Data(save)).Magic);
        Do(save, "main", "convert");
        save = Again(save, SaveFileType.HGSS, "korean");
        Assert.Equal(before, ((SAV4)Data(save)).Magic);
        Close(save);
    }

    /// <summary>The name of a player is enough to have something to compare.</summary>
    private static byte[] CreateVideo4()
    {
        var video = new BattleVideo4(new byte[BattleVideo4.SIZE_USED]) { IsDecrypted = true, BlockSize = BattleVideo4.SIZE_USED - 0x10, Key = 1 };
        var pk = new PK4 { Species = (int)Species.Garchomp, CurrentLevel = 50, Move1 = 1, PID = 5 };
        pk.SetNickname("Fin");
        pk.RefreshChecksum();
        var team = video.GetTrainerTeam(0);
        (team[0], team[2]) = (6, 1);
        BattleVideo4.DeflateFromPK4(pk.Data, team.Slice(4, BattleVideo4.SizeVideoPoke));
        pk.Data[8..0xC].CopyTo(team[10..]); // PKHeX leaves out the species and the item
        StringConverter4.SetString(video.GetTrainerDetail(0)[..16], "Cynthia", 7, 2, StringConverterOption.None);
        video.RefreshChecksums();
        video.Encrypt();
        return video.Data.ToArray();
    }

    [Fact]
    public void Battle_videos_of_generation_4_can_be_copied()
    {
        const int first = 0x27000, distance = 0x2000, keys = 0x2310;
        var save = PokemonEditorTests.OpenBlank(SaveFileType.HGSS);
        var johto = (SAV4HGSS)Data(save);
        Assert.Null(johto.GetBattleVideo(0));
        for (uint i = 0; i < 4; i++)
        {
            // The game makes places for the videos, and remembers their keys.
            var data = johto.Data.Slice(first + ((int)i * distance), BattleVideo4.SIZE_USED);
            var empty = new BattleVideo4(new byte[data.Length]) { IsDecrypted = true, BlockSize = data.Length - 0x10, Key = 70 + i };
            empty.RefreshChecksums();
            empty.Encrypt();
            empty.Data.CopyTo(data);
            BinaryPrimitives.WriteUInt32LittleEndian(johto.General[(keys + (4 * (int)i))..], 70 + i);
        }
        OpenForm(save, "downloads");
        Assert.Contains("empty", TextOf(save, "main"));
        Ok(TryImport(save, "main", "import", CreateVideo4()));
        Assert.Contains("Garchomp", TextOf(save, "main"));
        Assert.Contains("Cynthia", TextOf(save, "main"));
        var (open, _) = ExportFile(save, "main", "exportDecrypted");
        Ok(TryImport(save, "video:2", "import", open));
        save = Again(save, SaveFileType.HGSS, "downloads");
        Assert.Contains("Garchomp", TextOf(save, "video:2"));
        Assert.Contains("is valid", TextOf(save, "video:2"));
        open[0x200] ^= 1;
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, "main", "import", open)));
        Close(save);
    }

    // Generation 5

    private const int SkinWidth = CGearBackground.Width, SkinHeight = CGearBackground.Height;

    private static byte[] DrawSkin(Func<int, int, int> color)
    {
        var pixels = new byte[SkinWidth * SkinHeight * 4];
        for (var i = 0; i < SkinWidth * SkinHeight; i++)
            BinaryPrimitives.WriteInt32LittleEndian(pixels.AsSpan(4 * i), color(i % SkinWidth, i / SkinWidth) | (0xFF << 24));
        return pixels;
    }

    [Theory]
    [InlineData(SaveFileType.BW, SaveFileType.B2W2)]
    [InlineData(SaveFileType.B2W2, SaveFileType.BW)]
    public void Skins_of_the_C_Gear_can_be_pictures(SaveFileType type, SaveFileType other)
    {
        var save = OpenEditor(type, "downloads");
        // Fifteen colours in blocks, and one square that is different.
        var pixels = DrawSkin((x, y) => x == 9 && y == 0 ? 0 : (x / 8 % 15 * 0x101000) + 0xF80000);
        Assert.Equal("invalid_value", ErrorCode(TryImportPicture(save, "main", "picture", pixels, SkinHeight, SkinWidth)));
        Assert.Contains("colours", TryImportPicture(save, "main", "picture", DrawSkin((x, _) => (x % 32) << 3), SkinWidth, SkinHeight).ToString());
        var random = new Random(1);
        Assert.Contains("too detailed", TryImportPicture(save, "main", "picture", DrawSkin((_, _) => random.Next(2) * 0xF8), SkinWidth, SkinHeight).ToString());
        Ok(TryImportPicture(save, "main", "picture", pixels, SkinWidth, SkinHeight));

        save = Again(save, type, "downloads");
        Assert.Equal((SkinWidth, SkinHeight, 0), Look(save, "main", "skin", 9, 0));
        var (picture, _) = ExportFile(save, "main", "exportPicture");
        var (skin, _) = ExportFile(save, "main", "export");
        Close(save);

        // The other games number the squares differently.
        var second = OpenEditor(other, "downloads");
        Ok(TryImport(second, "main", "import", skin));
        second = Again(second, other, "downloads");
        Assert.Equal(picture, ExportFile(second, "main", "exportPicture").Data);
        Assert.NotEqual(skin, ExportFile(second, "main", "export").Data);
        Assert.Equal("invalid_value", ErrorCode(TryImport(second, "main", "import", skin[1..])));
        Close(second);
    }

    [Fact]
    public void The_Pokedex_of_generation_5_keeps_every_kind_apart()
    {
        const string page = "species:592"; // Frillish, which looks different by gender
        var save = OpenEditor(SaveFileType.B2W2, "pokedex");
        Put(save, page, "caught", true);
        Put(save, page, "seen0", true);
        Put(save, page, "seen1", true);
        Put(save, page, "seen3", true);
        Put(save, page, "seen0", false);
        save = Again(save, SaveFileType.B2W2, "pokedex");
        var fields = Fields(FormPage(save, page));
        Assert.Equal(["False", "True", "False", "True"], Enumerable.Range(0, 4).Select(i => fields[$"seen{i}"].GetProperty("value").ToString()));
        Assert.True(((SAV5)Data(save)).Zukan.GetCaught(592));
        Close(save);
    }

    [Fact]
    public void Shops_of_visitors_are_shown_as_they_are_written()
    {
        var save = OpenEditor(SaveFileType.B2W2, "joinAvenue");
        const string page = "visitor:0";
        var id = Fields(FormPage(save, page)).Keys.First(id => id.EndsWith("Kind"))[..^4];
        for (var kind = 0; kind < 8; kind++)
        {
            Put(save, page, $"{id}Kind", kind);
            Put(save, page, $"{id}Level", 10 - kind);
            Put(save, page, $"{id}Version", 1 + (kind % 2));
            var fields = Fields(FormPage(save, page));
            Assert.Equal(($"{kind}", $"{10 - kind}", $"{1 + (kind % 2)}"),
                (fields[$"{id}Kind"].GetProperty("value").ToString(), fields[$"{id}Level"].GetProperty("value").ToString(), fields[$"{id}Version"].GetProperty("value").ToString()));
        }
        Close(save);
    }

    [Fact]
    public void Medals_can_all_be_given()
    {
        var save = OpenEditor(SaveFileType.B2W2, "medals");
        Do(save, "main", "all");
        Do(save, "main", "fitRank");
        save = Again(save, SaveFileType.B2W2, "medals");
        var fields = Fields(FormPage(save, "main", limit: 1000));
        var states = fields.Where(field => field.Key.StartsWith("state")).Select(field => field.Value.GetProperty("value").GetInt32()).ToList();
        Assert.True(states.Count > 200);
        Assert.Single(states.Distinct());
        Assert.NotEqual("0", Value(FormPage(save, "main"), "rank"));
        var (data, _) = ExportFile(save, "main", "export");
        Ok(TryImport(save, "main", "import", data));
        Assert.Equal("invalid_value", ErrorCode(TryImport(save, "main", "import", data[1..])));
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.BW)]
    [InlineData(SaveFileType.B2W2)]
    public void The_Entree_Forest_can_be_filled(SaveFileType type)
    {
        var save = OpenEditor(type, "misc");
        Do(save, "forest", "openAll");
        Do(save, "forest", "random");
        var before = TextOf(save, "forest");
        Assert.DoesNotContain("\"0 Pok", before);
        save = Again(save, type, "misc");
        Assert.Equal(before, TextOf(save, "forest"));
        Close(save);
    }

    // Battle Revolution

    private const SaveFileType Wii = SaveFileType.BattleRevolution;

    private static void PutPokemon(SaveFile save, int slot, Species species)
    {
        var pk = save.BlankPKM;
        (pk.Species, pk.CurrentLevel, pk.PID, pk.Move1) = ((ushort)species, (byte)(20 + slot), 0x0102_0304, (ushort)Move.Tackle);
        pk.SetNickname("Buddy");
        pk.RefreshChecksum();
        save.SetBoxSlotAtIndex(pk, 0, slot);
    }

    [Fact]
    public void The_country_does_not_damage_the_party()
    {
        var save = PokemonEditorTests.OpenBlank(Wii);
        var before = ((SAV4BR)Data(save)).Data[0x400..0x800].ToArray();
        OpenForm(save, "trainer");
        Put(save, "main", "country", 103); // Japan
        Put(save, "main", "region", 5);
        save = Again(save, Wii, "trainer");
        var wii = (SAV4BR)Data(save);
        Assert.Equal((103, 5), (wii.Country, wii.Region));
        Assert.Equal(before, wii.Data[0x400..0x800].ToArray());
        Put(save, "main", "country", 1);
        Assert.Equal("0", Value(FormPage(save, "main"), "region"));
        Close(save);
    }

    [Fact]
    public void Texts_count_symbols_twice()
    {
        var save = OpenEditor(Wii, "trainer");
        var field = Fields(FormPage(save, "main"))["introduction"];
        var max = field.GetProperty("maxLength").GetInt32();
        Assert.Equal("invalid_value", ErrorCode(TryPut(save, "main", "introduction", new string('a', max - 1) + StringConverter4GC.LineBreak)));
        var text = new string('a', max - 2) + StringConverter4GC.LineBreak;
        Put(save, "main", "introduction", text);
        Put(save, "main", "hours", 12);
        Put(save, "main", "seconds", 34);
        save = Again(save, Wii, "trainer");
        Assert.Equal(text, Value(FormPage(save, "main"), "introduction"));
        Assert.Equal(("12", "34"), (Value(FormPage(save, "main"), "hours"), Value(FormPage(save, "main"), "seconds")));
        Close(save);
    }

    [Fact]
    public void Everyone_shares_the_badges_but_not_the_clothes()
    {
        var save = OpenEditor(Wii, "gear");
        Do(save, "main", "clear");
        var names = Fields(FormPage(save, "main", limit: 1000)).Keys.ToHashSet();
        Assert.Empty(names.Intersect(Fields(FormPage(save, "model:2", limit: 1000)).Keys));
        Do(save, "main", "all");
        save = Again(save, Wii, "gear");
        Assert.All(Fields(FormPage(save, "model:6")).Values, gear => Assert.True(gear.GetProperty("value").GetBoolean()));
        Close(save);
    }

    [Fact]
    public void Pokemon_can_be_put_on_a_Battle_Pass()
    {
        var save = PokemonEditorTests.OpenBlank(Wii);
        PutPokemon(Data(save), 0, Species.Pikachu);
        PutPokemon(Data(save), 7, Species.Mew);
        OpenForm(save, "battlePasses");
        var next = ((SAV4BR)Data(save)).BattlePasses[1].Data.ToArray();
        int Find(string name) => Fields(FormPage(save, "team:0"))["add"].GetProperty("options").EnumerateArray()
            .Single(option => option.GetProperty("text").GetString()!.StartsWith(name)).GetProperty("value").GetInt32();
        var (pikachu, mew) = (Find("Pikachu"), Find("Mew"));
        Put(save, "team:0", "add", pikachu);
        Put(save, "team:0", "add", mew);
        Assert.Equal("2 of 6", Display(save, "pass:0", "team:0"));

        save = Again(save, Wii, "battlePasses");
        Assert.Contains("Mew", TextOf(save, "team:0"));
        var wii = (SAV4BR)Data(save);
        var pass = wii.BattlePasses[0];
        Assert.Equal((1, 7), ((int)pass.GetPartySlotBoxSlot(1).Box, (int)pass.GetPartySlotBoxSlot(1).Slot));
        var stored = pass.GetPartySlotAtIndex(1);
        Assert.Equal(((ushort)Species.Mew, (byte)27, "Buddy", true), (stored.Species, stored.CurrentLevel, stored.Nickname, stored.ChecksumValid));
        Assert.Equal(next, wii.BattlePasses[1].Data.ToArray());

        // The ones after it move up.
        Do(save, "team:0", "remove0");
        Assert.Equal("1 of 6", Display(save, "pass:0", "team:0"));
        Assert.Contains("Mew", TextOf(save, "team:0"));
        Close(save);
    }

    [Fact]
    public void Battle_Passes_can_be_copied_and_deleted()
    {
        var save = OpenEditor(Wii, "battlePasses");
        Put(save, "pass:0", "name", "First");
        Put(save, "pass:0", "issued", true);
        Put(save, "pass:0", "model", (int)ModelBR.CoolGirl);
        Put(save, "pass:0", "gear0", 1);
        var (data, name) = ExportFile(save, "pass:0", "export");
        Assert.Equal((BattlePass.Size, "First.bin"), (data.Length, name));
        Ok(TryImport(save, "pass:1", "import", data));
        Put(save, "pass:1", "name", "Second");
        Do(save, "pass:0", "delete");
        save = Again(save, Wii, "battlePasses");
        Assert.Equal(("Second", "1"), (Value(FormPage(save, "pass:0"), "name"), Value(FormPage(save, "pass:0"), "gear0")));
        Assert.DoesNotContain("First", TextOf(save, "main"));
        // Clothes of another model make no sense.
        Put(save, "pass:0", "model", (int)ModelBR.YoungBoy);
        Assert.Equal($"{GearUnlock.GetDefault(ModelBR.YoungBoy, GearCategory.Head)}", Value(FormPage(save, "pass:0"), "gear0"));
        Put(save, "pass:0", "model", (int)ModelBR.LittleGirl + 1);
        Assert.DoesNotContain("gear0", Fields(FormPage(save, "pass:0")).Keys);
        Close(save);
    }
}
