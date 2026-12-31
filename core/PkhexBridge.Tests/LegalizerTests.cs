using System.Diagnostics;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>Finding a legal version of a Pokémon that changes little.</summary>
public class LegalizerTests(ITestOutputHelper output)
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    /// <summary>Nothing may take much longer than the limit. The rest is for slow machines.</summary>
    private static readonly TimeSpan Longest = Limit + TimeSpan.FromSeconds(2);

    public static TheoryData<GameVersion> AllGames => PokemonRulesTests.AllGames;
    public static TheoryData<SaveFileType> TypesWithBoxes => [.. Blanks.Types.Where(HasBoxes)];

    private static bool HasBoxes(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var hasBoxes = Sessions.Get(save).Save.HasBox;
        Close(save);
        return hasBoxes;
    }

    /// <summary>A save without Pokémon, but with a trainer and a game, as every real one has.</summary>
    private static int OpenEmpty(SaveFileType type, bool virtualConsole = false)
    {
        var choice = SaveTypes.Get(type).Id;
        var save = Open(Blanks.Create(type), virtualConsole ? "sav.dat" : "main", choice);
        var data = Sessions.Get(save).Save;
        data.OT = "Ash";
        (data.TID16, data.SID16) = (12345, 4321);
        if (data.Language <= 0)
            data.Language = (int)LanguageID.English;
        if (!data.Version.IsValidSavedVersion() && data.Generation >= 6)
            data.Version = GameUtil.GetVersionsInGeneration(data.Context, data.Version).Last(version => version != GameVersion.GO);
        Sessions.Get(save).Activate();
        return save;
    }

    private static LegalityAnalysis Analyze(SaveFile save, PKM pk) => new(pk, save.Personal, StorageSlotType.Box);

    private (PKM? Found, string? Problem) Find(SaveFile save, PKM pk, string name)
    {
        var before = pk.Data.ToArray();
        var time = Stopwatch.StartNew();
        var legalizer = new Legalizer(save, StorageSlotType.Box, Limit);
        var found = legalizer.Find(pk);
        output.WriteLine($"{time.ElapsedMilliseconds,5} ms  {name}: {(found is null ? $"NOT FOUND, {legalizer.Problem}" : "found")}");
        Assert.True(time.Elapsed < Longest, name);
        Assert.Equal(before, pk.Data.ToArray());
        if (found is not null)
        {
            Assert.True(Analyze(save, found).Valid, $"{name}: {Analyze(save, found).Report()}");
            foreach (var change in Changes.Find(pk, found, new Lists(save)))
                output.WriteLine($"          {(change.Important ? "!" : " ")} {change.Label}: {change.Before} to {change.After}");
            Assert.False(found is IHomeTrack { HasTracker: true } && pk is not IHomeTrack { HasTracker: true }, name);
        }
        return (found, legalizer.Problem);
    }

    [Fact]
    public void Most_illegal_files_of_PKHeX_can_be_solved()
    {
        var path = Path.Combine(LegalityFilesTests.Folder(), "Illegal");
        if (!Directory.Exists(path))
            Assert.Skip("Run `mise run test-data` first.");
        var (solved, count) = (0, 0);
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Order())
        {
            var pk = EntityFormat.GetFromBytes(File.ReadAllBytes(file), EntityFileExtension.GetContextFromExtension(Path.GetExtension(file)))!;
            var type = LegalityFilesTests.Types[pk.GetType()];
            var save = OpenEmpty(type, virtualConsole: pk is GBPKM);
            count++;
            if (Find(Sessions.Get(save).Save, pk, Path.GetFileName(file)).Found is not null)
                solved++;
            Close(save);
        }
        output.WriteLine($"{solved} of {count}");
        Assert.True(solved >= 45, $"{solved} of {count}");
    }

    [Theory, MemberData(nameof(TypesWithBoxes))]
    public void A_new_Pikachu_can_be_made_legal_in_every_save(SaveFileType type)
    {
        var save = OpenEmpty(type);
        Load(save);
        Set(save, "main", "species", (int)Species.Pikachu);
        Set(save, "main", "level", 50);
        var data = Sessions.Get(save).Save;
        var pk = data.GetBoxSlotAtIndex(0, 0);
        var (found, _) = Find(data, pk, $"{type}");
        Assert.NotNull(found);
        Assert.Equal((int)Species.Pikachu, found.Species);
        Assert.Equal(50, found.CurrentLevel);
        Close(save);
    }

    [Theory, MemberData(nameof(AllGames))]
    public void One_wrong_value_is_solved_and_the_rest_stays(GameVersion version)
    {
        var save = PokemonRulesTests.OpenSample(version);
        var data = Sessions.Get(save).Save;
        var legal = data.GetBoxSlotAtIndex(0, 0);
        Dictionary<string, Action<PKM>> mistakes = new()
        {
            ["shiny"] = pk => pk.SetShiny(),
            ["IVs"] = pk => pk.SetIVs([31, 31, 31, 31, 31, 31]),
            ["move"] = pk => pk.Move1 = (ushort)Move.Splash,
            ["level"] = pk => pk.CurrentLevel = 1,
            ["trade"] = pk => pk.OriginalTrainerName = "Misty",
        };
        if (legal.Format >= 3)
        {
            mistakes["nature"] = pk => pk.Nature = (Nature)(((int)pk.Nature + 1) % 25);
            mistakes["ball"] = pk => pk.Ball = (byte)Ball.Master;
            mistakes["place"] = pk => pk.MetLocation = 1;
        }
        foreach (var (name, mistake) in mistakes)
        {
            var pk = legal.Clone();
            mistake(pk);
            pk.RefreshChecksum();
            if (Analyze(data, pk).Valid)
                continue;
            var (found, problem) = Find(data, pk, $"{version} {name}");
            Assert.True(found is not null, $"{name}: {problem}");
            Assert.Equal((pk.Species, pk.Form, pk.IsNicknamed), (found.Species, found.Form, found.IsNicknamed));
            Assert.Equal(pk.HeldItem, found.HeldItem);
            Assert.True(found.CurrentLevel >= pk.CurrentLevel, name); // shiny ones can need another way to get them, at a higher level
        }
        Close(save);
    }

    [Fact]
    public void What_comes_through_HOME_is_not_made_up()
    {
        // Only in Sword and Shield, or from older games.
        var save = PokemonRulesTests.OpenSample(GameVersion.VL);
        var data = Sessions.Get(save).Save;
        var pk = PokemonEditor.CreateBlank(data);
        pk.Species = (int)Species.Grookey;
        pk.ClearNickname();
        pk.CurrentLevel = 50;
        var (found, problem) = Find(data, pk, "Grookey");
        if (found is not null)
            Assert.Equal(EntityContext.Gen9, Analyze(data, found).EncounterMatch.Context);
        else
            Assert.NotNull(problem);
        Close(save);
    }

    [Fact]
    public void Too_many_EVs_are_lowered_and_nothing_else_changes()
    {
        var save = PokemonRulesTests.OpenSample(GameVersion.SW);
        var data = Sessions.Get(save).Save;
        var pk = data.GetBoxSlotAtIndex(0, 0);
        pk.SetEVs([252, 252, 20, 0, 0, 0]);
        var found = Find(data, pk, "EVs").Found;
        Assert.NotNull(found);
        Assert.Equal((252, 252, 6), (found.EV_HP, found.EV_ATK, found.EV_DEF));
        Assert.Equal((pk.PID, pk.Move1, pk.MetLocation), (found.PID, found.Move1, found.MetLocation));
        Close(save);
    }

    [Fact]
    public void Without_time_nothing_is_found_and_the_problem_is_named()
    {
        var save = PokemonRulesTests.OpenSample(GameVersion.SW);
        var data = Sessions.Get(save).Save;
        var legalizer = new Legalizer(data, StorageSlotType.Box, TimeSpan.Zero);
        Assert.Null(legalizer.Find(data.GetBoxSlotAtIndex(0, 1)));
        Assert.False(string.IsNullOrWhiteSpace(legalizer.Problem));
        Close(save);
    }
}
