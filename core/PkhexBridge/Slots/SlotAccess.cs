using PKHeX.Core;

namespace PkhexBridge;

/// <summary>A place for one Pokémon. All numbers count from 0.</summary>
/// <param name="Area">One of the constants in <see cref="SlotAccess"/>.</param>
/// <param name="Group">The box, daycare or team. 0 for the other areas.</param>
internal sealed record SlotRef(string Area, int Group, int Slot);

/// <summary>Reads and writes all the places where a save keeps Pokémon.</summary>
internal static class SlotAccess
{
    public const string Box = "box", Party = "party", Daycare = "daycare", Other = "other", Team = "team";

    public const int PartySize = 6;

    /// <summary>Finds a slot. Null for registered teams, which PKHeX only gives as copies.</summary>
    public static ISlotInfo? Locate(SaveFile save, SlotRef at)
    {
        var (group, slot) = (at.Group, at.Slot);
        switch (at.Area)
        {
            case Box:
                CheckBox(save, group);
                Check(slot, save.BoxSlotCount);
                return new SlotInfoBox(group, slot, save);
            case Party when save.HasParty:
                Check(slot, PartySize);
                return new SlotInfoParty(slot);
            case Daycare:
                var daycares = GetDaycares(save);
                Check(group, daycares.Count);
                Check(slot, daycares[group].DaycareSlotCount);
                return new SlotInfoMisc(daycares[group].GetDaycareSlot(slot), slot) { Type = StorageSlotType.Daycare };
            case Other:
                var others = save.GetExtraSlots(true);
                Check(slot, others.Count);
                return others[slot];
            case Team when save is SAV_STADIUM stadium:
                var teams = stadium.GetRegisteredTeams();
                Check(group, teams.Length);
                Check(slot, teams[group].Slots.Length);
                return null;
            default:
                throw new BridgeException("invalid_slot", "This save does not have that place.");
        }

        static void Check(int index, int count)
        {
            if ((uint)index >= (uint)count)
                throw new BridgeException("invalid_slot", $"Slot {index + 1} does not exist here.");
        }
    }

    public static void CheckBox(SaveFile save, int box)
    {
        if ((uint)box >= (uint)save.BoxCount)
            throw new BridgeException("invalid_box", $"Box {box + 1} does not exist in this save.");
    }

    public static IReadOnlyList<IDaycareStorage> GetDaycares(SaveFile save) => save switch
    {
        IDaycareMulti several => [.. Enumerable.Range(0, several.DaycareCount).Select(index => several[index])],
        IDaycareStorage one => [one],
        _ => [],
    };

    public static PKM Read(SaveFile save, SlotRef at) =>
        Locate(save, at)?.Read(save) ?? ((SAV_STADIUM)save).GetRegisteredTeams()[at.Group].Slots[at.Slot];

    /// <summary>What legality depends on, for example because some Pokémon can only be in the party.</summary>
    public static StorageSlotType GetStorageType(SaveFile save, SlotRef at) => Locate(save, at)?.Type ?? StorageSlotType.Box;

    public static bool CanWrite(SaveFile save, SlotRef at) => Locate(save, at)?.CanWriteTo(save) == true;

    /// <summary>What to call the place, for example "Box 1, slot 2".</summary>
    public static string Describe(SlotRef at) => at.Area switch
    {
        Box => $"Box {at.Group + 1}, slot {at.Slot + 1}",
        Party => $"Party, slot {at.Slot + 1}",
        _ => $"Slot {at.Slot + 1}",
    };

    /// <summary>Puts a Pokémon in a slot, or clears it with an empty one. The Pokémon itself may change.</summary>
    /// <returns>Where it is now. In the party there are no gaps.</returns>
    public static SlotRef Write(SaveFile save, SlotRef at, PKM pk, EntityImportSettings settings)
    {
        var slot = Locate(save, at);
        CheckWritable(save, at);
        if (slot!.CanWriteTo(save, pk) == WriteBlockedMessage.InvalidPartyConfiguration)
            throw EmptyParty;
        if (pk.Species == 0)
        {
            CheckNotNeeded(save, at);
            LeaveParty(save, at);
            settings = EntityImportSettings.FromFlags(EntityImportFlags.Checksum); // empty slots have one too
        }
        var needsParty = HasFighter(save);
        if (save is SAV1StadiumJ stadium)
            Write(stadium, at.Group, at.Slot, (PK1)pk);
        else
            slot.WriteTo(save, pk, settings);
        if (needsParty && !HasFighter(save))
            throw EmptyParty;
        return at.Area == Party ? at with { Slot = Math.Clamp(at.Slot, 0, Math.Max(0, save.PartyCount - 1)) } : at;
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

    /// <summary>Moves a Pokémon, or copies it. The copy keeps every byte unless a box and the party store different things.</summary>
    /// <param name="overwrite">Whether a Pokémon in the target slot disappears instead of trading places.</param>
    /// <returns>Where the Pokémon is now.</returns>
    public static SlotRef Move(SaveFile save, SlotRef from, SlotRef to, bool copy, bool overwrite)
    {
        var pk = Read(save, from);
        if (pk.Species == 0)
            throw new BridgeException("empty_slot", "There is no Pokémon in this slot.");
        CheckWritable(save, to);
        if (!copy)
            CheckWritable(save, from);
        var replaced = Read(save, to).Species != 0;
        var trade = !copy && !(overwrite && replaced);
        // Teams follow a Pokémon that trades places inside the boxes. In all other cases they would end up with another one.
        if (!trade || from.Area != Box || to.Area != Box)
        {
            if (replaced)
                CheckNotNeeded(save, to);
            if (!copy)
                CheckNotNeeded(save, from);
        }
        var needsParty = HasFighter(save);

        if (Locate(save, from) is not { } source)
            return Write(save, to, pk.Clone(), EntityImportSettings.SlotTransition);
        var target = Locate(save, to)!;
        var editor = new SlotEditor<Nothing>(save);
        SlotTouchResult result;
        if (copy)
        {
            result = editor.Clone(source, target);
        }
        else if (trade)
        {
            result = editor.Swap(source, target);
            if (result == SlotTouchResult.Success && from.Area == Box && to.Area == Box)
                UpdateTeams(save, GetIndex(save, from), GetIndex(save, to));
        }
        else
        {
            result = editor.Clone(source, target);
            if (result == SlotTouchResult.Success)
                Write(save, from, save.BlankPKM, EntityImportSettings.Verbatim);
        }
        if (needsParty && !HasFighter(save))
            throw EmptyParty;
        if (result != SlotTouchResult.Success)
            throw new BridgeException("move_failed", "The game does not allow this Pokémon to go there.");
        if (to.Area != Party)
            return to;
        var gap = !copy && !trade && from.Area == Party && from.Slot < to.Slot ? 1 : 0;
        return to with { Slot = Math.Min(to.Slot - gap, save.PartyCount - 1) };
    }

    private static int GetIndex(SaveFile save, SlotRef at) => (at.Group * save.BoxSlotCount) + at.Slot;

    /// <summary>PKHeX does not update the battle teams of these games when Pokémon move, and does not store them either.</summary>
    private static void UpdateTeams(SaveFile save, int from, int to)
    {
        var teams = save switch
        {
            SAV8SWSH swsh => swsh.TeamIndexes,
            SAV9SV sv => sv.TeamIndexes,
            SAV9ZA za => za.TeamIndexes,
            _ => null,
        };
        if (teams is null)
            return;
        SlotPointerUtil.UpdateSwapSlot(from, to, teams.TeamSlots);
        teams.SaveBattleTeams();
    }

    /// <summary>
    /// Some games keep boxes without gaps, so a Pokémon moves forward once the edit is done.
    /// </summary>
    /// <returns>The nearest place at or before <paramref name="at"/> that holds <paramref name="pk"/>.</returns>
    public static SlotRef Find(SaveFile save, SlotRef at, PKM pk)
    {
        if (at.Area != Box)
            return at;
        for (var index = GetIndex(save, at); index >= 0; index--)
        {
            save.GetBoxSlotFromIndex(index, out var box, out var slot);
            if (IsSame(save.GetBoxSlotAtIndex(box, slot), pk))
                return new SlotRef(Box, box, slot);
        }
        return at;
    }

    private static bool IsSame(PKM a, PKM b) =>
        a.Species == b.Species && a.Nickname == b.Nickname && a.OriginalTrainerName == b.OriginalTrainerName && a.EXP == b.EXP
        && a.ID32 == b.ID32 && a.PID == b.PID && a.Move1 == b.Move1 && a.Move2 == b.Move2 && a.Move3 == b.Move3 && a.Move4 == b.Move4;

    private static void CheckWritable(SaveFile save, SlotRef at)
    {
        if (CanWrite(save, at))
            return;
        throw at.Area == Box
            ? new BridgeException("slot_locked", "The game has locked this slot, for example because the Pokémon is in a battle team.")
            : new BridgeException("slot_locked", "Pokémon can only be copied from here. The game itself has to put them here or take them away.");
    }

    /// <summary>Pokémon in battle teams must not disappear, because the team would then point to another one or to none.</summary>
    private static void CheckNotNeeded(SaveFile save, SlotRef at)
    {
        if (at.Area != Box)
            return;
        var flags = save.GetBoxSlotFlags(at.Group, at.Slot);
        if (flags.IsBattleTeam() >= 0)
            throw new BridgeException("slot_locked", "This Pokémon is in a battle team. It can only trade places with others in the boxes.");
        if (flags.HasFlag(StorageSlotSource.Starter))
            throw new BridgeException("slot_locked", "This is the partner Pokémon, which the game needs. It can only trade places with others.");
    }

    /// <summary>In Let's Go the party is a list of box slots, so a Pokémon has to leave that list before it goes.</summary>
    private static void LeaveParty(SaveFile save, SlotRef at)
    {
        if (save is not SAV7b go || at.Area != Box)
            return;
        var member = go.GetBoxSlotFlags(at.Group, at.Slot).IsParty();
        if (member >= 0 && !go.Storage.ClearPartySlot(member))
            throw EmptyParty;
    }

    private static BridgeException EmptyParty => new("empty_party", "The party needs at least one Pokémon that is not an egg.");

    private static bool HasFighter(SaveFile save) => save.HasParty && save.PartyData.Any(pk => pk.Species != 0 && !pk.IsEgg);
}
