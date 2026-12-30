using PKHeX.Core;

namespace PkhexBridge;

/// <summary>What the save knows about the Pokémon Global Link, from SAV_GlobalLink5.cs.</summary>
internal sealed class GlobalLinkForm(SAV5 save) : SaveForm
{
    private const string ItemPage = "items", FurniturePage = "furniture";
    private const int NoFurniture = 0x7F, MaxNameLength = 12;

    public override IReadOnlyList<PageInfo> Pages { get; } = [new(Main, "General"), new(ItemPage, "Items"), new(FurniturePage, "Furniture")];

    public override void Add(FormBuilder form, string page)
    {
        var link = save.GlobalLink;
        switch (page)
        {
            case Main:
                AddGeneral(form, link);
                break;
            case ItemPage:
                AddItems(form, link);
                break;
            case FurniturePage:
                AddFurniture(form, link);
                break;
            default:
                throw NoPage();
        }
    }

    private static void AddGeneral(FormBuilder form, GlobalLink5 link)
    {
        var date = link.UploadDate;
        form.Section("",
            form.Bool("registered", "Registered", link.IsRegistered, on => link.IsRegistered = on),
            form.Bool("fullAccess", "The account has full access", link.IsAccountFullAccess, on => link.IsAccountFullAccess = on),
            form.Bool("asleep", "A Pokémon is tucked in", link.IsSlotPresent, on => link.IsSlotPresent = on),
            form.Date("uploaded", "Last sent", date.IsValid ? date.ToDateOnly() : null, day =>
            {
                if (day is null)
                    date.SetEmpty();
                else if (day.Value.Year > 2099)
                    throw Invalid("Enter a date from 2000 to 2099.");
                else
                    date.FromDateOnly(day.Value);
            }),
            form.Int("uploads", "Times sent", link.UploadCount, -1, int.MaxValue, count => link.UploadCount = (int)count, "-1 means never"),
            form.Int("status", "Status", link.UploadStatus, 0, byte.MaxValue, value => link.UploadStatus = (byte)value));
        form.Section("Downloads",
            form.Int("musical", "Musical show", link.Musical, 0, byte.MaxValue, value => link.Musical = (byte)value),
            form.Int("cGear", "C-Gear skin", link.CGearSkin, 0, byte.MaxValue, value => link.CGearSkin = (byte)value),
            form.Int("dex", "Pokédex skin", link.DexSkin, 0, byte.MaxValue, value => link.DexSkin = (byte)value));
    }

    private static void AddItems(FormBuilder form, GlobalLink5 link)
    {
        var table = form.Table("Items from the Dream World", "Item", "Count");
        for (var i = 0; i < GlobalLink5.CountItems; i++)
        {
            var index = i;
            var item = link.GetItem(i);
            table.Rows.Add(new FormRow($"{i + 1}",
            [
                form.Choice($"item{i}", $"Item {i + 1}", item, "items", chosen =>
                {
                    link.SetItem(index, (ushort)chosen);
                    if (chosen == 0)
                        link.SetItemQuantity(index, 0);
                    else if (link.GetItemQuantity(index) == 0)
                        link.SetItemQuantity(index, 1);
                }),
                form.Int($"count{i}", $"Count of item {i + 1}", link.GetItemQuantity(i), 0, byte.MaxValue, count => link.SetItemQuantity(index, (byte)count)),
            ], $"item/{item}"));
        }
    }

    private static void AddFurniture(FormBuilder form, GlobalLink5 link)
    {
        form.Section("",
            form.Int("selected", "In use", link.SelectedFurnitureIndex, 0, NoFurniture, value => link.SelectedFurnitureIndex = (byte)value, $"{NoFurniture} means none"),
            form.Bool("synchronized", "Sent to the Global Link", link.IsFurnitureSynchronized, on => link.IsFurnitureSynchronized = on));
        for (var i = 0; i < GlobalLink5.CountFurniture; i++)
        {
            var furniture = link.GetFurniture(i);
            var section = form.Section($"Furniture {i + 1}",
                form.Int($"furniture{i}", "Number", furniture.Value, 0, ushort.MaxValue, value => furniture.Value = (ushort)value),
                form.Text($"name{i}", "Name", furniture.Name, MaxNameLength, name =>
                {
                    if (name != furniture.Name)
                        furniture.Name = name;
                }));
            section.Actions.Add(form.Action($"clear{i}", "Clear", furniture.Clear));
        }
    }
}
