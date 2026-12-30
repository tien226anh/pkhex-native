using PKHeX.Core;

namespace PkhexBridge;

internal sealed record BoxArgs(int Save, int Index);

/// <summary>One box slot. Both numbers count from 0.</summary>
internal sealed record SlotArgs(int Save, int Box, int Slot);

internal sealed record BoxInfo(int Index, string Name, int SlotCount, IReadOnlyList<PokemonInfo> Pokemon);

internal sealed record PokemonInfo(
    int Slot, int SpeciesId, string Species, string Form, string Nickname,
    int Level, bool Shiny, bool Egg, bool Legal, string LegalityReport);

internal static class SlotMethods
{
    public static void Register(MethodTable methods)
    {
        methods.Add("slots.box", BridgeJson.Default.BoxArgs, BridgeJson.Default.ResultBoxInfo, (args, _) => Box(args));
        methods.Add("slots.delete", BridgeJson.Default.SlotArgs, BridgeJson.Default.ResultSaveInfo, (args, _) => Delete(args));
    }

    /// <summary>Lists the occupied slots of one box, with a legality check for each.</summary>
    private static BoxInfo Box(BoxArgs args)
    {
        var session = Sessions.Get(args.Save);
        var save = session.Save;
        var index = args.Index;
        CheckBox(save, index);

        session.Activate();
        var pokemon = new List<PokemonInfo>();
        for (var slot = 0; slot < save.BoxSlotCount; slot++)
        {
            var pk = save.GetBoxSlotAtIndex(index, slot);
            if (pk.Species != 0)
                pokemon.Add(Describe(pk, slot));
        }
        var name = BoxUtil.GetBoxNames(save)[index];
        if (string.IsNullOrWhiteSpace(name))
            name = BoxDetailNameExtensions.GetDefaultBoxName(index);
        session.Box = index;
        return new BoxInfo(index, name, save.BoxSlotCount, pokemon);
    }

    private static SaveInfo Delete(SlotArgs args)
    {
        var session = Sessions.Get(args.Save);
        CheckSlot(session.Save, args.Box, args.Slot);
        session.History.Edit(args.Box, save => Write(save, args.Box, args.Slot, save.BlankPKM, EntityImportSettings.Verbatim));
        session.Box = args.Box;
        return SaveMethods.Describe(session);
    }

    public static void CheckSlot(SaveFile save, int box, int slot)
    {
        CheckBox(save, box);
        if ((uint)slot >= (uint)save.BoxSlotCount)
            throw new BridgeException("invalid_slot", $"Slot {slot + 1} does not exist in this box.");
    }

    /// <summary>Puts a Pokémon in a slot. An empty one clears the slot. The Pokémon itself may change.</summary>
    public static void Write(SaveFile save, int box, int slot, PKM pk, EntityImportSettings settings)
    {
        var info = new SlotInfoBox(box, slot, save);
        if (!info.CanWriteTo(save))
            throw new BridgeException("slot_locked", "The game has locked this slot, for example because the Pokémon is in a battle team.");
        if (save is SAV1StadiumJ stadium)
            Write(stadium, box, slot, (PK1)pk);
        else
            info.WriteTo(save, pk, settings);
    }

    /// <summary>
    /// PKHeX 26.12.2 writes these slots in the layout of a single Pokémon file, which its own reader does not expect
    /// and which is longer than the slot, so it damages the next one too.
    /// </summary>
    private static void Write(SAV1StadiumJ save, int box, int slot, PK1 pk)
    {
        const int size = 0x21; // without the names
        if (pk.Species != 0)
            pk.Stat_LevelBox = pk.CurrentLevel;
        var data = save.Data.Slice(save.GetBoxSlotOffset(box, slot), save.SIZE_STORED);
        data.Clear();
        pk.Data[..size].CopyTo(data);
        pk.NicknameTrash.CopyTo(data[size..]);
        pk.OriginalTrainerTrash.CopyTo(data[(size + pk.NicknameTrash.Length)..]);
    }

    private static void CheckBox(SaveFile save, int box)
    {
        if ((uint)box >= (uint)save.BoxCount)
            throw new BridgeException("invalid_box", $"Box {box + 1} does not exist in this save.");
    }

    private static PokemonInfo Describe(PKM pk, int slot)
    {
        var strings = GameInfo.Strings;
        var legality = new LegalityAnalysis(pk, StorageSlotType.Box);
        var species = pk.Species < strings.Species.Count ? strings.Species[pk.Species] : $"#{pk.Species}";
        return new PokemonInfo(slot, pk.Species, species,
            FormConverter.GetStringFromForm(pk.Species, pk.Form, strings, pk.Context),
            pk.Nickname, pk.CurrentLevel, pk.IsShiny, pk.IsEgg, legality.Valid, legality.Report());
    }
}
