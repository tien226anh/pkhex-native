using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>A save must never lose data on its way through the app.</summary>
public class SaveSafetyTests
{
    public static TheoryData<SaveFileType> AllTypes => [.. Blanks.Types];

    private static string Choice(SaveFileType type) => SaveTypes.Get(type).Id;

    /// <summary>
    /// PKHeX picks some values at random when a Pokémon joins a save: memories in generation 6, and the gender
    /// shown in Scarlet and Violet's Pokédex. Comparing files needs settings and a genderless Pokémon that avoid it.
    /// </summary>
    private static readonly EntityImportSettings NotRandom = EntityImportSettings.FromFlags(EntityImportFlags.All & ~EntityImportFlags.Adapt);

    private static PKM Pokemon(SaveFile save)
    {
        var pk = save.BlankPKM;
        pk.Species = (ushort)Species.Magnemite;
        pk.CurrentLevel = 20;
        pk.RefreshChecksum();
        return pk;
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Exporting_an_unchanged_save_twice_gives_the_same_file(SaveFileType type)
    {
        var save = Open(Blanks.Create(type), "main", Choice(type));
        var (first, _) = Export(save);
        var again = Open(first.ToArray(), "main", Choice(type));
        Assert.Equal(first, Export(again).Data);
        Assert.False(Dirty(Info(save)));
        Close(save);
        Close(again);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Undo_and_redo_restore_every_byte(SaveFileType type)
    {
        var history = new History(SaveReader.Read(Blanks.Create(type), "main", Choice(type)).Opened!.Save, 1);
        byte[] State() => history.Save.Write().ToArray();

        List<byte[]> states = [State()];
        void Edit(Action<SaveFile> edit)
        {
            history.Edit(0, edit);
            states.Add(State());
        }
        Edit(save => save.OT = "B");
        if (history.Save.HasBox)
        {
            Edit(save => save.SetBoxSlotAtIndex(Pokemon(save), 0, 0)); // also fills in the Pokédex
            Assert.NotEqual(states[^2], states[^1]);
            Edit(save => save.SetBoxSlotAtIndex(save.BlankPKM, 0, 0));
        }
        for (var i = states.Count - 2; i >= 0; i--)
        {
            history.Undo();
            Assert.Equal(states[i], State());
        }
        Assert.False(history.CanUndo);
        for (var i = 1; i < states.Count; i++)
        {
            history.Redo();
            Assert.Equal(states[i], State());
        }
        Assert.False(history.CanRedo);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void A_copy_is_complete(SaveFileType type)
    {
        var save = SaveReader.Read(Blanks.Create(type), "main", Choice(type)).Opened!.Save;
        save.OT = "B";
        if (save.HasBox)
            save.SetBoxSlotAtIndex(Pokemon(save), 0, 0);
        var copy = History.Copy(save);
        Assert.Equal(save.Version, copy.Version);
        Assert.Equal(save.Language, copy.Language);
        Assert.Same(save.Personal, copy.Personal);
        Assert.Equal(save.Write().ToArray(), copy.Write().ToArray());
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Editing_with_history_gives_the_same_file_as_editing_directly(SaveFileType type)
    {
        SaveFile Read() => SaveReader.Read(Blanks.Create(type), "main", Choice(type)).Opened!.Save;
        List<Action<SaveFile>> edits = [save => save.OT = "B"];
        var direct = Read();
        if (direct.HasBox)
        {
            for (var slot = 0; slot < 3; slot++)
            {
                var index = slot;
                edits.Add(save => save.SetBoxSlotAtIndex(Pokemon(save), 0, index, NotRandom));
            }
            edits.Add(save => save.SetBoxSlotAtIndex(save.BlankPKM, 0, 2));
        }
        var history = new History(Read(), 1);
        foreach (var edit in edits)
        {
            edit(direct);
            history.Edit(0, edit);
        }
        var (expected, actual) = (direct.Write().ToArray(), history.Save.Write().ToArray());
        if (type is SaveFileType.RBY or SaveFileType.GSC or SaveFileType.LGPE)
        {
            // These keep boxes without gaps, and the unused space after the last Pokémon differs.
            Assert.Equal(expected.Length, actual.Length);
            Assert.Equal(direct.OT, history.Save.OT);
            Assert.Equal(History.Copy(direct).BoxData.Where(pk => pk.Species != 0).Select(pk => pk.Data.ToArray()), history.Save.BoxData.Where(pk => pk.Species != 0).Select(pk => pk.Data.ToArray()));
            return;
        }
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void A_copy_remembers_which_game_of_a_pair_it_is()
    {
        var save = SaveReader.Read(Blanks.Create(SaveFileType.FRLG), "main", "LG").Opened!.Save;
        Assert.Equal(GameVersion.LG, save.Version);
        var copy = History.Copy(save);
        Assert.Equal(GameVersion.LG, copy.Version);
        Assert.Same(PersonalTable.LG, copy.Personal);
    }

    [Fact]
    public void A_failed_edit_changes_nothing()
    {
        var save = Open(Samples.Create(GameVersion.B2));
        var before = Export(save).Data;
        var history = Sessions.Get(save).History;
        Assert.Throws<InvalidOperationException>(() => history.Edit(0, copy =>
        {
            copy.OT = "Broken";
            throw new InvalidOperationException();
        }));
        Assert.False(Dirty(Info(save)));
        Assert.Equal(before, Export(save).Data);
        Close(save);
    }

    [Fact]
    public void Old_states_are_dropped_to_save_memory()
    {
        var history = new History(BlankSaveFile.Get(GameVersion.B2), 20 * 1024 * 1024);
        for (var i = 0; i < 8; i++)
            history.Edit(null, save => save.Money++);
        var steps = 0;
        for (; history.CanUndo; steps++)
            history.Undo();
        Assert.Equal(5, steps);
        Assert.True(history.Dirty); // the opened state is gone
    }

    [Fact]
    public void Only_changes_since_the_last_export_count_as_unsaved()
    {
        var save = Open(Samples.Create(GameVersion.B2));
        Assert.False(Dirty(Info(save)));

        Assert.True(Dirty(Ok(Delete(save, 0, 0))));
        Assert.False(Dirty(Undo(save)));
        Assert.True(Dirty(Redo(save)));

        var version = Export(save).Version;
        Assert.True(Dirty(Info(save))); // the file is not written yet
        Assert.False(Dirty(Ok(Call("save.exported", $$"""{"save":{{save}},"version":{{version}}}"""))));
        Assert.True(Dirty(Undo(save)));
        Close(save);
    }

    [Fact]
    public void A_recovered_save_starts_unsaved()
    {
        var save = Open(Samples.Create(GameVersion.B2), unsaved: true);
        Assert.True(Dirty(Info(save)));
        Ok(Delete(save, 0, 0));
        Assert.True(Dirty(Undo(save)));
        Close(save);
    }

    [Fact]
    public void Deleting_can_be_exported_and_undone()
    {
        var save = Open(Samples.Create(GameVersion.BD));
        Ok(Box(save, 3));
        var info = Ok(Delete(save, 0, 1));
        Assert.True(info.GetProperty("canUndo").GetBoolean());
        Assert.Single(InBox(save, 0));

        var exported = Open(Export(save).Data);
        Assert.Single(InBox(exported, 0));

        Ok(Box(save, 5));
        Assert.Equal(0, Undo(save).GetProperty("currentBox").GetInt32()); // shows where the change was
        Assert.Equal(2, InBox(save, 0).Length);
        Close(save);
        Close(exported);
    }

    [Fact]
    public void Editing_and_exporting_the_largest_saves_is_quick()
    {
        foreach (var type in (SaveFileType[])[SaveFileType.SV, SaveFileType.ZA, SaveFileType.BattleRevolution])
        {
            var save = Open(Blanks.Create(type), "main", Choice(type));
            Ok(Delete(save, 0, 0)); // includes one-time setup
            var timer = System.Diagnostics.Stopwatch.StartNew();
            Ok(Delete(save, 0, 0));
            var edit = timer.ElapsedMilliseconds;
            Export(save);
            TestContext.Current.TestOutputHelper!.WriteLine($"{type}: edit {edit} ms, export {timer.ElapsedMilliseconds - edit} ms");
            Assert.InRange(timer.ElapsedMilliseconds, 0, 2000);
            Close(save);
        }
    }

    [Fact]
    public void Slots_are_checked()
    {
        var save = Open(Samples.Create(GameVersion.B2));
        Assert.Equal("invalid_box", ErrorCode(Delete(save, 24, 0)));
        Assert.Equal("invalid_slot", ErrorCode(Delete(save, 0, 30)));
        Assert.False(Dirty(Info(save)));
        Close(save);
    }
}
