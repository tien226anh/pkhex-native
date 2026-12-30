using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>Moving, copying and deleting in all places a save can hold Pokémon.</summary>
public class SlotTests
{
    public static TheoryData<SaveFileType> AllTypes => PokemonEditorTests.AllTypes;

    /// <summary>A save with a different Pokémon in each of the first slots of box 1. Returns their species.</summary>
    private static (int Save, ushort[] Species) Fill(SaveFileType type, int count = 4)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var species = PokemonEditorTests.GetList(save, "species").Where(id => id > 0).Take(count).Select(id => (ushort)id).ToArray();
        for (var slot = 0; slot < count; slot++)
        {
            Load(save, slot);
            Set(save, "main", "species", species[slot]);
            Set(save, "main", "level", 20 + slot);
            Store(save);
        }
        return (save, species);
    }

    private static SaveFile Data(int save) => Sessions.Get(save).Save;

    /// <summary>What the boxes and the party hold, without the places.</summary>
    private static List<string> Everything(SaveFile save) =>
        [.. save.BoxData.Concat(save.HasParty ? save.PartyData : []).Where(pk => pk.Species != 0).Select(Identify).Order()];

    private static string Identify(PKM pk) => $"{pk.Species} {pk.Nickname} {pk.OriginalTrainerName} {pk.EXP} {pk.PID:X8} {pk.Move1} {pk.IVTotal}";

    private static ushort Read(int save, SlotRef at) => SlotAccess.Read(Data(save), at).Species;

    private static SlotRef Where(int save, ushort species)
    {
        var data = Data(save);
        for (var box = 0; box < data.BoxCount; box++)
        {
            for (var slot = 0; slot < data.BoxSlotCount; slot++)
            {
                if (data.GetBoxSlotAtIndex(box, slot).Species == species)
                    return At(box, slot);
            }
        }
        throw new Exception($"Species {species} is not in the boxes.");
    }

    /// <summary>Some games keep boxes without gaps, so slots move up. The app has to see that at once.</summary>
    [Theory, MemberData(nameof(AllTypes))]
    public void What_a_box_shows_is_what_the_next_edit_changes(SaveFileType type)
    {
        var (save, species) = Fill(type);
        foreach (var next in species)
        {
            var before = Everything(Data(save));
            var gone = SlotAccess.Read(Data(save), Where(save, next));
            Ok(Delete(save, Where(save, next)));
            Assert.Equal(before.Where(id => id != Identify(gone)), Everything(Data(save)));
        }
        Assert.Empty(InBox(save, 0));
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Moving_loses_nothing_and_can_be_undone(SaveFileType type)
    {
        var (save, species) = Fill(type);
        var lastBox = Data(save).BoxCount - 1;
        var start = Everything(Data(save));
        var slots = Data(save).BoxData.Select(Identify).ToArray();

        // Two Pokémon trade places.
        Assert.Equal(At(0, 2), MoveTo(save, At(0, 0), At(0, 2)));
        Assert.Equal(species[2], Read(save, At(0, 0)));
        Assert.Equal(species[0], Read(save, At(0, 2)));
        Assert.Equal(start, Everything(Data(save)));
        Undo(save);
        Assert.Equal(slots, Data(save).BoxData.Select(Identify));

        // One moves to an empty slot, and what is returned is where it really is.
        var at = MoveTo(save, At(0, 1), At(lastBox, 5));
        Assert.Equal(species[1], Read(save, at));
        Assert.Equal(at, Where(save, species[1]));
        Assert.Equal(at.Group, Info(save).GetProperty("currentBox").GetInt32());
        Assert.Equal(start, Everything(Data(save)));
        var exported = Open(Export(save).Data, "main", SaveTypes.Get(type).Id);
        Assert.Equal(at, Where(exported, species[1]));
        Assert.Equal(start, Everything(Data(exported)));
        Close(exported);
        Undo(save);

        // A copy leaves the original alone.
        at = MoveTo(save, At(0, 1), At(lastBox, 5), copy: true);
        Assert.Equal(species[1], Read(save, at));
        Assert.Equal(species[1], Read(save, At(0, 1)));
        Assert.Equal(start.Count + 1, Everything(Data(save)).Count);
        Undo(save);

        // Overwriting replaces the other one.
        at = MoveTo(save, At(0, 1), At(0, 3), overwrite: true);
        Assert.Equal(species[1], Read(save, at));
        Assert.Equal(start.Count - 1, Everything(Data(save)).Count);
        Assert.DoesNotContain(Data(save).BoxData, pk => pk.Species == species[3]);
        Undo(save);
        Assert.Equal(slots, Data(save).BoxData.Select(Identify));

        Assert.Equal("empty_slot", ErrorCode(TryMove(save, At(lastBox, 5), At(0, 0))));
        Assert.Equal("invalid_slot", ErrorCode(TryMove(save, At(0, 0), At(0, 999))));
        Assert.Equal(At(0, 0), MoveTo(save, At(0, 0), At(0, 0)));
        Assert.Equal(slots, Data(save).BoxData.Select(Identify));
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void The_party_has_no_gaps_and_is_never_empty(SaveFileType type)
    {
        var (save, species) = Fill(type);
        if (!Data(save).HasParty)
        {
            Assert.Equal("invalid_slot", ErrorCode(TryMove(save, At(0, 0), Party(0))));
            Close(save);
            return;
        }
        var start = Everything(Data(save));
        Assert.Equal(0, Data(save).PartyCount);
        Assert.Equal(Party(0), MoveTo(save, Where(save, species[0]), Party(4)));
        Assert.Equal(Party(1), MoveTo(save, Where(save, species[1]), Party(1)));
        Assert.Equal(Party(2), MoveTo(save, Where(save, species[2]), Party(5)));
        Assert.Equal(3, Data(save).PartyCount);
        Assert.Equal(start, Everything(Data(save)));
        Assert.True(Data(save).GetPartySlotAtIndex(2).Stat_HPMax > 0);
        Assert.True(Data(save).BoxData.All(pk => pk.ChecksumValid));

        Assert.Equal(Party(2), MoveTo(save, Party(0), Party(5))); // to the end
        Assert.Equal([species[1], species[2], species[0]], Data(save).PartyData.Select(pk => pk.Species));
        MoveTo(save, Party(0), Party(1));
        Assert.Equal([species[2], species[1], species[0]], Data(save).PartyData.Select(pk => pk.Species));

        // Trading places with a box
        var box = Where(save, species[3]);
        MoveTo(save, Party(1), box);
        Assert.Equal([species[2], species[3], species[0]], Data(save).PartyData.Select(pk => pk.Species));
        Assert.Equal(species[1], Read(save, box));

        var exported = Open(Export(save).Data, "main", SaveTypes.Get(type).Id);
        Assert.Equal([species[2], species[3], species[0]], Data(exported).PartyData.Select(pk => pk.Species));
        Close(exported);

        Ok(Delete(save, Party(0)));
        MoveTo(save, Party(0), At(1, 0));
        Assert.Equal([species[0]], Data(save).PartyData.Select(pk => pk.Species));
        var before = Info(save).ToString();
        Assert.Equal("empty_party", ErrorCode(Delete(save, Party(0))));
        Assert.Equal("empty_party", ErrorCode(TryMove(save, Party(0), At(1, 5))));
        Assert.Equal(before, Info(save).ToString());
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Pokemon_in_the_party_can_be_edited(SaveFileType type)
    {
        var (save, species) = Fill(type, 2);
        if (Data(save).HasParty)
        {
            MoveTo(save, Where(save, species[0]), Party(0));
            var state = Load(save, Party(0));
            Assert.Equal("Party, slot 1", state.GetProperty("place").GetString());
            Assert.False(state.GetProperty("dirty").GetBoolean());
            Set(save, "main", "level", 55);
            var hasStatus = Fields(Page(save, "stats")).TryGetValue("status", out var status);
            Assert.Equal(type is not (SaveFileType.Colosseum or SaveFileType.XD), hasStatus);
            if (hasStatus)
                Set(save, "stats", "status", status.GetProperty("options")[1].GetProperty("value").GetInt32());
            Store(save);
            Assert.Equal(55, Data(save).GetPartySlotAtIndex(0).CurrentLevel);
            Assert.Equal(55, Data(save).GetPartySlotAtIndex(0).Stat_Level);
            Assert.Equal(hasStatus, Data(save).GetPartySlotAtIndex(0).Status_Condition != 0);

            // A new one goes to the first free slot.
            Assert.True(Load(save, Party(5)).GetProperty("isNew").GetBoolean());
            Set(save, "main", "species", species[1]);
            var stored = Store(save).GetProperty("pokemon");
            Assert.Equal("Party, slot 2", stored.GetProperty("place").GetString());
            Assert.Equal(2, Data(save).PartyCount);
        }
        Close(save);
    }

    [Fact]
    public void Mood_when_walking_is_only_kept_in_the_party()
    {
        var (save, _) = Fill(SaveFileType.HGSS, 2);
        MoveTo(save, At(0, 1), Party(0));
        Load(save, Party(0));
        Set(save, "cosmetic", "mood", 25);
        Store(save);
        Assert.Equal(25, ((G4PKM)Data(save).GetPartySlotAtIndex(0)).WalkingMood);
        Load(save, 0);
        Assert.DoesNotContain("mood", Fields(Page(save, "cosmetic")).Keys);
        Close(save);
    }

    private static int OpenSample(GameVersion version) => Open(Samples.Create(version));

    [Fact]
    public void The_party_cannot_be_only_eggs()
    {
        var save = OpenSample(GameVersion.B2);
        MoveTo(save, At(0, 1), Party(0));
        Load(save, Party(0));
        Set(save, "main", "egg", true);
        Assert.Equal("empty_party", ErrorCode(Call("pokemon.store", Json(new { save }))));
        Assert.False(Data(save).GetPartySlotAtIndex(0).IsEgg);
        Close(save);
    }

    // Battle teams

    public static TheoryData<SaveFileType> TeamGames => [SaveFileType.SM, SaveFileType.USUM, SaveFileType.SWSH, SaveFileType.BDSP, SaveFileType.SV, SaveFileType.ZA];

    private static int[] Teams(SaveFile save) => save switch
    {
        SAV7 sm => sm.BoxLayout.TeamSlots,
        SAV8SWSH swsh => swsh.TeamIndexes.TeamSlots,
        SAV8BS bs => bs.BoxLayout.TeamSlots,
        SAV9SV sv => sv.TeamIndexes.TeamSlots,
        SAV9ZA za => za.TeamIndexes.TeamSlots,
        _ => throw new ArgumentException(save.GetType().Name),
    };

    /// <summary>A save where the Pokémon in slot 1 is in the second team.</summary>
    private static int OpenWithTeam(SaveFileType type, bool locked)
    {
        var data = Data(Fill(type, 2).Save);
        var slots = Teams(data);
        if (data is SAV7 named)
            named.SetBoxName(0, "Box 1"); // PKHeX takes a save without any box names for the demo, which has no teams
        Array.Fill(slots, -1);
        slots[6] = 0;
        if (data is SAV8BS bs)
        {
            bs.BoxLayout.LockedTeam = (byte)(locked ? 0b10 : 0);
            bs.BoxLayout.SaveBattleTeams();
        }
        else
        {
            ITeamIndexSet teams = data switch { SAV7 sm => sm.BoxLayout, SAV8SWSH swsh => swsh.TeamIndexes, SAV9SV sv => sv.TeamIndexes, _ => ((SAV9ZA)data).TeamIndexes };
            teams.UnlockAllTeams();
            teams.SetIsTeamLocked(1, locked);
            teams.SaveBattleTeams();
        }
        return Open(data.Write().ToArray(), "main", SaveTypes.Get(type).Id);
    }

    [Theory, MemberData(nameof(TeamGames))]
    public void Battle_teams_follow_their_Pokemon(SaveFileType type)
    {
        var save = OpenWithTeam(type, locked: false);
        Assert.Equal("""["Team 2"]""", Ok(Box(save, 0)).GetProperty("slots")[0].GetProperty("marks").ToString());
        MoveTo(save, At(0, 0), At(3, 4));
        var exported = Open(Export(save).Data, "main", SaveTypes.Get(type).Id);
        foreach (var id in (int[])[save, exported])
        {
            Assert.Equal((3 * Data(id).BoxSlotCount) + 4, Teams(Data(id))[6]);
            Assert.Equal("""["Team 2"]""", Ok(Box(id, 3)).GetProperty("slots")[4].GetProperty("marks").ToString());
            Assert.Equal("[]", Ok(Box(id, 0)).GetProperty("slots")[0].GetProperty("marks").ToString());
        }
        Undo(save);
        Assert.Equal(0, Teams(Data(save))[6]);

        // Anything that would leave the team without its Pokémon is refused, with the reason.
        var version = Sessions.Get(save).History.Version;
        foreach (var result in (JsonElement[])[
            Delete(save, 0, 0), TryMove(save, At(0, 1), At(0, 0), copy: true), TryMove(save, At(0, 1), At(0, 0), overwrite: true),
            TryMove(save, At(0, 0), Party(0)), Call("boxes.move", Json(new { save, box = 0, to = 2 }))])
        {
            Assert.Equal("slot_locked", ErrorCode(result));
            Assert.Contains("battle team", result.ToString());
        }
        Assert.Equal(version, Sessions.Get(save).History.Version);
        Assert.Equal(1, Ok(Call("boxes.run", Json(new { save, tool = "DeleteAll", box = 0 }))).GetProperty("count").GetInt32());
        Assert.Single(InBox(save, 0));
        Undo(save);
        Close(exported);
        Close(save);
    }

    [Theory, MemberData(nameof(TeamGames))]
    public void Locked_slots_stay_as_they_are(SaveFileType type)
    {
        var save = OpenWithTeam(type, locked: true);
        var before = Data(save).Write().ToArray();
        Assert.False(Ok(Box(save, 0)).GetProperty("slots")[0].GetProperty("editable").GetBoolean());
        foreach (var result in (JsonElement[])[
            Delete(save, 0, 0), TryMove(save, At(0, 0), At(0, 5)), TryMove(save, At(0, 1), At(0, 0)), TryMove(save, At(0, 1), At(0, 0), copy: true),
            Call("boxes.run", Json(new { save, tool = "SortSpecies", box = 0 })), Call("boxes.move", Json(new { save, box = 0, to = 1 }))])
            Assert.Equal("slot_locked", ErrorCode(result));
        MoveTo(save, At(0, 0), At(0, 5), copy: true); // copying does not touch it
        Undo(save);
        Assert.Equal(before, Data(save).Write().ToArray());
        Close(save);
    }

    [Fact]
    public void In_Lets_Go_the_party_follows_its_Pokemon()
    {
        var (save, species) = Fill(SaveFileType.LGPE, 5);
        var list = ((SAV7b)Data(save)).Storage;
        var raw = Data(save).Write().ToArray();
        Assert.Equal(0, list.PartyCount);
        Close(save);

        // The party is a list of slots at the start of this block.
        var data = (SAV7b)SaveReader.Read(raw, "main", SaveTypes.Get(SaveFileType.LGPE).Id).Opened!.Save;
        for (var i = 0; i < 7; i++)
            System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(data.Storage.Data[(i * 2)..], (ushort)(i < 2 ? i : 1001));
        save = Open(data.Write().ToArray(), "main", SaveTypes.Get(SaveFileType.LGPE).Id);
        Assert.Equal("""["Party 1"]""", Ok(Box(save, 0)).GetProperty("slots")[0].GetProperty("marks").ToString());

        MoveTo(save, At(0, 0), At(0, 3));
        Assert.Equal([species[0], species[1]], PartyOf(save));
        Ok(Delete(save, Where(save, species[2]))); // everything after it moves up
        Assert.Equal([species[0], species[1]], PartyOf(save));
        Ok(Delete(save, Where(save, species[0])));
        Assert.Equal([species[1]], PartyOf(save));
        Assert.Equal("empty_party", ErrorCode(Delete(save, Where(save, species[1]))));
        var count = Ok(Call("boxes.run", Json(new { save, tool = "DeleteAll" }))).GetProperty("count").GetInt32();
        Assert.Equal(2, count);
        Assert.Equal([species[1]], PartyOf(save));
        Close(save);

        static ushort[] PartyOf(int save) => [.. Enumerable.Range(0, ((SAV7b)Data(save)).Storage.PartyCount).Select(i => Data(save).GetPartySlotAtIndex(i).Species)];
    }

    // Other places

    private static JsonElement[] Groups(int save) => [.. Ok(Call("slots.groups", Json(new { save }))).GetProperty("groups").EnumerateArray()];

    [Theory, MemberData(nameof(AllTypes))]
    public void All_places_can_be_read(SaveFileType type)
    {
        var (save, _) = Fill(type, 1);
        var groups = Groups(save);
        Assert.Equal(Data(save).HasParty, groups.Any(group => group.GetProperty("title").GetString() == "Party"));
        foreach (var slot in groups.SelectMany(group => group.GetProperty("slots").EnumerateArray()).Where(slot => slot.TryGetProperty("pokemon", out _)))
            Assert.Fail($"A new save should hold nothing, but there is {slot}.");
        Close(save);
    }

    [Theory, InlineData(SaveFileType.B2W2), InlineData(SaveFileType.XY), InlineData(SaveFileType.AO)]
    public void Pokemon_can_only_be_copied_from_places_the_game_fills(SaveFileType type)
    {
        var data = Data(Fill(type, 2).Save);
        var pk = data.GetBoxSlotAtIndex(0, 1);
        var battleBox = data.GetExtraSlots(true).First(slot => slot.Type == StorageSlotType.BattleBox);
        data.SetSlotFormatStored(pk, battleBox.Data.Span, EntityImportSettings.Verbatim);
        var save = Open(data.Write().ToArray(), "main", SaveTypes.Get(type).Id);

        var group = Assert.Single(Groups(save), group => group.GetProperty("title").GetString() == "Battle Box");
        var slot = group.GetProperty("slots")[0];
        Assert.Equal(pk.Nickname, slot.GetProperty("pokemon").GetProperty("nickname").GetString());
        Assert.False(slot.GetProperty("editable").GetBoolean());
        var from = slot.GetProperty("at").Deserialize<SlotRef>(JsonSerializerOptions.Web)!;

        Assert.Equal("slot_locked", ErrorCode(TryMove(save, from, At(2, 0))));
        Assert.Equal("slot_locked", ErrorCode(TryMove(save, At(0, 0), from)));
        Assert.Equal("slot_locked", ErrorCode(Delete(save, from)));
        Assert.Equal("slot_locked", ErrorCode(Call("pokemon.load", Json(new { save, at = from }))));
        MoveTo(save, from, At(2, 0), copy: true);
        Assert.Equal(pk.Nickname, Data(save).GetBoxSlotAtIndex(2, 0).Nickname);
        Assert.True(Data(save).GetBoxSlotAtIndex(2, 0).ChecksumValid);
        Close(save);
    }

    [Fact]
    public void Pokemon_in_the_daycare_are_shown()
    {
        var data = (SAV3E)Data(Fill(SaveFileType.Emerald, 2).Save);
        var pk = data.GetBoxSlotAtIndex(0, 1);
        data.SetSlotFormatStored(pk, data.GetDaycareSlot(0).Span, EntityImportSettings.Verbatim);
        data.SetDaycareEXP(0, 123);
        var save = Open(data.Write().ToArray(), choice: SaveTypes.Get(SaveFileType.Emerald).Id);
        var daycare = Assert.Single(Groups(save), group => group.GetProperty("title").GetString() == "Daycare");
        Assert.Equal(pk.Nickname, daycare.GetProperty("slots")[0].GetProperty("pokemon").GetProperty("nickname").GetString());
        Assert.Contains("123", daycare.GetProperty("notes").ToString());
        Close(save);
    }

    // Preview

    [Theory, MemberData(nameof(AllTypes))]
    public void Every_kind_of_Pokemon_has_a_preview(SaveFileType type)
    {
        var (save, _) = Fill(type, 1);
        var move = PokemonEditorTests.GetList(save, "moves")[1];
        Load(save);
        Set(save, "moves", "move0", move);
        Store(save);
        var preview = Ok(Call("slots.preview", Json(new { save, at = At(0, 0) })));
        Assert.Equal("Box 1, slot 1", preview.GetProperty("place").GetString());
        Assert.NotEqual("", preview.GetProperty("moves")[0].GetProperty("name").GetString());
        Assert.NotEmpty(preview.GetProperty("details").EnumerateArray());
        Assert.NotEmpty(preview.GetProperty("encounter").EnumerateArray());
        Assert.Equal(preview.GetProperty("pokemon").GetProperty("legal").GetBoolean(), preview.GetProperty("problems").GetArrayLength() == 0);
        Assert.Equal("empty_slot", ErrorCode(Call("slots.preview", Json(new { save, at = At(0, 9) }))));
        Close(save);
    }

    /// <summary>Needs `mise run sprites`.</summary>
    [Fact]
    public void Every_Pokemon_has_a_picture()
    {
        var folder = LegalityFilesTests.Download("sprites/files/sprites/pokemon");
        Assert.SkipUnless(Directory.Exists(folder), "Run `mise run sprites` to download the pictures.");
        List<string> missing = [];
        foreach (var version in (GameVersion[])[GameVersion.C, GameVersion.E, GameVersion.Pt, GameVersion.B2, GameVersion.OR, GameVersion.UM, GameVersion.GP, GameVersion.SW, GameVersion.BD, GameVersion.PLA, GameVersion.SL, GameVersion.ZA])
        {
            var save = BlankSaveFile.Get(version, "Ash");
            for (ushort species = 1; species <= save.MaxSpeciesID; species++)
            {
                if (!save.Personal.IsSpeciesInGame(species))
                    continue;
                for (byte form = 0; form < save.Personal[species].FormCount; form++)
                {
                    var pk = save.BlankPKM;
                    (pk.Species, pk.Form) = (species, form);
                    var name = SpriteName.Get(pk, save);
                    if (save.Personal.IsPresentInGame(species, form) && !(version == GameVersion.GP && FormInfo.IsTotemForm(species, form)) && !Exists(name) && !Exists(name.TrimEnd('s'))) // some shiny pictures do not exist
                        missing.Add($"{version}: {name}");
                }
            }
        }
        bool Exists(string name) => File.Exists(Path.Combine(folder, name + ".png"));
        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }
}
