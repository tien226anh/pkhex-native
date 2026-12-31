using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>What changes along with a field, and what must not change.</summary>
public class PokemonRulesTests
{
    /// <summary>One game for every Pokémon format that PKHeX can start a save for.</summary>
    private static readonly GameVersion[] Games =
    [
        GameVersion.YW, GameVersion.C, GameVersion.E, GameVersion.HG, GameVersion.B2, GameVersion.OR, GameVersion.UM,
        GameVersion.GP, GameVersion.SW, GameVersion.BD, GameVersion.PLA, GameVersion.VL, GameVersion.ZA,
    ];
    public static TheoryData<GameVersion> AllGames => [.. Games];

    /// <summary>Slot 0 has a legal Pokémon, slot 1 an illegal shiny Pikachu, the rest is empty.</summary>
    internal static int OpenSample(GameVersion version)
    {
        // PKHeX's own blank saves cannot be written for most games.
        var type = version.SaveFileType;
        var choice = SaveTypes.Get(type).Id;
        var blank = SaveReader.Read(Blanks.Create(type), "main", choice).Opened!.Save;
        blank.Language = (int)LanguageID.English;
        blank.Version = version;
        (blank.OT, blank.TID16, blank.SID16) = ("Ash", 12345, 4321);
        Samples.Fill(blank);
        return Open(blank.Write().ToArray(), "main", choice);
    }

    private static int Reopen(int save) =>
        Open(Export(save).Data, "main", Sessions.Get(save).Opened.Choice);

    private static PKM Stored(int save, int slot) => Sessions.Get(save).Save.GetBoxSlotAtIndex(0, slot);

    [Theory, MemberData(nameof(AllGames))]
    public void Storing_without_changes_does_nothing(GameVersion version)
    {
        var save = OpenSample(version);
        var before = Export(save).Data;
        foreach (var slot in (int[])[0, 1])
        {
            var state = Load(save, slot);
            foreach (var page in Pages(state))
                Page(save, page);
            Set(save, "main", "level", state.GetProperty("level").GetInt32()); // the same as before
        }
        Assert.False(Info(save).GetProperty("canUndo").GetBoolean());
        Assert.Equal(before, Export(save).Data);
        Close(save);
    }

    [Theory, MemberData(nameof(AllGames))]
    public void Changes_are_in_the_exported_file_and_nothing_else_is(GameVersion version)
    {
        var save = OpenSample(version);
        var neighbour = Stored(save, 0).Data.ToArray();
        Load(save, 1);
        Set(save, "main", "nickname", "Bolt");
        Set(save, "main", "level", 42);
        Set(save, "stats", "iv.atk", 7);
        Set(save, "moves", "move0", (int)Move.ThunderWave);
        Assert.True(Dirty(Info(save)));

        var again = Reopen(save);
        var main = Load(again, 1);
        Assert.Equal(("Bolt", "42"), (Value(main, "nickname"), Value(main, "level")));
        Assert.Equal("7", Value(Page(again, "stats"), "iv.atk"));
        Assert.Equal($"{(int)Move.ThunderWave}", Value(Page(again, "moves"), "move0"));
        Assert.Equal(neighbour, Stored(again, 0).Data.ToArray());
        Close(again);

        // Every change is a step to undo.
        Undo(save);
        Assert.Equal((false, 7), (Stored(save, 1).Move1 == (int)Move.ThunderWave, Stored(save, 1).IV_ATK));
        for (var i = 0; i < 3; i++)
            Undo(save);
        Assert.Equal("Sparky", Stored(save, 1).Nickname);
        Redo(save);
        Assert.Equal("Bolt", Stored(save, 1).Nickname);
        Close(save);
    }

    [Theory, MemberData(nameof(AllGames))]
    public void An_empty_slot_starts_a_new_Pokemon(GameVersion version)
    {
        var save = OpenSample(version);
        var state = Load(save, 5);
        Assert.True(state.GetProperty("isNew").GetBoolean());
        Set(save, "main", "species", (int)Species.Pikachu);
        var stored = Page(save, "main");
        Assert.False(stored.GetProperty("isNew").GetBoolean());

        // Some games keep their boxes without gaps.
        var pk = version is GameVersion.YW or GameVersion.C or GameVersion.GP ? Sessions.Get(save).Save.GetBoxData(0).Last(pk => pk.Species != 0) : Stored(save, 5);
        Assert.Equal((ushort)Species.Pikachu, pk.Species);
        Assert.Equal("Ash", pk.OriginalTrainerName);
        Close(save);
    }

    [Theory, MemberData(nameof(AllGames))]
    public void Every_species_and_form_can_be_chosen(GameVersion version)
    {
        var save = OpenSample(version);
        Load(save, 5);
        var options = Ok(Call("list.get", JsonSerializer.Serialize(new { save, list = "species" }))).GetProperty("options");
        foreach (var option in options.EnumerateArray())
        {
            var species = option.GetProperty("value").GetInt32();
            if (species == 0)
                continue;
            var state = Set(save, "main", "species", species);
            Assert.Equal(species, state.GetProperty("speciesId").GetInt32());
            if (!Fields(state).TryGetValue("form", out var form))
                continue;
            foreach (var choice in form.GetProperty("options").EnumerateArray().Take(4))
            {
                var value = choice.GetProperty("value").GetInt32();
                var reply = TrySet(save, "main", "form", value);
                // These lose their form in the boxes of Generation 6.
                if (version == GameVersion.OR && value > 0 && (Species)species is Species.Furfrou or Species.Hoopa)
                    Assert.Contains("party", reply.GetProperty("error").GetProperty("message").GetString());
                else
                    Assert.Equal($"{value}", Value(Ok(reply), "form"));
            }
        }
        Close(save);
    }

    /// <summary>PKHeX looks for a random PID that fits, which must never take forever.</summary>
    [Theory, InlineData(GameVersion.E), InlineData(GameVersion.HG), InlineData(GameVersion.B2)]
    public void Gender_nature_and_shininess_can_be_changed_for_every_species(GameVersion version)
    {
        var save = OpenSample(version);
        Load(save, 5);
        for (var species = 1; species <= Sessions.Get(save).Save.MaxSpeciesID; species++)
        {
            Set(save, "main", "species", species);
            var nature = species % 25;
            var state = Set(save, "main", "nature", nature);
            foreach (var gender in Fields(state)["gender"].GetProperty("options").EnumerateArray().Select(option => option.GetProperty("value").GetInt32()))
            {
                state = Set(save, "main", "gender", gender);
                Assert.Equal((species, $"{gender}", $"{nature}"), (species, Value(state, "gender"), Value(state, "nature")));
            }
            state = Act(save, "main", "shiny");
            Assert.True(state.GetProperty("shiny").GetBoolean());
            Assert.Equal($"{nature}", Value(state, "nature"));
            state = Act(save, "main", "notShiny");
            Assert.False(state.GetProperty("shiny").GetBoolean());
        }
        Close(save);
    }

    [Theory, MemberData(nameof(PokemonEditorTests.AllTypes), MemberType = typeof(PokemonEditorTests))]
    public void A_new_Pokemon_is_named_after_its_species(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        Sessions.Get(save).Save.OT = "ASH"; // without a trainer, PKHeX takes the ones of generation 1 for Korean
        Load(save, 0);
        foreach (var species in new[] { Species.Pikachu, Species.Eevee })
        {
            var name = Value(Set(save, "main", "species", (int)species), "nickname")!;
            Assert.False(SpeciesName.IsNicknamedAnyLanguage((ushort)species, name, Sessions.Get(save).Save.Context), $"{species} is named {name}");
        }
        Close(save);
    }

    [Fact]
    public void A_changed_species_updates_what_depends_on_it()
    {
        var save = OpenSample(GameVersion.SW);
        Load(save, 5);
        var state = Set(save, "main", "species", (int)Species.Pikachu);
        Assert.Equal("Pikachu", Value(state, "nickname"));
        Set(save, "main", "nickname", "Bolt");
        state = Set(save, "main", "species", (int)Species.Magnemite);
        Assert.Equal("Bolt", Value(state, "nickname")); // a real nickname stays
        Assert.Equal("2", Value(state, "gender")); // it has none
        state = Set(save, "main", "nicknamed", false);
        Assert.Equal("Magnemite", Value(state, "nickname"));

        Set(save, "main", "level", 30);
        state = Page(save, "main");
        Assert.Equal($"{Experience.GetEXP(30, PersonalTable.SWSH[(int)Species.Magnemite].EXPGrowth)}", Value(state, "exp"));
        Close(save);
    }

    [Fact]
    public void Eggs_can_be_made_and_hatched()
    {
        var save = OpenSample(GameVersion.SW);
        Load(save, 5);
        Set(save, "main", "species", (int)Species.Pichu);
        var state = Set(save, "main", "egg", true);
        Assert.True(state.GetProperty("egg").GetBoolean());
        Assert.Equal("Egg", Value(state, "nickname"));
        Assert.Equal("True", Value(Page(save, "met"), "metAsEgg"));
        state = Set(save, "main", "egg", false);
        Assert.False(state.GetProperty("egg").GetBoolean());
        Assert.Equal("Pichu", Value(state, "nickname"));
        Close(save);
    }

    [Fact]
    public void A_change_that_fails_changes_nothing()
    {
        var save = OpenSample(GameVersion.SW);
        var before = Load(save, 1).ToString();
        (string Page, string Field, object? Value, string Error)[] attempts =
        [
            ("main", "species", "Pikachu", "invalid_value"), ("main", "species", 9999, "invalid_value"), ("main", "species", null, "invalid_value"),
            ("main", "nickname", "A name that is far too long", "invalid_value"), ("main", "pid", "XYZ", "invalid_value"),
            ("met", "metDate", "2026-02-30", "invalid_value"), ("main", "nothing", 1, "invalid_field"), ("nothing", "species", 1, "invalid_page"),
        ];
        foreach (var (page, field, value, error) in attempts)
            Assert.Equal((field, error), (field, ErrorCode(TrySet(save, page, field, value))));
        Assert.Equal(before, Page(save, "main").ToString());
        Close(save);
    }

    [Fact]
    public void Numbers_out_of_range_are_limited()
    {
        var save = OpenSample(GameVersion.SW);
        Load(save, 1);
        Assert.Equal("100", Value(Set(save, "main", "level", 5000), "level"));
        Assert.Equal("0", Value(Set(save, "stats", "iv.atk", -3), "iv.atk"));
        Close(save);
    }

    [Fact]
    public void Fields_that_a_game_lacks_are_not_shown()
    {
        string[] Ids(GameVersion version, string page)
        {
            var save = OpenSample(version);
            var state = Load(save, 0, page);
            Close(save);
            return state.TryGetProperty("page", out var open) && open.ValueKind != JsonValueKind.Null ? [.. Fields(state).Keys] : [];
        }
        var red = Ids(GameVersion.YW, "main");
        Assert.All(["nature", "ability", "item", "gender", "friendship", "egg", "pid", "form"], id => Assert.DoesNotContain(id, red));
        Assert.Contains("catchRate", red);
        Assert.Empty(Ids(GameVersion.YW, "met"));
        Assert.Empty(Ids(GameVersion.E, "memories"));
        Assert.DoesNotContain("item", Ids(GameVersion.GP, "main"));
        Assert.DoesNotContain("statNature", Ids(GameVersion.UM, "main"));
        Assert.Contains("statNature", Ids(GameVersion.SW, "main"));
        Assert.Empty(Ids(GameVersion.SW, "training"));
        Assert.NotEmpty(Ids(GameVersion.OR, "training"));
        Assert.NotEmpty(Ids(GameVersion.SW, "records"));
        Assert.NotEmpty(Ids(GameVersion.PLA, "shop"));
        Assert.NotEmpty(Ids(GameVersion.ZA, "plus"));
    }

    [Theory, MemberData(nameof(AllGames))]
    public void Suggestions_remove_problems(GameVersion version)
    {
        var save = OpenSample(version);
        Load(save, 0);
        // Break a legal Pokémon in the ways that the suggestions are for.
        Set(save, "moves", "move0", (int)Move.Splash);
        if (Sessions.Get(save).Save.Generation >= 3)
            Set(save, "met", "metLevel", 99);
        var state = Page(save, "legality");
        Assert.False(state.GetProperty("legal").GetBoolean());
        foreach (var id in (string[])["suggestMet", "suggestRelearn", "suggestMoves", "suggestBall", "suggestPlus", "suggestAvs", "suggestObedience", "ribbonsFix"])
        {
            if (Action(state, id) is { } action && !action.GetProperty("disabled").GetBoolean())
                state = Act(save, "legality", id);
        }
        Assert.True(state.GetProperty("legal").GetBoolean(), state.GetProperty("page").ToString());
        Close(save);
    }

    [Theory, MemberData(nameof(AllGames))]
    public void The_suggested_moves_are_the_ones_that_are_applied(GameVersion version)
    {
        var save = OpenSample(version);
        for (var i = 0; i < 10; i++)
        {
            Load(save, 0);
            Set(save, "moves", "move0", (int)Move.Splash);
            var question = Action(Page(save, "legality"), "suggestMoves")!.Value.GetProperty("confirm").GetString()!;
            Act(save, "legality", "suggestMoves");
            var moves = Page(save, "moves");
            var names = Enumerable.Range(0, 4).Select(move => Fields(moves)[$"move{move}"].GetProperty("display").GetString()).Where(name => name != "(None)");
            Assert.Equal($"Change the moves to {string.Join(", ", names)}?", question);
        }
        Close(save);
    }

    [Theory, MemberData(nameof(AllGames))]
    public void Every_problem_that_PKHeX_finds_is_listed(GameVersion version)
    {
        var save = OpenSample(version);
        var state = Load(save, 1, "legality");
        var expected = new LegalityAnalysis(Stored(save, 1), StorageSlotType.Box).Report().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var problems = state.GetProperty("page").GetProperty("sections")[0].GetProperty("text").EnumerateArray().Select(line => line.GetString());
        Assert.Equal(expected, problems);
        Close(save);
    }

    [Fact]
    public void Legal_moves_are_known()
    {
        var save = OpenSample(GameVersion.SW);
        Load(save, 5);
        Set(save, "main", "species", (int)Species.Pikachu);
        Set(save, "main", "level", 50);
        var moves = Ok(Call("pokemon.legalMoves", $$"""{"save":{{save}}}""")).GetProperty("moves").EnumerateArray().Select(move => move.GetInt32()).ToList();
        Assert.Contains((int)Move.Thunderbolt, moves);
        Assert.DoesNotContain((int)Move.Spore, moves);
        Close(save);
    }

    [Fact]
    public void Technical_records_that_a_species_cannot_learn_are_marked()
    {
        var save = OpenSample(GameVersion.SW);
        Load(save, 5);
        Set(save, "main", "species", (int)Species.Pikachu);
        var records = Fields(Page(save, "records")).Values.ToDictionary(field => field.GetProperty("label").GetString()!, field => field.TryGetProperty("mark", out var mark) ? mark.GetString() : null);
        Assert.Null(records["008 Thunderbolt"]);
        Assert.Equal("Cannot learn", records["003 Hydro Pump"]);
        Close(save);
    }

    [Fact]
    public void A_locked_slot_is_not_written()
    {
        var save = OpenSample(GameVersion.UM);
        var team = Sessions.Get(save).Save;
        ((SAV7)team).BoxLayout.TeamSlots[0] = 1;
        ((SAV7)team).BoxLayout.SetIsTeamLocked(0, true);
        Load(save, 1);
        Assert.Equal("slot_locked", ErrorCode(TrySet(save, "main", "nickname", "Bolt")));
        Assert.Equal("Sparky", Stored(save, 1).Nickname);
        Assert.Equal("Sparky", Value(Page(save, "main"), "nickname")); // shows what is really there
        Close(save);
    }

    [Fact]
    public void Without_a_Pokemon_the_editor_methods_fail_cleanly()
    {
        var save = OpenSample(GameVersion.SW);
        Assert.Equal("no_pokemon", ErrorCode(TrySet(save, "main", "level", 5)));
        Load(save, 0);
        Ok(Call("pokemon.close", $$"""{"save":{{save}}}"""));
        Assert.Equal("no_pokemon", ErrorCode(TrySet(save, "main", "level", 5)));
        Assert.Equal("invalid_slot", ErrorCode(Call("pokemon.load", Json(new { save, at = At(0, 99) }))));
        Close(save);
    }

    [Fact]
    public void Text_can_be_hidden_behind_a_name_and_cleared()
    {
        var save = OpenSample(GameVersion.UM);
        Load(save, 1, "text");
        Set(save, "text", "layerSpecies", (int)Species.Charizard);
        var hidden = Value(Act(save, "text", "nicknameLayer"), "nicknameBytes")!;
        Assert.Equal("Sparky", Value(Page(save, "text"), "nickname"));
        // "Charizard" is longer, so its last letters show behind "Sparky" and the end mark.
        Assert.Contains("7200640000", hidden);
        var cleared = Value(Act(save, "text", "nicknameClear"), "nicknameBytes")!;
        Assert.DoesNotContain("72006400", cleared);
        Assert.Equal("Sparky", Value(Page(save, "text"), "nickname"));
        Close(save);
    }
}
