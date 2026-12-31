using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The bag, from SAV_Inventory.cs. Every pocket is a page.</summary>
internal sealed class ItemsForm : SaveForm
{
    private readonly SaveFile _save;
    private readonly PlayerBag _bag;
    private readonly string[] _names;
    private readonly List<string> _removed = [];

    /// <summary>A key item of Legends: Z-A that a save must not have.</summary>
    private const int TastyTrash = 2598;

    /// <summary>These games have one fixed place for every item, so items cannot be exchanged, only counted.</summary>
    private readonly bool _fixed;

    /// <summary>What the tools for a whole pocket use. Null until the user changes it.</summary>
    private int? _amount;

    /// <summary>
    /// Items whose count went down to 0 while the editor is open. They are no longer in the save, but keep their place
    /// on the page, so that the next tap does not hit another item.
    /// </summary>
    private readonly HashSet<InventoryItem> _used = new(ReferenceEqualityComparer.Instance);

    private string? _page;

    public ItemsForm(SaveFile save)
    {
        _save = save;
        _fixed = save is SAV9SV or SAV9ZA;
        _names = [.. GameInfo.Strings.GetItemStrings(save.Context, save.Version)];
        for (var i = 0; i < _names.Length; i++)
        {
            if (string.IsNullOrEmpty(_names[i]))
                _names[i] = $"(Item #{i:000})";
        }
        _bag = save.Inventory;
        Pages = [.. _bag.Pouches.Select((pouch, index) => new PageInfo(index.ToString(), GetTitle(pouch.Type)))];
        foreach (var pouch in _bag.Pouches)
            RemoveMisplaced(pouch);
    }

    public override IReadOnlyList<PageInfo> Pages { get; }

    private static string GetTitle(InventoryType type) => type switch
    {
        InventoryType.KeyItems => "Key items",
        InventoryType.TMHMs => "TMs",
        InventoryType.Balls => "Poké Balls",
        InventoryType.BattleItems => "Battle items",
        InventoryType.MailItems => "Mail",
        InventoryType.PCItems => "PC",
        InventoryType.FreeSpace => "Free space",
        InventoryType.ZCrystals => "Z-Crystals",
        InventoryType.MegaStones => "Mega Stones",
        _ => type.ToString(),
    };

    /// <summary>PKHeX also leaves out items that do not belong in their pocket, and says so.</summary>
    private void RemoveMisplaced(InventoryPouch pouch)
    {
        for (var i = 0; i < pouch.Items.Length; i++)
        {
            var item = pouch.Items[i];
            if (item.Index == 0 || pouch.CanContain((ushort)item.Index))
                continue;
            _removed.Add($"{GetTitle(pouch.Type)}: {GetName(item.Index)}");
            pouch.Items[i] = pouch.GetEmpty();
        }
        pouch.Sanitize(_names.Length - 1);
    }

    private string GetName(int item) => (uint)item < (uint)_names.Length ? _names[item] : $"(Item #{item:000})";

    private string? GetPicture(int item) => ItemConverter.GetItemDisplay(item, _save.Context) is > 0 and var shown
        ? HeldItemLumpUtil.GetIsLump(shown, _save.Context) switch
        {
            HeldItemLumpImage.TechnicalMachine => "item/tm",
            HeldItemLumpImage.TechnicalRecord => "item/tr",
            _ => $"item/{shown}",
        }
        : null;

    public override void Finish()
    {
        var shown = _bag.Pouches.Select(pouch => pouch.Items.ToArray()).ToList();
        foreach (var pouch in _bag.Pouches)
            Compress(pouch);
        _bag.CopyTo(_save);
        foreach (var (pouch, items) in _bag.Pouches.Zip(shown))
            items.CopyTo(pouch.Items, 0);
    }

    public override void Continue(SaveForm earlier) => _amount = ((ItemsForm)earlier)._amount;

    /// <summary>Moves empty places to the end.</summary>
    private static void Compress(InventoryPouch pouch)
    {
        var used = 0;
        for (var i = 0; i < pouch.Items.Length; i++)
        {
            if (IsUsed(pouch.Items[i]))
                pouch.Items[used++] = pouch.Items[i];
        }
        while (used < pouch.Items.Length)
            pouch.Items[used++] = pouch.GetEmpty();
    }

    /// <summary>Newer games remember items that were used up.</summary>
    private static bool IsUsed(InventoryItem item) => item.Index != 0 && (item.Count > 0 || item is IItemNewFlag);

    public override void Add(FormBuilder form, string page)
    {
        var pouch = _bag.Pouches[GetNumber(page, _bag.Pouches.Count)];
        if (page != _page)
            _used.Clear();
        _page = page;
        if (_removed.Count > 0)
            form.Lines("Items that do not belong there were taken out", _removed);
        AddItems(form, pouch);
        AddTools(form, pouch);
    }

    private void AddItems(FormBuilder form, InventoryPouch pouch)
    {
        var used = Enumerable.Range(0, pouch.Items.Length).Where(i => IsUsed(pouch.Items[i]) || _used.Contains(pouch.Items[i])).ToList();
        if (_fixed)
            used.Sort((a, b) => string.Compare(GetName(pouch.Items[a].Index), GetName(pouch.Items[b].Index), StringComparison.CurrentCulture));
        var shown = form.Find(used, i => GetName(pouch.Items[i].Index));

        List<ComboItem> choices = [new("None", 0)];
        foreach (var item in pouch.GetAllItems())
            choices.Add(new ComboItem(GetName(item), item));
        choices.Sort(1, choices.Count - 1, Comparer<ComboItem>.Create((a, b) => string.Compare(a.Text, b.Text, StringComparison.CurrentCulture)));

        var sample = pouch.GetEmpty();
        List<string> columns = _fixed ? ["Count"] : ["Item", "Count"];
        if (sample is IItemFavorite)
            columns.Add("Fav.");
        if (sample is IItemNewFlag)
            columns.Add("New");
        if (sample is IItemFreeSpace or IItemFreeSpaceIndex)
            columns.Add("Free");
        if (sample is IItemNewShopFlag)
            columns.Add("Shop");
        if (sample is IItemHeldFlag)
            columns.Add("Held");
        var table = form.Table("", [.. columns]);
        foreach (var i in shown)
            table.Rows.Add(AddItem(form, pouch, i, choices));

        if (_fixed)
            return;
        if (used.Count < pouch.Items.Length)
            form.Section("", form.Choice("add", "Add an item", 0, choices, item => Give(pouch, item)));
        else
            form.Lines("", ["This pocket is full."]);
    }

    private FormRow AddItem(FormBuilder form, InventoryPouch pouch, int i, List<ComboItem> choices)
    {
        var item = pouch.Items[i];
        var name = GetName(item.Index);
        var most = item is InventoryItem9a && item.Index == TastyTrash ? 0 : _bag.GetMaxCount(pouch.Type, item.Index);
        // Legends: Z-A drops the marks of an item that the player does not have.
        var noMarks = item is InventoryItem9a { Count: 0 };
        List<FormField> cells = [];
        if (!_fixed)
            cells.Add(form.Choice($"item{i}", $"Item {i + 1}", item.Index, choices, index => Exchange(pouch, i, index)));
        cells.Add(form.Int($"count{i}", $"{name}, count", item.Count, 0, Math.Max(item.Count, most), count => SetCount(item, (int)count), disabled: most == 0));
        if (item is IItemFavorite favorite)
            cells.Add(form.Bool($"favorite{i}", $"{name}, favorite", favorite.IsFavorite, on => favorite.IsFavorite = on, disabled: noMarks));
        if (item is IItemNewFlag recent)
            cells.Add(form.Bool($"new{i}", $"{name}, new", recent.IsNew, on => recent.IsNew = on, disabled: noMarks));
        if (item is IItemFreeSpace free)
            cells.Add(form.Bool($"free{i}", $"{name}, in free space", free.IsFreeSpace, on => free.IsFreeSpace = on));
        if (item is IItemFreeSpaceIndex place)
            cells.Add(form.Int($"free{i}", $"{name}, place in free space", place.FreeSpaceIndex, 0, 0x3FF, index => place.FreeSpaceIndex = (uint)index));
        if (item is IItemNewShopFlag shop)
            cells.Add(form.Bool($"shop{i}", $"{name}, new in shops", shop.IsNewShop, on => shop.IsNewShop = on, disabled: noMarks));
        if (item is IItemHeldFlag held)
            cells.Add(form.Bool($"held{i}", $"{name}, held", held.IsHeld, on => held.IsHeld = on, disabled: noMarks));
        return new FormRow(_fixed ? name : "", cells, GetPicture(item.Index));
    }

    private void SetCount(InventoryItem item, int count)
    {
        item.Count = count;
        if (!IsUsed(item))
            _used.Add(item);
    }

    private void Exchange(InventoryPouch pouch, int i, int index)
    {
        var item = pouch.Items[i];
        if (index == 0)
        {
            pouch.Items[i] = pouch.GetEmpty();
            Compress(pouch);
            return;
        }
        if (pouch.Items.Any(other => other != item && other.Index == index && IsUsed(other)))
            throw Invalid($"{GetName(index)} is already in this pocket.");
        item.Index = index;
        item.Count = _bag.Clamp(pouch.Type, index, Math.Max(1, item.Count));
    }

    private void Give(InventoryPouch pouch, int index)
    {
        if (index == 0)
            return;
        if (pouch.Items.Any(other => other.Index == index && IsUsed(other)))
            throw Invalid($"{GetName(index)} is already in this pocket.");
        Compress(pouch);
        var place = Array.FindIndex(pouch.Items, item => !IsUsed(item));
        pouch.Items[place] = pouch.GetEmpty(index, 1);
        if (pouch.Items[place] is IItemNewFlag recent)
            recent.IsNew = true;
    }

    private void AddTools(FormBuilder form, InventoryPouch pouch)
    {
        // The PC takes any item, and Free Space mirrors other pockets.
        var canFill = pouch.Type != InventoryType.PCItems && (pouch.Type != InventoryType.FreeSpace || _save is SAV8LA);
        var tools = form.Section("Whole pocket");
        if (canFill)
        {
            var amount = Math.Clamp(_amount ?? pouch.MaxCount - 4, 1, pouch.MaxCount);
            tools.Fields.Add(form.Int("amount", "Amount", amount, 1, pouch.MaxCount, value =>
            {
                _amount = (int)value;
                form.OnlyView = true;
            }));
            if (pouch.IsCramped)
            {
                tools.Actions.Add(form.Action("giveFirst", "Give the first that fit", () => GiveAll(pouch, amount, shuffle: false), Replaces));
                tools.Actions.Add(form.Action("giveRandom", "Give random items", () => GiveAll(pouch, amount, shuffle: true), Replaces));
            }
            else
            {
                tools.Actions.Add(form.Action("giveAll", "Give all items", () => GiveAll(pouch, amount, shuffle: false), Replaces));
            }
            tools.Actions.Add(form.Action("setAll", "Set all counts", () => pouch.ModifyAllCount(_bag, amount)));
        }
        tools.Actions.Add(form.Action("removeAll", "Remove all", () => RemoveAll(pouch), $"Everything in this pocket ({GetTitle(pouch.Type)}) will be removed."));
        if (_fixed)
            return;
        var sorting = form.Section("Sort by");
        AddSorting("Name", reverse => pouch.SortByName(_names, reverse));
        AddSorting("Count", pouch.SortByCount);
        AddSorting("Number", pouch.SortByIndex);

        void AddSorting(string by, Action<bool> sort)
        {
            sorting.Actions.Add(form.Action($"sort{by}", by, () => Sort(pouch, () => sort(false))));
            sorting.Actions.Add(form.Action($"sort{by}Reverse", $"{by}, reversed", () => Sort(pouch, () => sort(true))));
        }
    }

    private const string Replaces = "The items in this pocket will be replaced.";

    private static void Sort(InventoryPouch pouch, Action sort)
    {
        sort();
        Compress(pouch);
    }

    private void GiveAll(InventoryPouch pouch, int amount, bool shuffle)
    {
        var items = pouch.GetAllItems().ToArray();
        if (shuffle)
            Util.Rand.Shuffle(items);
        pouch.GiveAllItems(_bag, items, amount);
    }

    private void RemoveAll(InventoryPouch pouch)
    {
        if (!_fixed)
        {
            pouch.RemoveAll();
            return;
        }
        // Here an empty place would lose which item it is for.
        foreach (var item in pouch.Items)
            item.Count = 0;
    }
}
