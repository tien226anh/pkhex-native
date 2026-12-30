using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The honey trees of Diamond, Pearl and Platinum, from SAV_HoneyTree.cs.</summary>
internal sealed class HoneyTreeForm : SaveForm
{
    private const int MaxTime = 1440;

    /// <summary>A Pokémon is there once this many minutes or fewer are left.</summary>
    private const int CatchableTime = 1080;

    private static readonly string[] Places =
    [
        "Route 205, Floaroma Town side", "Route 205, Eterna City side", "Route 206", "Route 207", "Route 208", "Route 209",
        "Route 210, Solaceon Town side", "Route 210, Celestic Town side", "Route 211", "Route 212, Hearthome City side",
        "Route 212, Pastoria City side", "Route 213", "Route 214", "Route 215", "Route 218", "Route 221", "Route 222",
        "Valley Windworks", "Eterna Forest", "Fuego Ironworks", "Floaroma Meadow",
    ];

    private static readonly IReadOnlyList<ComboItem> Groups = FormBuilder.Items("None", "Common", "Rare", "Munchlax");

    private readonly SAV4Sinnoh _save;
    private readonly byte[] _munchlaxTrees = new byte[4];

    public HoneyTreeForm(SAV4Sinnoh save)
    {
        _save = save;
        HoneyTreeUtil.CalculateMunchlaxTrees(save.ID32, _munchlaxTrees);
    }

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
        {
            form.Lines("Trees that can have Munchlax", [.. _munchlaxTrees.Distinct().Order().Select(tree => Places[tree])]);
            form.Section("Trees", [.. Places.Select((place, index) => FormBuilder.Link($"tree:{index}", place, Describe(_save.GetHoneyTree(index))))]);
        }
        else if (page.StartsWith("tree:"))
        {
            AddTree(form, GetNumber(page, Places.Length));
        }
        else
        {
            throw NoPage();
        }
    }

    private string Describe(HoneyTreeValue tree) => tree.Time == 0 ? "No honey" : $"{GetSpecies(tree)}, {tree.Time} minutes left";

    private string GetSpecies(HoneyTreeValue tree)
    {
        if (tree.Group is <= 0 or > 3 || tree.Slot is < 0 or > 5)
            return "Nothing";
        var names = GameInfo.Strings.specieslist;
        var species = _save.GetHoneyTreeSpecies(tree.Group, tree.Slot);
        // The two versions differ in one Pokémon.
        return species == (int)Species.Silcoon ? $"{names[species]} (Diamond) or {names[(int)Species.Cascoon]} (Pearl)" : names[species];
    }

    private void AddTree(FormBuilder form, int index)
    {
        (form.Title, form.Parent) = (Places[index], Main);
        var tree = _save.GetHoneyTree(index);
        var isWrong = tree.Group == (int)HoneyTreeSlotGroup.Munchlax && !_munchlaxTrees.Contains((byte)index);
        form.Section("",
            form.Int("time", "Minutes left", tree.Time, 0, MaxTime, time => Change(tree => tree.Time = (uint)time)),
            form.Choice("group", "Group", tree.Group, Groups, group => Change(tree => tree.Group = group),
                mark: isWrong ? "Munchlax from this tree is not legal for this trainer." : null),
            form.Int("slot", "Place in the group", tree.Slot, 0, 5, slot => Change(tree => tree.Slot = (int)slot)),
            FormBuilder.Info("species", "Pokémon", GetSpecies(tree)),
            form.Int("shake", "How strongly the tree shakes", tree.Shake, 0, 3, shake => Change(tree => tree.Shake = (int)shake)))
            .Actions.Add(form.Action("catchable", "Make it appear now", () => Change(tree => tree.Time = CatchableTime)));

        void Change(Action<HoneyTreeValue> change)
        {
            var tree = _save.GetHoneyTree(index);
            change(tree);
            _save.SetHoneyTree(tree, index);
        }
    }
}
