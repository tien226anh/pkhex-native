using PKHeX.Core;
using PKHeX.Core.Searching;
using static PKHeX.Core.BoxManipType;

namespace PkhexBridge;

/// <param name="Tool">The name of a <see cref="BoxManipType"/>.</param>
/// <param name="Box">The box to change, or null for all boxes.</param>
/// <param name="Reverse">For sorting: the other way round.</param>
internal sealed record BoxToolArgs(int Save, string Tool, int? Box = null, bool Reverse = false);

/// <param name="Count">How many Pokémon it was about. If 0, nothing happened.</param>
/// <param name="Skipped">How many could not be changed.</param>
internal sealed record BoxToolResult(SaveInfo Save, int Count, int Skipped);

internal sealed record BoxToolGroup(string Id, string Title, IReadOnlyList<BoxTool> Tools);

internal sealed record BoxTool(string Id, string Label);

/// <param name="Wallpaper">The position in the list of wallpapers, or null if boxes have none.</param>
/// <param name="Count">How many Pokémon are in it.</param>
internal sealed record BoxDetail(string Name, int? Wallpaper, int Count);

/// <param name="Unlocked">How many boxes the player can use, for games that unlock them one by one.</param>
internal sealed record BoxLayout(
    IReadOnlyList<BoxDetail> Boxes, bool CanRename, int MaxNameLength, IReadOnlyList<FormOption> Wallpapers, int? Unlocked,
    IReadOnlyList<BoxToolGroup> Tools);

/// <summary>What is null stays as it is.</summary>
internal sealed record BoxSetArgs(int Save, int Box, string? Name = null, int? Wallpaper = null, int? Unlocked = null);

internal sealed record BoxMoveArgs(int Save, int Box, int To);

/// <summary>Sorting and changing whole boxes, and what boxes look like.</summary>
internal static class BoxMethods
{
    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("boxes.layout", json.SaveArgs, json.ResultBoxLayout, (args, _) => Layout(Sessions.Get(args.Save).Save));
        methods.Add("boxes.set", json.BoxSetArgs, json.ResultSaveInfo, (args, _) => Set(args));
        methods.Add("boxes.move", json.BoxMoveArgs, json.ResultSaveInfo, (args, _) => Move(args));
        methods.Add("boxes.run", json.BoxToolArgs, json.ResultBoxToolResult, (args, _) => Run(args));
    }

    public static string GetName(SaveFile save, int box)
    {
        var name = BoxUtil.GetBoxNames(save)[box];
        return string.IsNullOrWhiteSpace(name) ? BoxDetailNameExtensions.GetDefaultBoxName(box) : name;
    }

    private static BoxLayout Layout(SaveFile save)
    {
        var wallpapers = Wallpapers.GetNames(save);
        var boxes = Enumerable.Range(0, save.BoxCount).Select(box => new BoxDetail(GetName(save, box), wallpapers.Count == 0 ? null : ((IBoxDetailWallpaper)save).GetBoxWallpaper(box), CountBox(save, box)));
        return new BoxLayout(
            [.. boxes], save is IBoxDetailName, GetMaxNameLength(save), [.. wallpapers.Select((name, index) => new FormOption(index, name))],
            save.BoxesUnlocked > 0 ? Math.Min(save.BoxesUnlocked, save.BoxCount) : null, GetTools(save));
    }

    /// <summary>Only looks whether a slot is in use, because reading every Pokémon takes long.</summary>
    private static int CountBox(SaveFile save, int box)
    {
        var count = 0;
        var data = new byte[save.SIZE_BOXSLOT];
        for (var slot = 0; slot < save.BoxSlotCount; slot++)
        {
            save.GetBoxSlotRaw(box, slot, data);
            if (save.IsPKMPresent(data))
                count++;
        }
        return count;
    }

    /// <summary>The limits of PKHeX's SAV_BoxLayout.cs.</summary>
    private static int GetMaxNameLength(SaveFile save) => save switch
    {
        SAV2 { Japanese: false, Korean: false } => 16, // some characters take two
        SAV3RSBox => 8 + SAV3RSBox.BoxNamePrefix,
        { Generation: 6 or 7 } => 14,
        { Generation: >= 8 } => 16,
        _ => 8,
    };

    private static SaveInfo Set(BoxSetArgs args)
    {
        var session = Sessions.Get(args.Save);
        SlotAccess.CheckBox(session.Save, args.Box);
        session.History.Edit(args.Box, save =>
        {
            if (args.Name is { } name && name != GetName(save, args.Box))
                Rename(save, args.Box, name);
            if (args.Wallpaper is { } wallpaper)
            {
                if ((uint)wallpaper >= (uint)Wallpapers.GetNames(save).Count)
                    throw new BridgeException("invalid_value", "This game does not have that wallpaper.");
                ((IBoxDetailWallpaper)save).SetBoxWallpaper(args.Box, wallpaper);
            }
            if (args.Unlocked is { } unlocked && save.BoxesUnlocked > 0)
                save.BoxesUnlocked = Math.Clamp(unlocked, 1, save.BoxCount);
        });
        session.Box = args.Box;
        return SaveMethods.Describe(session);
    }

    private static void Rename(SaveFile save, int box, string name)
    {
        if (save is not IBoxDetailName names)
            throw new BridgeException("invalid_value", "Boxes have no names of their own in this game.");
        if (name.Length > GetMaxNameLength(save))
            throw new BridgeException("invalid_value", $"The name can have at most {GetMaxNameLength(save)} characters.");
        names.SetBoxName(box, name);
        if (name.Length > 0 && names.GetBoxName(box) != name && save is not SAV3RSBox)
            throw new BridgeException("invalid_value", "This game cannot store that name. It is too long or has characters the game does not know.");
    }

    /// <summary>Moves a box to another position. The boxes in between move by one.</summary>
    private static SaveInfo Move(BoxMoveArgs args)
    {
        var session = Sessions.Get(args.Save);
        SlotAccess.CheckBox(session.Save, args.Box);
        SlotAccess.CheckBox(session.Save, args.To);
        if (args.Box != args.To)
        {
            session.History.Edit(args.To, save =>
            {
                var step = Math.Sign(args.To - args.Box);
                for (var box = args.Box; box != args.To; box += step)
                {
                    // PKHeX's own check does not know the teams of all games. Its MoveBox is not used because it loses the last box.
                    if (IsProtected(save, box) || IsProtected(save, box + step) || !Swap(save, box, box + step))
                        throw new BridgeException("slot_locked", "Boxes with Pokémon in battle teams cannot be moved.");
                }
            });
        }
        session.Box = args.To;
        return SaveMethods.Describe(session);
    }

    private static bool Swap(SaveFile save, int a, int b)
    {
        if (save is not SAV3RSBox)
            return save.SwapBox(a, b);
        // Two boxes lie side by side in this game's data and share a name, which SwapBox does not know.
        for (var slot = 0; slot < save.BoxSlotCount; slot++)
        {
            if (!save.SwapBoxSlots(a, slot, b, slot))
                return false;
        }
        return true;
    }

    private static bool IsProtected(SaveFile save, int box) =>
        Enumerable.Range(0, save.BoxSlotCount).Any(slot => save.IsBoxSlotOverwriteProtected(box, slot));

    // Tools

    private static List<BoxToolGroup> GetTools(SaveFile save)
    {
        List<BoxToolGroup> groups = [];
        Add("sort", "Sort by", BoxManipDefaults.SortCommon);
        Add("sort", "Sort by, more", BoxManipDefaults.SortAdvanced);
        Add("modify", "Change all", BoxManipDefaults.ModifyCommon);
        Add("delete", "Delete", BoxManipDefaults.ClearCommon);
        return groups;

        void Add(string id, string title, IReadOnlyList<IBoxManip> tools) => groups.Add(new BoxToolGroup(id, title,
            [.. tools.Where(tool => tool.Usable(save)).DistinctBy(tool => tool.Type).Select(tool => new BoxTool(tool.Type.ToString(), GetLabel(tool.Type)))]));
    }

    private static string GetLabel(BoxManipType type) => type switch
    {
        SortSpecies => "Species",
        SortSpeciesReverse => "Species, reversed",
        SortLevel => "Level, lowest first",
        SortLevelReverse => "Level, highest first",
        SortDate => "Date met",
        SortName => "Species name",
        SortFavorite => "Favourites first",
        SortParty => "Party first",
        SortShiny => "Shiny first",
        SortAlpha => "Alpha first",
        SortRandom => "Random",
        SortUsage => "Use in battle",
        SortPotential => "IVs, best first",
        SortTraining => "EVs, most first",
        SortOwner => "Trainer",
        SortType => "Type",
        SortTypeTera => "Tera Type",
        SortVersion => "Game it is from",
        SortBST => "Base stats, lowest first",
        SortCP => "CP, lowest first",
        SortScale => "Size, smallest first",
        SortRibbons => "Ribbons, most first",
        SortMarks => "Marks, most first",
        SortLegal => "Legal first",
        SortEncounterType => "Kind of encounter",
        ModifyHatchEggs => "Hatch eggs",
        ModifyMaxFriendship => "Highest friendship",
        ModifyMaxLevel => "Level 100",
        ModifyResetMoves => "Suggested moves",
        ModifyRandomMoves => "Random moves",
        ModifyHyperTrain => "Suggested Hyper Training",
        ModifyGanbaru => "Highest effort levels",
        ModifyRemoveNicknames => "Remove nicknames",
        ModifyRemoveItem => "Remove held items",
        ModifyHeal => "Heal",
        DeleteAll => "All",
        DeleteEggs => "Eggs",
        DeletePastGen => "From earlier generations",
        DeleteForeign => "From other trainers",
        DeleteUntrained => "Untrained",
        DeleteItemless => "Without a held item",
        DeleteIllegal => "Illegal",
        DeleteClones => "Duplicates",
        _ => type.ToString(),
    };

    private static BoxToolResult Run(BoxToolArgs args)
    {
        var session = Sessions.Get(args.Save);
        if (args.Box is { } box)
            SlotAccess.CheckBox(session.Save, box);
        // Some types are in the lists twice, for different games.
        var tool = BoxManipUtil.ManipCategories.SelectMany(category => category)
            .FirstOrDefault(tool => tool.Type.ToString() == args.Tool && tool.Usable(session.Save))
            ?? throw new BridgeException("invalid_tool", "This is not possible in this game.");
        session.Activate();
        var (first, last) = args.Box is { } one ? (one, one) : (0, session.Save.BoxCount - 1);
        if (Enumerable.Range(first, last - first + 1).Any(index => IsLocked(session.Save, index)))
            throw new BridgeException("slot_locked", "Some of these Pokémon are locked by the game, for example because they are in a battle team.");

        var (count, skipped) = (0, 0);
        session.History.TryEdit(args.Box, save =>
        {
            var reverse = args.Reverse && tool is BoxManipSort or BoxManipSortComplex;
            (count, skipped) = Run(tool, save, new BoxManipParam(first, last, reverse));
            return count > 0;
        });
        return new BoxToolResult(SaveMethods.Describe(session), count, skipped);
    }

    private static bool IsLocked(SaveFile save, int box) => Enumerable.Range(0, save.BoxSlotCount).Any(slot => save.IsBoxSlotLocked(box, slot) && save.GetBoxSlotAtIndex(box, slot).Species != 0);

    private static (int Count, int Skipped) Run(IBoxManip tool, SaveFile save, BoxManipParam range)
    {
        var seen = new HashSet<string>();
        var getHash = SearchUtil.GetCloneDetectMethod(CloneDetectionMethod.HashDetails);
        Func<PKM, bool>? remove = tool switch
        {
            BoxManipClear clear => clear.Criteria,
            BoxManipClearComplex clear => pk => clear.Criteria(pk, save),
            { Type: DeleteClones } => pk => !seen.Add(getHash(pk)), // the first one stays
            _ => null,
        };
        Action<PKM>? change = tool switch
        {
            BoxManipModify modify => modify.Action,
            BoxManipModifyComplex modify => pk => modify.Action(pk, save),
            _ => null,
        };
        if (remove is null && change is null)
        {
            // Sorting only moves the raw data. It returns the number of slots.
            var present = Enumerable.Range(range.Start, range.Stop - range.Start + 1).Sum(box => save.GetBoxData(box).Count(pk => pk.Species != 0));
            return (tool.Execute(save, range) > 0 ? present : 0, 0);
        }

        // PKHeX writes the raw data here, which goes wrong in Japanese Stadium saves and forgets the party in Let's Go.
        var (count, skipped) = (0, 0);
        for (var box = range.Start; box <= range.Stop; box++)
        {
            for (var slot = 0; slot < save.BoxSlotCount; slot++)
            {
                var at = new SlotRef(SlotAccess.Box, box, slot);
                var pk = SlotAccess.Read(save, at);
                if (pk.Species == 0 || save.IsBoxSlotOverwriteProtected(box, slot))
                    continue;
                if (remove is not null)
                {
                    if (!remove(pk) || save.GetBoxSlotFlags(box, slot).IsParty() >= 0)
                        continue;
                    pk = save.BlankPKM;
                }
                else
                {
                    try
                    {
                        change!(pk);
                    }
                    catch (Exception e) when (e is ArgumentException or InvalidOperationException or IndexOutOfRangeException)
                    {
                        skipped++; // PKHeX fails on some Pokémon that cannot exist
                        continue;
                    }
                    pk.RefreshChecksum();
                }
                SlotAccess.Write(save, at, pk, EntityImportSettings.Verbatim);
                count++;
            }
        }
        return (count, skipped);
    }
}
