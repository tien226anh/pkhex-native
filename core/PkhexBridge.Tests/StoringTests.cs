using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;
using static FormTests;
using static SlotTests;

/// <summary>Every change is in the save at once.</summary>
public class StoringTests(ITestOutputHelper output)
{
    public static TheoryData<SaveFileType> AllTypes => [.. Blanks.Types];

    private static SaveFile Data(int save) => Sessions.Get(save).Save;
    private static PKM Slot(int save, int slot = 0) => Data(save).HasBox ? Data(save).GetBoxSlotAtIndex(0, slot) : Data(save).GetPartySlotAtIndex(slot);
    private static JsonElement Load(int save, int slot = 0, string page = "main") => Bridge.Load(save, Data(save).HasBox ? At(0, slot) : Party(slot), page);
    private static bool CanUndo(int save) => Info(save).GetProperty("canUndo").GetBoolean();

    private static int OpenPikachu(SaveFileType type, int slot = 0)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        Load(save, slot);
        Set(save, "main", "species", (int)Species.Pikachu);
        return save;
    }

    // Steps

    [Fact]
    public void Trying_several_values_is_one_step()
    {
        var save = OpenPikachu(SaveFileType.B2W2);
        var before = Export(save).Data;
        foreach (var level in (int[])[10, 20, 30])
            Set(save, "main", "level", level);
        Assert.Equal(30, Slot(save).CurrentLevel);
        Undo(save);
        Assert.Equal(before, Export(save).Data);
        Redo(save);
        Assert.Equal(30, Slot(save).CurrentLevel);

        // Anything in between ends the step.
        Load(save);
        Set(save, "main", "level", 40);
        Set(save, "main", "nickname", "Bolt");
        Set(save, "main", "level", 50);
        Undo(save);
        Assert.Equal((40, "Bolt"), (Slot(save).CurrentLevel, Slot(save).Nickname));
        Undo(save);
        Assert.Equal(40, Slot(save).CurrentLevel);
        Undo(save);
        Assert.Equal(30, Slot(save).CurrentLevel);
        Close(save);
    }

    [Fact]
    public void Exporting_ends_a_step()
    {
        var save = OpenPikachu(SaveFileType.B2W2);
        Set(save, "main", "nickname", "A");
        Ok(Call("save.exported", Json(new { save, version = Export(save).Version })));
        Set(save, "main", "nickname", "B");
        Assert.True(Dirty(Info(save)));
        Assert.False(Dirty(Undo(save))); // back to what is in the file
        Assert.Equal("A", Slot(save).Nickname);
        Close(save);
    }

    [Fact]
    public void Going_back_to_the_first_value_leaves_no_step()
    {
        var save = OpenPikachu(SaveFileType.B2W2);
        Ok(Call("save.exported", Json(new { save, version = Export(save).Version })));
        Set(save, "stats", "ev.atk", 40);
        Assert.True(Dirty(Info(save)));
        Set(save, "stats", "ev.atk", 0);
        Assert.False(Dirty(Info(save)));
        Undo(save);
        Assert.Equal(0, Slot(save).Species); // that was the step before
        Close(save);
    }

    [Fact]
    public void Editing_the_same_field_of_another_Pokemon_is_a_new_step()
    {
        var save = OpenPikachu(SaveFileType.B2W2);
        Load(save, 1);
        Set(save, "main", "species", (int)Species.Eevee);
        Undo(save);
        Assert.Equal(((ushort)Species.Pikachu, (ushort)0), (Slot(save).Species, Slot(save, 1).Species));
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Undo_after_an_edit_restores_every_byte(SaveFileType type)
    {
        var save = OpenPikachu(type);
        List<byte[]> states = [Export(save).Data];
        foreach (var (page, field, value) in ((string, string, object)[])[("main", "level", 33), ("stats", "iv.atk", 5), ("trainer", "tid", 77), ("moves", "move0", (int)Move.Thunder)])
        {
            Set(save, page, field, value);
            states.Add(Export(save).Data);
        }
        for (var i = states.Count - 2; i >= 0; i--)
        {
            Undo(save);
            Assert.Equal(states[i], Export(save).Data);
        }
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void At_least_20_changes_can_be_undone(SaveFileType type)
    {
        var save = OpenPikachu(type);
        var before = Export(save).Data;
        if (before.Length > 4.5 * 1024 * 1024)
            return;
        for (var i = 0; i < 20; i++)
            Set(save, "stats", i % 2 == 0 ? "iv.atk" : "iv.def", 14 - (i / 2));
        for (var i = 0; i < 20; i++)
        {
            Assert.True(CanUndo(save));
            Undo(save);
        }
        Assert.Equal(before, Export(save).Data);
        Close(save);
    }

    // What else changes in the save

    [Fact]
    public void Only_a_new_Pokemon_counts_as_caught()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.USUM);
        int Caught() => ((SAV7)Data(save)).Records.GetRecord(6);
        var before = Caught();
        Load(save);
        Set(save, "main", "species", (int)Species.Pikachu);
        Assert.Equal(before + 1, Caught());
        for (var level = 10; level < 20; level++)
        {
            Set(save, "main", "level", level);
            Set(save, "stats", "iv.atk", level);
        }
        Assert.Equal(before + 1, Caught());
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void A_species_chosen_by_mistake_is_not_in_the_Pokedex(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        if (!Data(save).HasPokeDex)
            return;
        var knew = Data(save).GetSeen((ushort)Species.Eevee);
        Load(save);
        Set(save, "main", "species", (int)Species.Eevee);
        var knows = Data(save).GetSeen((ushort)Species.Eevee);
        Set(save, "main", "species", (int)Species.Pikachu);
        Assert.Equal(knew, Data(save).GetSeen((ushort)Species.Eevee));
        Assert.Equal(knows, Data(save).GetSeen((ushort)Species.Pikachu) || !knows);
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void The_trainer_can_be_changed_in_several_steps(SaveFileType type)
    {
        var save = OpenPikachu(type);
        var pages = Pages(Page(save, "main"));
        if (pages.Contains("trainer") && Fields(Page(save, "trainer")).ContainsKey("ht"))
            Set(save, "trainer", "ht", "Misty");
        var state = Load(save, 0, "trainer");
        var (name, id) = (Value(state, "ot")!, Fields(state)["tid"].GetProperty("value").GetInt32());
        var before = Slot(save).Data.ToArray();
        var other = Data(save) is SAV1StadiumJ ? "アイ" : "Ab";
        Set(save, "trainer", "ot", other);
        Set(save, "trainer", "tid", 77);
        Assert.Equal((other, 77u), (Slot(save).OriginalTrainerName, Slot(save).DisplayTID));
        Set(save, "trainer", "ot", name);
        Set(save, "trainer", "tid", id);
        var after = Slot(save).Data.ToArray();
        // The unused letters behind a name can differ.
        Assert.Equal(PokemonOf(save, before), PokemonOf(save, after));
        Close(save);
    }

    private static string PokemonOf(int save, byte[] data)
    {
        var pk = Slot(save).Clone();
        data.CopyTo(pk.Data);
        return $"{pk.OriginalTrainerName} {pk.ID32} {pk.HandlingTrainerName} {pk.CurrentHandler} {pk.EggLocation} {pk.CurrentFriendship} {pk.Nickname} {pk.EXP}";
    }

    [Fact]
    public void A_new_trainer_makes_the_one_of_the_save_the_latest()
    {
        var save = OpenPikachu(SaveFileType.USUM);
        Set(save, "trainer", "ot", "Misty");
        Assert.Equal((1, Data(save).OT), (Slot(save).CurrentHandler, Slot(save).HandlingTrainerName));
        // What the user says about the latest trainer counts from then on.
        Set(save, "trainer", "handler", 0);
        Set(save, "trainer", "tid", 77);
        Assert.Equal((0, 77u), (Slot(save).CurrentHandler, Slot(save).DisplayTID));
        Close(save);
    }

    [Fact]
    public void A_preview_changes_nothing()
    {
        var save = OpenPikachu(SaveFileType.B2W2);
        var before = Export(save).Data;
        var total = Value(Page(save, "stats"), "total.spe");
        var shown = Ok(Call("pokemon.set", Json(new { save, page = "card", field = "ev.spe", value = 252, preview = true })));
        Assert.NotEqual(total, Value(shown.GetProperty("pokemon"), "total.spe"));
        Assert.Equal(total, Value(Page(save, "stats"), "total.spe"));
        Assert.Equal(before, Export(save).Data);
        Close(save);
    }

    // Save editors

    [Fact]
    public void Each_change_in_an_editor_is_stored()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        var before = Export(save).Data;
        OpenForm(save, "trainer");
        var money = Data(save).Money;
        Put(save, "main", "ot", "Ada");
        Assert.Equal("Ada", Data(save).OT);
        Put(save, "main", "money", 12);
        Put(save, "main", "money", 1234);
        Assert.Equal(1234u, Data(save).Money);
        Undo(save);
        Assert.Equal("Ada", Data(save).OT);
        // The editor shows the save as it is now and goes on from there.
        Assert.Equal($"{money}", Value(FormPage(save, "main"), "money"));
        Put(save, "main", "money", 5);
        Assert.Equal(("Ada", 5u), (Data(save).OT, Data(save).Money));
        Undo(save);
        Undo(save);
        Assert.Equal(before, Export(save).Data);
        Close(save);
    }

    [Fact]
    public void An_editor_and_a_Pokemon_can_be_changed_in_turns()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "trainer");
        Put(save, "main", "ot", "Ada");
        Load(save);
        Set(save, "main", "species", (int)Species.Pikachu);
        Put(save, "main", "money", 7);
        Set(save, "main", "level", 9);
        Assert.Equal(("Ada", 7u, 9), (Data(save).OT, Data(save).Money, (int)Slot(save).CurrentLevel));
        Close(save);
    }

    [Fact]
    public void Choosing_what_to_see_is_not_a_change()
    {
        var save = PokemonEditorTests.OpenBlank(SaveFileType.Emerald);
        OpenForm(save, "flags");
        Put(save, "main", "flag", 7);
        Assert.False(CanUndo(save));
        Put(save, "main", "custom", true);
        Put(save, "main", "flag", 8);
        Put(save, "main", "custom", true); // the same field, but another flag
        Undo(save);
        var flags = (IEventFlag37)Data(save);
        Assert.Equal((true, false), (flags.GetEventFlag(7), flags.GetEventFlag(8)));
        Assert.Equal("8", Value(FormPage(save, "main"), "flag")); // still what the user chose
        Close(save);
    }

    [Theory]
    [InlineData(SaveFileType.RBY)]
    [InlineData(SaveFileType.B2W2)]
    [InlineData(SaveFileType.SWSH)]
    public void An_item_stays_on_the_page_when_its_count_reaches_0(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var page = OpenForm(save, "items").GetProperty("page").GetProperty("id").GetString()!;
        var items = Fields(FormPage(save, page))["add"].GetProperty("options").EnumerateArray().Select(item => item.GetProperty("value").GetInt32()).Where(item => item != 0).Take(3).ToArray();
        foreach (var item in items)
            Put(save, page, "add", item);
        Put(save, page, "count1", 0);
        var shown = FormPage(save, page);
        Assert.Equal([$"{items[0]}", $"{items[1]}", $"{items[2]}"], ((string[])["item0", "item1", "item2"]).Select(id => Value(shown, id)!));
        var stored = Data(save).Inventory.Pouches[int.Parse(page)].Items;
        Assert.DoesNotContain(stored, item => item.Index == items[1] && item.Count > 0);
        if (type != SaveFileType.SWSH)
            Assert.Equal(items[2], stored[1].Index); // without a gap in the save
        Put(save, page, "count1", 4);
        Assert.Contains(Data(save).Inventory.Pouches[int.Parse(page)].Items, item => item.Index == items[1] && item.Count == 4);
        // Every added item is a step.
        Undo(save);
        Undo(save);
        Assert.DoesNotContain(Data(save).Inventory.Pouches[int.Parse(page)].Items, item => item.Index == items[2]);
        Assert.Contains(Data(save).Inventory.Pouches[int.Parse(page)].Items, item => item.Index == items[1]);

        // After a look at another page, it is gone. Newer games remember items that were used up.
        Put(save, page, "count0", 0);
        Assert.Equal($"{items[0]}", Value(FormPage(save, page), "item0"));
        FormPage(save, page == "0" ? "1" : "0");
        Assert.Equal(type == SaveFileType.SWSH, Fields(FormPage(save, page)).ContainsKey("item0"));
        Close(save);
    }

    [Fact]
    public void Changes_are_fast_enough()
    {
        var slowest = 0.0;
        foreach (var type in Blanks.Types)
        {
            var save = OpenPikachu(type);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            const int count = 10;
            for (var i = 0; i < count; i++)
                Set(save, "main", "level", 10 + i);
            var time = watch.Elapsed.TotalMilliseconds / count;
            output.WriteLine($"{type}: {Export(save).Data.Length / 1024} KB, {time:0.0} ms");
            slowest = Math.Max(slowest, time);
            Close(save);
        }
        Assert.True(slowest < 100, $"{slowest:0} ms");
    }
}
