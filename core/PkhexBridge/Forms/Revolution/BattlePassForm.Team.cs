using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Pokémon of a Battle Pass. They are copies of those in the party and the boxes.</summary>
internal sealed partial class BattlePassForm
{
    private const int FirstPokemon = 0x1FC, StoredSize = BattlePass.PokeSize - 4;
    private const byte NoBox = byte.MaxValue;

    private void AddTeam(FormBuilder form, int index, BattlePass pass)
    {
        var type = Passes.GetPassType(index);
        var count = Enumerable.Range(0, BattlePass.Count).TakeWhile(pass.GetPartySlotPresent).Count();
        var available = GetAvailable();
        for (var i = 0; i < BattlePass.Count; i++)
        {
            var slot = i;
            if (!pass.GetPartySlotPresent(i))
            {
                // The game expects no gaps.
                if (i == count)
                    form.Section("Add a Pokémon", form.Choice("add", "From the party or a box", -1, available, chosen => Put(slot, chosen)));
                continue;
            }

            var pk = Read(pass, i);
            var (box, place) = pass.GetPartySlotBoxSlot(i);
            var section = form.Section($"Pokémon {i + 1}",
                FormBuilder.Info($"pokemon{i}", "Pokémon", PokemonText.Describe(pk)),
                form.Choice($"replace{i}", "Replace with", -1, available, chosen => Put(slot, chosen)),
                form.Int($"box{i}", "Box it came from", box, 0, byte.MaxValue, value => pass.SetPartySlotBoxSlot(slot, (byte)value, pass.GetPartySlotBoxSlot(slot).Slot),
                    "0 is the party, 255 means it is gone"),
                form.Int($"place{i}", "Place in the box", place, 0, byte.MaxValue, value => pass.SetPartySlotBoxSlot(slot, pass.GetPartySlotBoxSlot(slot).Box, (byte)value), "Begins with 0"),
                form.Int($"flags{i}", "Flags", pass.GetPartySlotFlags(i), 0, short.MaxValue, value => pass.SetPartySlotFlags(slot, (ushort)value)));
            section.Actions.Add(form.ExportAction($"export{i}", "Export", () => Export(pk)));
            section.Actions.Add(form.Action($"remove{i}", "Remove", () => pass.DeletePartySlot(slot), "Remove this Pokémon from the Battle Pass?"));
        }

        void Put(int slot, int chosen)
        {
            if (chosen < 0)
                return;
            var (box, place) = (chosen / save.BoxSlotCount, chosen % save.BoxSlotCount);
            Write(pass, slot, (BK4)(box == 0 ? save.GetPartySlotAtIndex(place) : save.GetBoxSlotAtIndex(box - 1, place)));
            if (type == BattlePassType.Custom)
                pass.SetPartySlotBoxSlot(slot, (byte)box, (byte)place);
            else if (type == BattlePassType.Rental)
                pass.SetPartySlotBoxSlot(slot, NoBox, 0);
        }
    }

    /// <summary>What is in the party, as box 0, and in the boxes.</summary>
    private List<ComboItem> GetAvailable()
    {
        List<ComboItem> items = [new("None", -1)];
        for (var i = 0; i < save.PartyCount; i++)
            Add(save.GetPartySlotAtIndex(i), "Party", 0, i);
        for (var box = 0; box < save.BoxCount; box++)
        {
            var name = save.GetBoxName(box);
            for (var i = 0; i < save.BoxSlotCount; i++)
                Add(save.GetBoxSlotAtIndex(box, i), name, box + 1, i);
        }
        return items;

        void Add(PKM pk, string place, int box, int slot)
        {
            if (pk.Species != 0)
                items.Add(new ComboItem($"{GameInfo.Strings.specieslist[pk.Species]}, level {pk.CurrentLevel} ({place} {slot + 1})", (box * save.BoxSlotCount) + slot));
        }
    }

    private static Span<byte> GetStored(BattlePass pass, int slot) => pass.Data.Slice(FirstPokemon + (slot * BattlePass.PokeSize), StoredSize);

    private static BK4 Read(BattlePass pass, int slot)
    {
        var data = GetStored(pass, slot).ToArray();
        PokeCrypto.Decrypt4BE(data);
        var pk = new BK4(data);
        pk.ForcePartyData(); // for the level
        return pk;
    }

    /// <summary>PKHeX writes a Pokémon of the party here, for which a Battle Pass has no room, and fails.</summary>
    private static void Write(BattlePass pass, int slot, BK4 pk)
    {
        pk = pk.Clone();
        (pk.IsDecryptedStateBox, pk.IsDecryptedStateParty) = (true, false);
        pk.WriteEncryptedDataStored(GetStored(pass, slot));
        pass.SetPartySlotPresent(slot, true);
    }

    private static FormFile Export(BK4 pk)
    {
        var data = new byte[pk.SIZE_PARTY];
        pk.WriteDecryptedDataParty(data);
        return new FormFile(pk.FileName, data);
    }
}
