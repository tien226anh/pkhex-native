using System.Buffers.Binary;
using System.IO.Compression;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;
using static FormTests;

/// <summary>The editors that only generations 1 to 3 have.</summary>
public class Gen13FormTests
{
    private static SaveFile Data(int save) => Sessions.Get(save).Save;

    private static string Display(int save, string page, string field) => Fields(FormPage(save, page))[field].GetProperty("display").GetString()!;

    private static string TextOf(System.Text.Json.JsonElement page) => page.GetProperty("page").GetProperty("sections").ToString();

    private static bool IsDisabled(int save, string page, string action) => FormPage(save, page).GetProperty("page").GetProperty("sections").EnumerateArray()
        .SelectMany(section => section.GetProperty("actions").EnumerateArray()).Single(found => found.GetProperty("id").GetString() == action).GetProperty("disabled").GetBoolean();

    /// <summary>Puts Pokémon into the party without the Pokémon editor.</summary>
    private static void SetParty(int save, params Species[] party)
    {
        var data = Data(save);
        for (var i = 0; i < party.Length; i++)
        {
            var pk = data.BlankPKM;
            (pk.Species, pk.CurrentLevel, pk.PID) = ((ushort)party[i], (byte)(10 + i), 0x1234_0000u + (uint)(7 * i) + 5);
            pk.SetNickname($"Pal{i}");
            pk.OriginalTrainerName = "Ash";
            pk.ResetPartyStats();
            pk.RefreshChecksum();
            data.SetPartySlotAtIndex(pk, i);
        }
    }

    [Theory]
    [InlineData(GameVersion.RB, 18)]
    [InlineData(GameVersion.YW, 21)]
    public void Special_encounters_can_be_brought_back(GameVersion version, int count)
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RBY);
        var red = (SAV1)Data(save);
        red.Version = version;
        var spawner = new G1OverworldSpawner(red);
        foreach (var pair in spawner.GetFlagPairs())
            pair.SetState(true);
        spawner.Save();

        var flags = Fields(OpenForm(save, "flags"));
        Assert.Equal(count, flags.Count);
        Assert.All(flags.Values, flag => Assert.True(flag.GetProperty("value").GetBoolean()));
        Assert.Contains("Voltorb 3", flags["FlagVoltorb_3"].GetProperty("label").GetString());
        Put(save, "main", "FlagMewtwo", false);
        Commit(save);
        Assert.Equal(["FlagMewtwo"], new G1OverworldSpawner((SAV1)Data(save)).GetFlagPairs().Where(pair => !pair.IsHidden).Select(pair => pair.Name));
        Close(save);
    }

    [Fact]
    public void Teams_of_generation_1_can_be_added_and_deleted()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RBY);
        SetParty(save, Species.Pikachu, Species.Mew);
        OpenForm(save, "hallOfFame");
        Do(save, "main", "clear");
        Do(save, "main", "addParty");
        Do(save, "main", "addParty");
        Put(save, "team:1", "species0", (int)Species.Snorlax); // keeps the nickname
        Put(save, "team:1", "species2", (int)Species.Abra); // was empty, so it gets the name of its species
        Assert.Equal("Pikachu, Mew", Display(save, "main", "team:0"));
        Assert.Equal("Snorlax, Mew, Abra", Display(save, "main", "team:1"));
        Do(save, "team:0", "delete");
        Commit(save);

        var red = (SAV1)Data(save);
        var fame = red.HallOfFame;
        Assert.Equal(1, red.HallOfFameCount);
        Assert.Equal(3, fame.GetTeamMemberCount(0));
        Assert.Equal(0, fame.GetTeamMemberCount(1));
        Assert.Equal(("Pal0", 10), (fame.GetEntity(0, 0).Nickname, fame.GetEntity(0, 0).Level));
        Assert.Equal(("ABRA", 1), (fame.GetEntity(0, 2).Nickname, fame.GetEntity(0, 2).Level));
        Close(save);
    }

    [Fact]
    public void A_full_Hall_of_Fame_goes_on_counting()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RBY);
        SetParty(save, Species.Pikachu);
        ((SAV1)Data(save)).HallOfFameCount = 60;
        OpenForm(save, "hallOfFame");
        Assert.Equal("61", Value(Do(save, "main", "addParty"), "count"));
        Assert.Equal("Pikachu", Display(save, "main", "team:49"));
        Close(save);
    }

    [Fact]
    public void Teams_of_generation_3_can_be_the_party()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        SetParty(save, Species.Pikachu, Species.Mew);
        OpenForm(save, "hallOfFame");
        Put(save, "team:7", "species5", (int)Species.Abra);
        Do(save, "team:7", "party");
        Assert.Equal("Pikachu, Mew", Display(save, "main", "team:7"));
        Do(save, "main", "partyEverywhere");
        Put(save, "team:9", "species0", 0);
        Commit(save);
        save = Reopen(save, SaveFileType.Emerald);
        var teams = HallFame3Entry.GetEntries((SAV3)Data(save));
        Assert.Equal(("Pal1", 11, 0x1234_000Cu), (teams[49].GetMember(1).Nickname, teams[49].GetMember(1).Level, teams[49].GetMember(1).PID));
        Assert.Equal(0, teams[9].GetMember(0).Species);
        Assert.Equal("", teams[9].GetMember(0).Nickname);
        Close(save);
    }

    [Fact]
    public void Crystal_can_start_the_Celebi_event()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.GSC);
        ((SAV2)Data(save)).Version = GameVersion.C;
        OpenForm(save, "misc");
        Do(save, "main", "gsBall");
        Assert.True(IsDisabled(save, "main", "gsBall"));
        Commit(save);
        Assert.True(((SAV2)Data(save)).IsEnabledGSBallMobileEvent);
        Close(save);
    }

    [Fact]
    public void The_clock_of_generation_2_can_be_reset()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.GSC);
        var before = Export(save).Data;
        Assert.Contains($"{((SAV2)Data(save)).ResetKey:00000}", TextOf(OpenForm(save, "clock")));
        Do(save, "main", "reset");
        Commit(save);
        var expected = (SAV2)Data(Open(before, "main", SaveTypes.Get(SaveFileType.GSC).Id));
        expected.ResetRTC();
        Assert.Equal(expected.Write().ToArray(), Export(save).Data);
        Assert.NotEqual(before, Export(save).Data);
        Close(save);
    }

    [Theory]
    [InlineData(5, 734)]
    [InlineData(65535, 734)] // the day before day 0
    [InlineData(900, 900)]
    public void The_berry_glitch_can_be_fixed(int day, int expected)
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RS);
        OpenForm(save, "clock");
        Put(save, "main", "elapsedDays", day);
        Put(save, "main", "elapsedHours", 7);
        Do(save, "main", "berryFix");
        Commit(save);
        var clock = ((ISaveBlock3SmallHoenn)((SAV3)Data(save)).SmallBlock).ClockElapsed;
        Assert.Equal((expected, 7), (clock.Day, clock.Hour));
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.RS)]
    [InlineData(SaveFileType.Emerald)]
    public void Removing_a_painting_leaves_everything_else_alone(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var large = ((SAV3)Data(save)).LargeBlock;
        var paintings = type == SaveFileType.RS ? 0x2EFC : 0x2F90;
        large.Data.Slice(paintings, Paintings3.SIZE * 5 + 200).Fill(0x5A); // the Daycare comes next
        var before = large.Data.ToArray();
        for (var i = 0; i < 5; i++)
            ((SAV3)Data(save)).SetEventFlag(Paintings3.GetFlagIndexContestStat(i), true);
        OpenForm(save, "misc");
        Put(save, "painting:4", "shown", false);
        Put(save, "painting:1", "nickname", "Milo");
        Commit(save);
        var after = ((SAV3)Data(save)).LargeBlock.Data;
        Assert.Equal(before[paintings..(paintings + 0x20)], after.Slice(paintings, 0x20).ToArray());
        Assert.Equal(before[(paintings + 0x40)..(paintings + 0x80)], after.Slice(paintings + 0x40, 0x40).ToArray());
        Assert.Equal(before[(paintings + 0xA0)..(paintings + 0xA0 + 200)], after.Slice(paintings + 0xA0, 200).ToArray());
        Assert.Equal("Milo", ((ISaveBlock3LargeHoenn)((SAV3)Data(save)).LargeBlock).GetPainting(1, false).Nickname);
        Assert.Equal(0, ((ISaveBlock3LargeHoenn)((SAV3)Data(save)).LargeBlock).GetPainting(4, false).Species);
        Close(save);
    }

    [Fact]
    public void Decorations_have_no_gaps()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RS);
        OpenForm(save, "misc");
        foreach (var doll in (Decoration3[])[Decoration3.PICHU_DOLL, Decoration3.LAPRAS_DOLL, Decoration3.MARILL_DOLL])
            Put(save, "decoration:6", "add", (int)doll);
        Assert.Equal("invalid_value", ErrorCode(TryPut(save, "decoration:6", "add", (int)Decoration3.BRICK_DESK)));
        Put(save, "decoration:6", "place0", 0);
        Assert.Equal("2 of 40", Display(save, "decorations", "decoration:6"));
        Commit(save);
        var dolls = ((ISaveBlock3LargeHoenn)((SAV3)Data(save)).LargeBlock).Decorations.Doll;
        Assert.Equal([Decoration3.LAPRAS_DOLL, Decoration3.MARILL_DOLL, Decoration3.NONE], dolls[..3].ToArray());
        Close(save);
    }

    [Fact]
    public void A_full_category_of_decorations_takes_no_more()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RS);
        OpenForm(save, "misc");
        for (var i = 0; i < 10; i++)
            Put(save, "decoration:0", "add", (int)Decoration3.CAMP_DESK);
        Assert.DoesNotContain("add", Fields(FormPage(save, "decoration:0")).Keys);
        Close(save);
    }

    [Fact]
    public void Pokeblocks_can_be_filled_and_deleted()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "misc");
        Do(save, "pokeblocks", "allBlocks");
        Assert.Equal("Gold Pokéblock, level 255", Display(save, "pokeblocks", "pokeblock:39"));
        Put(save, "pokeblock:3", "color", 0);
        Assert.Equal("Empty", Display(save, "pokeblocks", "pokeblock:3"));
        Do(save, "pokeblocks", "noBlocks");
        Assert.Equal("Empty", Display(save, "pokeblocks", "pokeblock:39"));
        Close(save);
    }

    [Fact]
    public void Tickets_are_added_once()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "misc");
        Do(save, "ferry", "tickets");
        Assert.True(IsDisabled(save, "ferry", "tickets"));
        Assert.False(IsDisabled(save, "ferry", "oldSeaMap"));
        Do(save, "ferry", "oldSeaMap");
        Commit(save);
        var items = Data(save).Inventory.GetPouch(InventoryType.KeyItems).Items.Where(item => item.Index != 0).Select(item => (item.Index, item.Count));
        Assert.Equal([(0x109, 1), (0x113, 1), (0x172, 1), (0x173, 1), (0x178, 1)], items);
        Close(save);
    }

    [Fact]
    public void Tickets_need_space()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        var bag = Data(save).Inventory;
        var places = bag.GetPouch(InventoryType.KeyItems).Items;
        foreach (var place in places[..^3])
            (place.Index, place.Count) = (0x103, 1);
        bag.CopyTo(Data(save));
        OpenForm(save, "misc");
        Assert.Equal("invalid_value", ErrorCode(Call("form.action", Json(new { save, page = "ferry", action = "tickets" }))));
        Do(save, "ferry", "oldSeaMap");
        Close(save);
    }

    [Fact]
    public void Mirage_Island_can_appear()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RS);
        OpenForm(save, "misc");
        Assert.True(IsDisabled(save, "main", "mirageIsland")); // no party
        SetParty(save, Species.Pikachu, Species.Mew);
        OpenForm(save, "misc");
        Do(save, "main", "mirageIsland");
        Assert.True(IsDisabled(save, "main", "mirageIsland"));
        Commit(save);
        Assert.Equal((ushort)Data(save).GetPartySlotAtIndex(0).PID, ((SAV3)Data(save)).GetWork(0x24));
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.RS)]
    [InlineData(SaveFileType.Emerald)]
    [InlineData(SaveFileType.FRLG)]
    public void Records_have_the_names_of_PKHeX(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        OpenForm(save, "misc");
        var shown = Fields(FormPage(save, "records")).Where(field => field.Key.StartsWith("record")).Select(field => (field.Key, field.Value.GetProperty("label").GetString()));
        Assert.Equal(Record3.GetItems((SAV3)Data(save)).Where(item => item.Value != 1).Select(item => ($"record{item.Value}", (string?)item.Text)), shown);
        Put(save, "records", "fameHours", 25);
        Put(save, "records", "fameMinutes", 6);
        Put(save, "records", "fameSeconds", 7);
        Commit(save);
        Assert.Equal((25u << 16) | (6 << 8) | 7, ((SAV3)Data(save)).GetRecord(1));
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.Emerald)]
    [InlineData(SaveFileType.FRLG)]
    public void High_scores_are_not_cut_off(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        OpenForm(save, "misc");
        Put(save, "minigames", "jumpScore", 65_000); // what PKHeX can read
        Put(save, "minigames", "berriesScore", 99_990);
        Commit(save);
        var small = (ISaveBlock3SmallExpansion)((SAV3)Data(save)).SmallBlock;
        Assert.Equal((65_000u, 99_990u & 0xFFFF), (small.JoyfulJumpScore, small.JoyfulBerriesScore));
        OpenForm(save, "misc");
        Assert.Equal("99990", Value(FormPage(save, "minigames"), "berriesScore"));
        Close(save);
    }

    [Fact]
    public void Symbols_and_results_of_the_Battle_Frontier_are_stored()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "misc");
        Put(save, "facility:4", "symbol", 2);
        Put(save, "facility:5", "symbol", 1);
        Put(save, "facility:4", "RecordSwappedDoubles1", 42);
        Put(save, "facility:4", "continueDoubles1", true);
        Assert.Equal("Gold Knowledge Symbol", Display(save, "frontier", "facility:4"));
        Assert.Equal("Silver Luck Symbol", Display(save, "frontier", "facility:5"));
        Commit(save);
        var results = ((SAV3E)Data(save)).SmallBlock.BattleFrontier;
        Assert.Equal(42, results.GetStat(BattleFrontierFacility3.Factory, BattleFrontierBattleMode3.Doubles, BattleFrontierRecordType3.OpenLevel, BattleFrontierStatType3.RecordSwapped));
        Assert.True(results.GetContinueFlag(BattleFrontierFacility3.Factory, BattleFrontierBattleMode3.Doubles, BattleFrontierRecordType3.OpenLevel));
        Assert.False(results.GetContinueFlag(BattleFrontierFacility3.Factory, BattleFrontierBattleMode3.Doubles, BattleFrontierRecordType3.Level50));
        Close(save);
    }

    [Fact]
    public void Only_occupied_Secret_Bases_are_shown()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RS);
        var large = (ISaveBlock3LargeHoenn)((SAV3)Data(save)).LargeBlock;
        var all = large.SecretBases.Bases;
        for (var i = 0; i < all.Count; i++)
        {
            all[i].Data.Fill(0xFF);
            if (i is not (3 or 5))
                continue;
            all[i].Data.Clear();
            all[i].OriginalTrainerName = $"Bo{i}";
        }
        OpenForm(save, "secretBase");
        Assert.Equal(["Bo3", "Bo5"], Fields(FormPage(save, "main")).Values.Select(link => link.GetProperty("display").GetString()));
        Assert.Equal("invalid_value", ErrorCode(TryPut(save, "base:1", "name", "")));
        Put(save, "base:1", "name", "Milo");
        Put(save, "member:7", "species", (int)Species.Unown); // the second Pokémon of the second base
        Put(save, "member:7", "level", 1);
        Commit(save);
        var secret = ((ISaveBlock3LargeHoenn)((SAV3)Data(save)).LargeBlock).SecretBases.Bases;
        Assert.Equal(["Bo3", "Milo"], secret.Select(found => found.OriginalTrainerName));
        Assert.Equal(((ushort)Species.Unown, (byte)2), (secret[1].Team.Team[1].Species, secret[1].Team.Team[1].Level));
        Close(save);
    }

    [Fact]
    public void My_Wallpaper_becomes_a_picture()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.RSBox);
        Assert.Contains("no wallpaper", TextOf(OpenForm(save, "wallpaper")));
        var box = (SAV3RSBox)Data(save);
        for (var i = 0; i < box.MyWallpaper.Length; i += 8)
        {
            // Two colors, red in the upper half of each block and blue in the lower one.
            BinaryPrimitives.WriteUInt16BigEndian(box.MyWallpaper[i..], 0xF800);
            BinaryPrimitives.WriteUInt16BigEndian(box.MyWallpaper[(i + 2)..], 0x001F);
            BinaryPrimitives.WriteUInt32BigEndian(box.MyWallpaper[(i + 4)..], 0x0000_5555);
        }
        OpenForm(save, "wallpaper");
        var (png, name) = ExportFile(save, "main", "export");
        Assert.Equal("My Wallpaper.png", name);
        var (pixels, width, height) = ReadColors(png);
        Assert.Equal((568, 216), (width, height));
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
                Assert.Equal(y % 4 < 2 ? 0xFF0000FFu : 0x0000FFFFu, BinaryPrimitives.ReadUInt32BigEndian(pixels.AsSpan(4 * ((y * width) + x))));
        }
        Close(save);
    }

    /// <summary>Red, green, blue and opacity.</summary>
    private static (byte[] Pixels, int Width, int Height) ReadColors(byte[] png)
    {
        Assert.Equal([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], png[..8]);
        var chunks = new Dictionary<string, byte[]>();
        for (var at = 8; at < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            var body = png.AsSpan(at + 4, length + 4);
            chunks.Add(System.Text.Encoding.ASCII.GetString(body[..4]), body[4..].ToArray());
            at += length + 12;
        }
        Assert.Equal(["IHDR", "IDAT", "IEND"], chunks.Keys);
        Assert.Equal(0xAE426082, BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(png.Length - 4))); // the checksum that every PNG file ends with
        var header = chunks["IHDR"];
        var (width, height) = (BinaryPrimitives.ReadInt32BigEndian(header), BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(4)));
        Assert.Equal([8, 6, 0, 0, 0], header[8..]);
        using var lines = new ZLibStream(new MemoryStream(chunks["IDAT"]), CompressionMode.Decompress);
        var pixels = new byte[4 * width * height];
        for (var y = 0; y < height; y++)
        {
            Assert.Equal(0, lines.ReadByte());
            lines.ReadExactly(pixels, 4 * width * y, 4 * width);
        }
        Assert.Equal(-1, lines.ReadByte());
        return (pixels, width, height);
    }
}
