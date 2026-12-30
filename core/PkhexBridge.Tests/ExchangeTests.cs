using System.IO.Compression;
using System.Text;
using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>Files, archives, Showdown sets and QR codes, in and out.</summary>
public class ExchangeTests(ITestOutputHelper output)
{
    public static TheoryData<SaveFileType> AllTypes => PokemonEditorTests.AllTypes;

    private static SaveFile Data(int save) => Sessions.Get(save).Save;
    private static JsonElement[] Import(int save, string name, byte[] data) => Items(Ok(Call("import.file", Json(new { save, name }), data)));
    private static JsonElement[] ImportText(int save, string text) => Items(Ok(Call("import.text", Json(new { save, text }))));
    private static JsonElement[] Items(JsonElement state) => [.. state.GetProperty("items").EnumerateArray()];
    private static JsonElement TryPut(int save, string mode = "empty", int box = 0) => Call("import.store", Json(new { save, mode, box }));
    private static JsonElement Put(int save, string mode = "empty", int box = 0) => Ok(TryPut(save, mode, box));
    private static void Forget(int save) => Ok(Call("import.clear", Json(new { save })));
    private static string? Problem(JsonElement item) => item.TryGetProperty("problem", out var problem) ? problem.GetString() : null;
    private static string[] Notes(JsonElement item) => [.. item.GetProperty("notes").EnumerateArray().Select(note => note.GetString()!)];
    private static (byte[] Data, string Name) ExportFile(int save, SlotRef? at)
    {
        var file = Ok(Call("export.pokemon", Json(new { save, at })));
        return (Take(file), file.GetProperty("name").GetString()!);
    }
    private static string Showdown(int save, SlotRef? at) => Ok(Call("export.showdown", Json(new { save, at }))).GetProperty("text").GetString()!;
    private static PKM[] Present(int save) => [.. Data(save).BoxData.Where(pk => pk.Species != 0)];
    private static string[] Contents(int save) => [.. Present(save).Select(Content)];

    /// <summary>What a Pokémon is, without the stats that some boxes do not store.</summary>
    private static string Content(PKM pk) => Convert.ToHexString(pk.Data[..Math.Min(pk.Data.Length, pk.SIZE_STORED)]) + pk.Nickname + pk.OriginalTrainerName;

    /// <summary>With a trainer and a game, which blank saves do not always have. They decide who a Pokémon belongs to.</summary>
    private static int OpenNamed(SaveFileType type)
    {
        var id = PokemonEditorTests.OpenBlank(type);
        var save = Data(id);
        if (save is not (SAV_STADIUM or SAV3RSBox or SAV4Ranch or BulkStorage))
            save.OT = "Red";
        if (!save.IsVersionValid() || save.Version == GameVersion.Invalid)
        {
            save.Version = type switch
            {
                SaveFileType.SWSH => GameVersion.SW, SaveFileType.LA => GameVersion.PLA, SaveFileType.SV => GameVersion.SL, SaveFileType.ZA => GameVersion.ZA,
                SaveFileType.LGPE => GameVersion.GP, SaveFileType.BDSP => GameVersion.BD, _ => save.Version,
            };
        }
        if (save is SAV9SV or SAV9ZA)
            save.Language = (int)LanguageID.English;
        return id;
    }

    /// <summary>A save with three different Pokémon and gaps between them.</summary>
    private static int Fill(SaveFileType type)
    {
        var save = OpenNamed(type);
        var species = PokemonEditorTests.GetList(save, "species").Where(id => id > 0).ToArray();
        for (var i = 0; i < 3; i++)
        {
            Load(save, i * 2);
            Set(save, "main", "species", species[i * 3]);
            Set(save, "main", "level", 30 + i);
            for (var move = 0; move < 3; move++)
                Set(save, "moves", $"move{move}", PokemonEditorTests.GetList(save, "moves")[1 + move + i]);
            Store(save);
        }
        Assert.Equal(3, Present(save).Length);
        return save;
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void An_exported_Pokemon_comes_back_the_same(SaveFileType type)
    {
        var save = Fill(type);
        var before = Contents(save);
        var files = Data(save).BoxData.Select((pk, index) => (pk, index)).Where(entry => entry.pk.Species != 0).Select(entry => ExportFile(save, At(0, entry.index))).ToArray();
        foreach (var (data, name) in files)
        {
            var item = Import(save, name, data)[^1];
            Assert.Null(Problem(item));
            Assert.Empty(Notes(item));
        }
        var stored = Put(save, "clear");
        Assert.Equal(3, stored.GetProperty("count").GetInt32());
        Assert.Equal(before, Contents(save));

        // One undo step.
        Undo(save);
        Assert.Equal(before, Contents(save));
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void An_archive_of_boxes_comes_back_the_same(SaveFileType type)
    {
        var save = Fill(type);
        var before = Contents(save);
        foreach (var folders in (string?[])[null, "BoxName", "Index", "IndexBoxName"])
        {
            foreach (var numbers in (string?[])[null, "InBox", "InAll", "InBoxAndSlot"])
            {
                var file = Ok(Call("export.boxes", Json(new { save, folders, numbers })));
                Assert.Equal(3, file.GetProperty("count").GetInt32());
                var data = Take(file);
                using (var archive = new ZipArchive(new MemoryStream(data)))
                {
                    Assert.Equal(3, archive.Entries.Count);
                    Assert.All(archive.Entries, entry => Assert.Equal(folders is not null, entry.FullName.Contains('/')));
                    if (numbers == "InBoxAndSlot")
                        Assert.All(archive.Entries, entry => Assert.StartsWith("01-0", entry.Name));
                }
                Assert.Equal(3, Import(save, "boxes.zip", data).Length);
                Put(save, "clear");
                Assert.Equal(before.Order(), Contents(save).Order());
                Undo(save);
            }
        }
        var every = Take(Ok(Call("export.boxes", Json(new { save, box = 0, emptySlots = true }))));
        using (var archive = new ZipArchive(new MemoryStream(every)))
            Assert.Equal(Data(save).BoxSlotCount, archive.Entries.Count);
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Box_data_restores_every_slot(SaveFileType type)
    {
        var save = Fill(type);
        var boxes = Data(save).BoxCount;
        string[] All() => [.. Data(save).BoxData.Select(pk => pk.Species == 0 ? "" : Content(pk))];
        var before = All();
        foreach (var box in (int?[])[0, null])
        {
            var data = Take(Ok(Call("export.boxData", Json(new { save, box }))));
            Ok(Call("boxes.run", Json(new { save, tool = "DeleteAll" })));
            Assert.Empty(Present(save));
            var state = Ok(Call("import.file", Json(new { save, name = "boxes.bin" }), data));
            Assert.Equal(box is null || boxes == 1 ? boxes : 1, state.GetProperty("boxes").GetInt32());
            Assert.Equal(3, Items(state).Length);
            Assert.Equal(3, Put(save, "exact").GetProperty("count").GetInt32());
            Assert.Equal(before, All());
            Undo(save);
            Undo(save);
        }
        Close(save);
    }

    /// <summary>AC-012.</summary>
    [Theory, MemberData(nameof(AllTypes))]
    public void A_Showdown_set_comes_back_the_same(SaveFileType type)
    {
        var save = OpenNamed(type);
        var all = PokemonEditorTests.GetList(save, "species").Where(id => id > 0).ToArray();
        var moves = PokemonEditorTests.GetList(save, "moves").Where(id => id > 0).ToArray();
        var items = PokemonEditorTests.GetList(save, "items").Where(id => id > 0).ToArray();
        var texts = new List<string>();
        for (var i = 0; i < 12; i++)
        {
            Load(save, i);
            Set(save, "main", "species", all[(i * 37) % all.Length]);
            Set(save, "main", "level", 1 + (i * 9));
            for (var move = 0; move < 4; move++)
                Set(save, "moves", $"move{move}", moves[((i * 31) + (move * 17)) % moves.Length]);
            if (Data(save).Generation > 1 && i % 2 == 0 && items.Length > 0)
                TrySet(save, "main", "item", items[(i * 13) % items.Length]);
            if (i == 5)
                TrySet(save, "main", "nickname", Data(save) is SAV1StadiumJ or SAV2 { Japanese: true } or SAV1 { Japanese: true } ? "アイ" : "Ab");
            var stats = Fields(Page(save, "stats"));
            foreach (var (id, field) in stats.Where(entry => entry.Key.StartsWith("iv") || entry.Key.StartsWith("ev")))
            {
                if (field.GetProperty("kind").GetString() == "int" && !(field.TryGetProperty("disabled", out var disabled) && disabled.GetBoolean()))
                    TrySet(save, "stats", id, Math.Min(field.GetProperty("max").GetInt32(), (i * 4) + (id.StartsWith("ev") ? 4 : 0)));
            }
            Store(save);
            texts.Add(Showdown(save, SlotAt(i)));
        }

        var list = Ok(Call("export.text", Json(new { save, what = "box", box = 0 })));
        Assert.Equal(12, list.GetProperty("count").GetInt32());
        var imported = ImportText(save, string.Join("\n\n", texts));
        Assert.Equal(12, imported.Length);
        Assert.All(imported, item => Assert.True(Problem(item) is null && Notes(item).Length == 0, item.ToString()));
        Put(save, "clear");
        var differences = new List<string>();
        for (var i = 0; i < 12; i++)
        {
            var again = Showdown(save, SlotAt(i));
            if (again != texts[i])
                differences.Add($"{texts[i]}\n---\n{again}\n");
        }
        output.WriteLine(texts[2]);
        Assert.True(differences.Count == 0, $"{differences.Count} differ\n{string.Join('\n', differences)}");
        Close(save);

        SlotRef SlotAt(int index) => At(index / Data(save).BoxSlotCount, index % Data(save).BoxSlotCount);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void A_QR_code_comes_back_the_same(SaveFileType type)
    {
        var save = Fill(type);
        var at = At(0, Data(save).GetBoxData(0).ToList().FindIndex(pk => pk.Species != 0));
        var code = Ok(Call("export.qr", Json(new { save, at })));
        Assert.NotEmpty(code.GetProperty("lines").EnumerateArray());
        var (pixels, width, height) = Png.Read(Take(code));
        var item = Assert.Single(Items(Ok(Call("import.picture", Json(new { save, name = "qr.png", width, height }), pixels))));
        Assert.True(Problem(item) is null && Notes(item).Length == 0, item.ToString());
        Put(save, "clear");
        Assert.Equal(Content(SlotAccess.Read(Reference(), at)), Content(Assert.Single(Present(save))));
        Close(save);

        SaveFile Reference()
        {
            Undo(save);
            var data = Data(save);
            Redo(save);
            return data;
        }
    }

    [Fact]
    public void Photos_of_QR_codes_can_be_read()
    {
        var save = Fill(SaveFileType.B2W2);
        var (pixels, size, _) = Png.Read(Take(Ok(Call("export.qr", Json(new { save, at = At(0, 0) })))));
        // Smaller, turned, darker, unevenly lit and with a border, like a photo.
        var side = size + 200;
        var photo = new byte[side * side];
        var angle = 0.12;
        for (var y = 0; y < side; y++)
        {
            for (var x = 0; x < side; x++)
            {
                var (dx, dy) = (x - (side / 2.0), y - (side / 2.0));
                var (u, v) = ((int)((dx * Math.Cos(angle)) + (dy * Math.Sin(angle)) + (size / 2.0)), (int)((dy * Math.Cos(angle)) - (dx * Math.Sin(angle)) + (size / 2.0)));
                var value = u >= 0 && v >= 0 && u < size && v < size ? pixels[(v * size) + u] : 200;
                photo[(y * side) + x] = (byte)(30 + (value * 0.5) + (x * 60 / side));
            }
        }
        var item = Assert.Single(Items(Ok(Call("import.picture", Json(new { save, name = "photo.jpg", width = side, height = side }), photo))));
        Assert.Null(Problem(item));
        Forget(save);
        item = Assert.Single(Items(Ok(Call("import.picture", Json(new { save, name = "wall.jpg", width = 100, height = 100 }), new byte[100 * 100]))));
        Assert.StartsWith("No QR code", Problem(item));
        Assert.Equal("bad_request", ErrorCode(Call("import.picture", Json(new { save, name = "", width = 100, height = 101 }), new byte[100 * 100])));
        Close(save);
    }

    /// <summary>AC-011: real Pokémon of every format, into every kind of save.</summary>
    [Theory, MemberData(nameof(AllTypes))]
    public void Pokemon_from_other_games_are_converted_or_there_is_a_reason(SaveFileType type)
    {
        var folder = LegalityFilesTests.Download("pkhex/Tests/PKHeX.Core.Tests/Legality/Legal");
        if (!Directory.Exists(folder))
            Assert.Skip("Run `mise run test-data` first.");
        var save = OpenNamed(type);
        var (converted, same, refused) = (0, 0, new Dictionary<string, int>());
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Order())
        {
            foreach (var item in Import(save, Path.GetFileName(file), File.ReadAllBytes(file)))
            {
                if (Problem(item) is { } problem)
                {
                    Assert.False(string.IsNullOrWhiteSpace(problem));
                    Assert.DoesNotContain("damaged", problem);
                    Assert.DoesNotContain("Cannot convert", problem); // PKHeX's messages are about file formats
                    var kind = $"{Path.GetExtension(file)}: {problem[(problem.IndexOf(':') + 1)..]}";
                    refused[kind] = refused.GetValueOrDefault(kind) + 1;
                }
                else if (Notes(item).Any(note => note.StartsWith("Converted")))
                    converted++;
                else
                    same++;
            }
            if (Sessions.Get(save).Import!.Items.Any(item => item.Pokemon is not null))
                Put(save, "clear");
            Forget(save);
            Assert.All(Present(save), pk => Assert.Equal(Data(save).PKMType, pk.GetType()));
        }
        output.WriteLine($"{converted} converted, {same} as they were, {refused.Values.Sum()} refused");
        foreach (var (problem, count) in refused)
            output.WriteLine($"{count} {problem}");
        Assert.True(converted + same > 0);
        Close(save);
    }

    [Fact]
    public void Mystery_Gifts_become_Pokemon()
    {
        (SaveFileType Type, DataMysteryGift[] Gifts)[] all =
        [
            (SaveFileType.HGSS, EncounterEvent.MGDB_G4), (SaveFileType.B2W2, EncounterEvent.MGDB_G5), (SaveFileType.AO, EncounterEvent.MGDB_G6),
            (SaveFileType.USUM, EncounterEvent.MGDB_G7), (SaveFileType.LGPE, EncounterEvent.MGDB_G7GG), (SaveFileType.SWSH, EncounterEvent.MGDB_G8),
            (SaveFileType.LA, EncounterEvent.MGDB_G8A), (SaveFileType.BDSP, EncounterEvent.MGDB_G8B), (SaveFileType.SV, EncounterEvent.MGDB_G9), (SaveFileType.ZA, EncounterEvent.MGDB_G9A),
        ];
        foreach (var (type, gifts) in all)
        {
            var save = OpenNamed(type);
            var (pokemon, others) = (0, 0);
            foreach (var gift in gifts.Where((_, index) => index % Math.Max(1, gifts.Length / 40) == 0))
            {
                var item = Assert.Single(Import(save, $"gift.{gift.Extension}", gift.Write().ToArray()));
                if (gift.IsEntity)
                {
                    pokemon++;
                    Assert.True(Problem(item) is null, $"{type} {gift.CardTitle}: {item}");
                    Assert.Equal(gift.Species, item.GetProperty("pokemon").GetProperty("speciesId").GetInt32());
                }
                else
                {
                    others++;
                    Assert.Contains("not a Pokémon", Problem(item));
                }
                Forget(save);
            }
            output.WriteLine($"{type}: {pokemon} Pokémon, {others} others");
            Assert.True(pokemon > 0);
            Close(save);
        }
    }

    [Fact]
    public void Teams_and_GO_Pokemon_can_be_imported()
    {
        // A battle video of generation 6, opened in a generation 7 save.
        var video = new byte[BattleVideo6.SIZE];
        video[0xE18] = 1;
        PK6[] team = [.. Enumerable.Range(1, 6).Select(species => new PK6 { Species = (ushort)species, CurrentLevel = 50, OriginalTrainerName = "Red" })];
        foreach (var pk in team)
            pk.RefreshChecksum();
        new BattleVideo6(video) { PlayerTeams = [team, [.. team.Select(_ => new PK6())], [.. team.Select(_ => new PK6())], [.. team.Select(_ => new PK6())]] };
        var save = OpenNamed(SaveFileType.USUM);
        var items = Import(save, "video", video);
        Assert.Equal(6, items.Length);
        Assert.All(items, item => Assert.Equal("Converted from generation 6.", Assert.Single(Notes(item))));
        Put(save);
        Assert.Equal([1, 2, 3, 4, 5, 6], Present(save).Select(pk => (int)pk.Species));
        Assert.All(Present(save), pk => Assert.IsType<PK7>(pk)); // PKHeX for Windows stores the original format here
        Close(save);

        var rental = new RentalTeam9(new byte[RentalTeam9.SIZE]);
        for (var i = 0; i < 6; i++)
        {
            var pk = new PK9 { Species = (ushort)Species.Pikachu, CurrentLevel = 50, OriginalTrainerName = "Red", EncryptionConstant = (uint)i };
            pk.RefreshChecksum();
            rental.SetSlot(i, pk);
        }
        save = OpenNamed(SaveFileType.SV);
        Assert.Equal(6, Import(save, "team", rental.Data.ToArray()).Count(item => Problem(item) is null));
        Close(save);

        var go = new GP1();
        go.Data[0x28] = (byte)Species.Eevee;
        BitConverter.TryWriteBytes(go.Data[0x30..], 25f);
        BitConverter.TryWriteBytes(go.Data[0x74..], 20230405);
        save = OpenNamed(SaveFileType.LGPE);
        var eevee = Assert.Single(Import(save, "eevee.gp1", go.Data.ToArray()));
        Assert.Equal("Eevee", eevee.GetProperty("pokemon").GetProperty("species").GetString());
        Assert.Equal(25, eevee.GetProperty("pokemon").GetProperty("level").GetInt32());
        Close(save);
    }

    [Fact]
    public void Files_that_are_something_else_are_refused_with_a_reason()
    {
        var save = Fill(SaveFileType.SV);
        var random = new Random(1);
        foreach (var length in (int[])[0, 1, 0x20, 100, 136, 232, 260, 328, 344, 376, 432, 0x2A0, 1000, 5000, 344 * 30, 0x2E60, 0x844])
        {
            foreach (var extension in (string[])["", ".txt", ".pk1", ".pk4", ".pk9", ".wc6", ".pgt", ".zip", ".bin"])
            {
                var data = new byte[length];
                random.NextBytes(data);
                var item = Import(save, "file" + extension, data)[^1];
                Assert.True(Problem(item) is not null || Notes(item).Length > 0, $"{length}{extension}: {item}");
                Forget(save);
            }
        }
        Assert.Contains("save", Problem(Assert.Single(Import(save, "main", Blanks.Create(SaveFileType.B2W2)))));
        Forget(save);
        Assert.StartsWith("This archive", Problem(Assert.Single(Import(save, "a.zip", [.. "PK\x3\x4"u8, .. new byte[100]]))));
        Assert.Equal("boxes_full", ErrorCode(TryPut(save))); // nothing usable
        Forget(save);
        Assert.Equal("no_import", ErrorCode(TryPut(save)));
        Assert.Equal("Eevee", Assert.Single(ImportText(save, "Eevee")).GetProperty("pokemon").GetProperty("species").GetString());
        Assert.Equal("no_import", ErrorCode(TryPut(save, "exact")));
        Assert.Equal("bad_request", ErrorCode(TryPut(save, "other")));
        Close(save);
    }

    [Fact]
    public void Full_boxes_take_what_fits()
    {
        var save = Fill(SaveFileType.B2W2);
        var last = Data(save).BoxCount - 1;
        ImportText(save, string.Join("\n\n", Enumerable.Repeat("Pikachu", 40)));
        var stored = Put(save, box: last);
        Assert.Equal((30, 10), (stored.GetProperty("count").GetInt32(), stored.GetProperty("skipped").GetInt32()));
        Assert.Equal(last, stored.GetProperty("save").GetProperty("currentBox").GetInt32());
        ImportText(save, "Pikachu");
        Assert.Equal("boxes_full", ErrorCode(TryPut(save, box: last)));

        // They fill gaps before they go to the next box.
        Assert.Equal(1, Put(save).GetProperty("count").GetInt32());
        Assert.Equal((int)Species.Pikachu, Data(save).GetBoxSlotAtIndex(0, 1).Species);
        Close(save);
    }

    [Fact]
    public void An_imported_Pokemon_can_be_edited_before_it_is_stored()
    {
        var save = Fill(SaveFileType.B2W2);
        var before = Contents(save);
        ImportText(save, "Sparky (Pikachu) @ Light Ball\nLevel: 42\n- Thunderbolt");
        var state = Ok(Call("import.edit", Json(new { save, item = 0 })));
        Assert.True(state.GetProperty("dirty").GetBoolean());
        Assert.Equal("Sparky", state.GetProperty("nickname").GetString());
        Assert.Equal(1, state.GetProperty("at").GetProperty("slot").GetInt32()); // the first gap
        Assert.Equal(before, Contents(save));
        Set(save, "main", "level", 43);
        Store(save);
        Assert.Equal((42 + 1, "Sparky"), (Data(save).GetBoxSlotAtIndex(0, 1).CurrentLevel, Data(save).GetBoxSlotAtIndex(0, 1).Nickname));

        // Over another Pokémon, which stays until the edit is stored.
        ImportText(save, "Eevee");
        state = Ok(Call("import.edit", Json(new { save, item = 0, at = At(0, 0) })));
        Assert.True(state.GetProperty("dirty").GetBoolean());
        Assert.False(state.GetProperty("isNew").GetBoolean());
        Assert.NotEqual((int)Species.Eevee, Data(save).GetBoxSlotAtIndex(0, 0).Species);
        Store(save);
        Assert.Equal((int)Species.Eevee, Data(save).GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal("no_import", ErrorCode(Call("import.edit", Json(new { save, item = 0 }))));
        Close(save);
    }

    [Fact]
    public void Showdown_text_with_problems_says_what_was_left_out()
    {
        var save = OpenNamed(SaveFileType.B2W2);
        var items = ImportText(save, """
            === [gen5ou] My team ===

            Pikachu (F) @ Light Ball
            Level: 50
            Something: else
            - Thunderbolt

            Nonsense
            Level: 5

            Sprigatito @ Life Orb
            - Leafage

            Bulbasaur
            - Leafage
            - Tackle
            """);
        Assert.Equal(4, items.Length); // PKHeX's own function stops at the second one
        Assert.Contains("Something", Assert.Single(Notes(items[0])));
        Assert.Contains("unknown species", Problem(items[1]));
        Assert.Contains("Sprigatito does not exist in this game", Problem(items[2]));
        Assert.Contains("moves do not exist", Assert.Single(Notes(items[3])));
        Put(save);
        Assert.Equal((ushort)Move.Tackle, Data(save).GetBoxSlotAtIndex(0, 1).Move1);
        Assert.Contains("no Showdown set", Problem(ImportText(save, " \n\n")[^1]));
        Close(save);
    }

    [Fact]
    public void A_set_can_be_applied_to_the_Pokemon_in_the_editor()
    {
        var save = Fill(SaveFileType.SV);
        Load(save);
        var reply = Ok(Call("pokemon.import", Json(new { save, page = "main", text = "Pikachu @ Light Ball\nTera Type: Flying\nTimid Nature\nEVs: 252 SpA / 252 Spe\n- Thunderbolt" })));
        Assert.Empty(reply.GetProperty("notes").EnumerateArray());
        Assert.True(reply.GetProperty("pokemon").GetProperty("dirty").GetBoolean());
        var text = Showdown(save, null);
        Assert.Matches(@"^Pikachu( \([MF]\))? @ Light Ball\n", text);
        Assert.Contains("Tera Type: Flying", text);
        Assert.Contains("Timid", text);
        Assert.EndsWith(".pk9", ExportFile(save, null).Name);
        Assert.Equal("invalid_set", ErrorCode(Call("pokemon.import", Json(new { save, page = "main", text = "hello" }))));
        Assert.Equal(text, Showdown(save, null)); // nothing changed
        Close(save);
    }

    [Fact]
    public void Team_links_are_recognised_but_not_opened()
    {
        string? Url(string text) => Ok(Call("import.link", Json(new { text }))).TryGetProperty("url", out var url) ? url.GetString() : null;
        Assert.Equal("https://pokepast.es/0123456789abcdef/raw", Url(" https://pokepast.es/0123456789abcdef\n"));
        Assert.Equal("https://play.pokemonshowdown.com/api/getteam?teamid=123&raw=1", Url("https://psim.us/t/123"));
        Assert.Null(Url("https://example.com/0123456789abcdef"));
        Assert.Null(Url("Pikachu"));
        string Reply(string text) => Ok(Call("import.reply", Json(new { text }))).GetProperty("text").GetString()!;
        Assert.Equal("Pikachu\n- Surf", Reply("Pikachu\n- Surf"));
        Assert.Equal("Pikachu\n- Surf", Reply("""]{"teamid":"1","team":"Pikachu\n- Surf\n","private":null}""").ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Exports_do_not_change_the_save()
    {
        var save = Fill(SaveFileType.AO);
        var (before, version) = Export(save);
        Ok(Call("save.exported", Json(new { save, version })));
        ExportFile(save, At(0, 0));
        Showdown(save, At(0, 0));
        Take(Ok(Call("export.qr", Json(new { save, at = At(0, 0) }))));
        Take(Ok(Call("export.boxes", Json(new { save, emptySlots = true }))));
        Take(Ok(Call("export.boxData", Json(new { save }))));
        Assert.Equal(0, Ok(Call("export.text", Json(new { save, what = "party" }))).GetProperty("count").GetInt32());
        Assert.Equal(before, Export(save).Data);
        Assert.False(Dirty(Info(save)));
        Assert.Equal("empty_slot", ErrorCode(Call("export.pokemon", Json(new { save, at = At(0, 1) }))));
        Ok(Call("pokemon.close", Json(new { save })));
        Assert.Equal("no_pokemon", ErrorCode(Call("export.pokemon", Json(new { save }))));
        Assert.Equal("empty_box", ErrorCode(Call("export.boxes", Json(new { save, box = 5 }))));
        Close(save);
    }
}

/// <summary>Reads the pictures that the bridge makes: one bit for each pixel.</summary>
internal static class Png
{
    public static (byte[] Pixels, int Width, int Height) Read(byte[] png)
    {
        Assert.Equal(0x89, png[0]);
        var (width, height, compressed) = (0, 0, new MemoryStream());
        for (var at = 8; at < png.Length;)
        {
            var length = (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(at));
            var kind = Encoding.ASCII.GetString(png, at + 4, 4);
            var body = png.AsSpan(at + 8, length);
            if (kind == "IHDR")
            {
                (width, height) = ((int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(body), (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(body[4..]));
                Assert.Equal((1, 0), (body[8], body[9])); // bits, grey
            }
            else if (kind == "IDAT")
            {
                compressed.Write(body);
            }
            at += length + 12;
        }
        compressed.Position = 0;
        using var lines = new ZLibStream(compressed, CompressionMode.Decompress);
        var pixels = new byte[width * height];
        var line = new byte[1 + ((width + 7) / 8)];
        for (var y = 0; y < height; y++)
        {
            lines.ReadExactly(line);
            Assert.Equal(0, line[0]); // no filter
            for (var x = 0; x < width; x++)
                pixels[(y * width) + x] = (line[1 + (x / 8)] & (0x80 >> (x % 8))) != 0 ? (byte)255 : (byte)0;
        }
        return (pixels, width, height);
    }
}
