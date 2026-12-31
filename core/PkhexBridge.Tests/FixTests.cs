using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using Xunit;
using static Bridge;

/// <summary>The button that makes a Pokémon legal: first it shows what would change, then it does exactly that.</summary>
public class FixTests
{
    private static PKM First(int save) => Sessions.Get(save).Save.GetBoxSlotAtIndex(0, 0).Clone();
    private static JsonElement TryApply(int save) => Call("pokemon.fix.apply", Json(new { save }));

    private static (List<PokemonChange> Changes, string? Problem) Find(int save)
    {
        var fix = Ok(Call("pokemon.fix", Json(new { save })));
        return (fix.GetProperty("changes").Deserialize<List<PokemonChange>>(JsonSerializerOptions.Web)!,
            fix.TryGetProperty("problem", out var problem) ? problem.GetString() : null);
    }

    /// <summary>Opens a legal Pokémon and breaks it.</summary>
    private static int OpenBroken(GameVersion version, Action<PKM> mistake)
    {
        var save = PokemonRulesTests.OpenSample(version);
        var data = Sessions.Get(save).Save;
        var pk = data.GetBoxSlotAtIndex(0, 0);
        mistake(pk);
        pk.RefreshChecksum();
        data.SetBoxSlotAtIndex(pk, 0, 0, EntityImportSettings.None);
        Assert.False(Load(save).GetProperty("legal").GetBoolean());
        return save;
    }

    [Theory]
    [InlineData(GameVersion.C)]
    [InlineData(GameVersion.E)]
    [InlineData(GameVersion.HG)]
    [InlineData(GameVersion.B2)]
    [InlineData(GameVersion.OR)]
    [InlineData(GameVersion.UM)]
    [InlineData(GameVersion.GP)]
    [InlineData(GameVersion.SW)]
    [InlineData(GameVersion.BD)]
    [InlineData(GameVersion.PLA)]
    [InlineData(GameVersion.VL)]
    [InlineData(GameVersion.ZA)]
    public void It_does_exactly_what_it_has_shown_in_one_step(GameVersion version)
    {
        var save = OpenBroken(version, pk =>
        {
            pk.Move1 = (ushort)Move.Splash;
            pk.CurrentLevel = 1;
        });
        var broken = First(save);
        var (changes, problem) = Find(save);
        Assert.Null(problem);
        Assert.NotEmpty(changes);
        Assert.Equal(broken.Data.ToArray(), First(save).Data.ToArray()); // nothing has changed yet

        var changed = Ok(TryApply(save));
        Assert.True(changed.GetProperty("pokemon").GetProperty("legal").GetBoolean());
        Assert.Equal(changes, Changes.Find(broken, First(save), new Lists(Sessions.Get(save).Save)));
        Assert.True(changed.GetProperty("save").GetProperty("canUndo").GetBoolean());

        Assert.False(Undo(save).GetProperty("canUndo").GetBoolean());
        Assert.Equal(broken.Data.ToArray(), First(save).Data.ToArray());
        Close(save);
    }

    [Fact]
    public void It_is_refused_after_another_change()
    {
        var save = OpenBroken(GameVersion.B2, pk => pk.Move1 = (ushort)Move.Spore);
        Assert.Equal("pokemon_changed", ErrorCode(TryApply(save))); // nothing was shown yet
        Find(save);
        Set(save, "main", "nickname", "Other");
        var before = First(save);
        Assert.Equal("pokemon_changed", ErrorCode(TryApply(save)));
        Assert.Equal(before.Data.ToArray(), First(save).Data.ToArray());

        Find(save);
        Ok(TryApply(save));
        Assert.Equal("Other", First(save).Nickname);
        Assert.Equal("pokemon_changed", ErrorCode(TryApply(save))); // only once
        Close(save);
    }

    [Fact]
    public void Another_Pokemon_does_not_get_it()
    {
        var save = OpenBroken(GameVersion.B2, pk => pk.Move1 = (ushort)Move.Spore);
        Find(save);
        Load(save, 1);
        Assert.Equal("pokemon_changed", ErrorCode(TryApply(save)));
        Close(save);
    }

    [Fact]
    public void Without_a_solution_it_names_the_problem_and_changes_nothing()
    {
        // No game has an egg of a legendary Pokémon.
        var save = OpenBroken(GameVersion.B2, pk =>
        {
            pk.Species = (int)Species.Mewtwo;
            pk.IsEgg = true;
        });
        var before = First(save);
        var (changes, problem) = Find(save);
        Assert.Empty(changes);
        Assert.False(string.IsNullOrWhiteSpace(problem));
        Assert.Equal("pokemon_changed", ErrorCode(TryApply(save)));
        Assert.Equal(before.Data.ToArray(), First(save).Data.ToArray());
        Close(save);
    }

    [Fact]
    public void A_legal_one_has_nothing_to_change()
    {
        var save = PokemonRulesTests.OpenSample(GameVersion.B2);
        Load(save);
        var (changes, problem) = Find(save);
        Assert.Empty(changes);
        Assert.Null(problem);
        Close(save);
    }

    [Fact]
    public void What_the_user_may_miss_comes_first_and_is_marked()
    {
        var save = PokemonRulesTests.OpenSample(GameVersion.SW);
        var data = Sessions.Get(save).Save;
        var before = data.GetBoxSlotAtIndex(0, 0);
        before.SetShiny();
        before.Move1 = (ushort)Move.Spore;
        before.Ball = (byte)Ball.Master;
        var after = before.Clone();
        after.SetUnshiny();
        after.Move1 = (ushort)Move.Tackle;
        after.Ball = (byte)Ball.Poke;
        after.OriginalTrainerName = "Misty";
        after.CurrentLevel = (byte)(before.CurrentLevel + 1);
        var changes = Changes.Find(before, after, new Lists(Sessions.Get(save).Save));
        Assert.Equal(["Shiny", "Move", "Trainer", "Level"], changes.TakeWhile(change => change.Important).Select(change => change.Label));
        Assert.DoesNotContain(changes.SkipWhile(change => change.Important), change => change.Important);
        Assert.Contains(new PokemonChange("Shiny", "Yes", "No", true), changes);
        Assert.Contains(new PokemonChange("Move", "Spore", "Tackle", true), changes);
        Assert.Contains(new PokemonChange("Ball", "Master Ball", "Poké Ball"), changes);
        Close(save);
    }

    [Fact]
    public void Becoming_shiny_or_learning_a_move_is_no_loss()
    {
        var save = PokemonRulesTests.OpenSample(GameVersion.SW);
        var before = Sessions.Get(save).Save.GetBoxSlotAtIndex(0, 0);
        before.SetMoves([(ushort)Move.Tackle, 0, 0, 0]);
        var after = before.Clone();
        after.Move2 = (ushort)Move.Growl;
        after.SetShiny();
        Assert.DoesNotContain(Changes.Find(before, after, new Lists(Sessions.Get(save).Save)), change => change.Important);
        Close(save);
    }
}
