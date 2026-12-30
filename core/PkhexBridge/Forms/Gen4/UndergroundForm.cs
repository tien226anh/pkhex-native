using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Underground of Diamond, Pearl and Platinum, from SAV_Underground.cs.</summary>
internal sealed class UndergroundForm(SAV4Sinnoh save) : SaveForm
{
    private const int Size = SAV4Sinnoh.UG_POUCH_SIZE;

    private static readonly IReadOnlyList<ComboItem> Goods = GetItems(GameInfo.Strings.uggoods);
    private static readonly IReadOnlyList<ComboItem> Spheres = GetItems(GameInfo.Strings.ugspheres);
    private static readonly IReadOnlyList<ComboItem> Traps = GetItems(GameInfo.Strings.ugtraps);
    private static readonly IReadOnlyList<ComboItem> Treasures = GetItems(GameInfo.Strings.ugtreasures);

    private static IReadOnlyList<ComboItem> GetItems(string[] names) =>
    [
        new ComboItem("None", 0),
        .. names.Select((name, index) => new ComboItem(name, index)).Skip(1).Where(item => item.Text.Length > 0).OrderBy(item => item.Text, StringComparer.CurrentCulture),
    ];

    public override IReadOnlyList<PageInfo> Pages { get; } =
        [new(Main, "Records"), new("goods", "Goods"), new("spheres", "Spheres"), new("traps", "Traps"), new("treasures", "Treasures")];

    public override void Add(FormBuilder form, string page)
    {
        switch (page)
        {
            case Main:
                AddRecords(form);
                break;
            case "goods":
                AddPouch(form, Goods, () => save.GetUGI_Goods());
                break;
            case "spheres":
                AddSpheres(form);
                break;
            case "traps":
                AddPouch(form, Traps, () => save.GetUGI_Traps());
                break;
            case "treasures":
                AddPouch(form, Treasures, () => save.GetUGI_Treasures());
                break;
            default:
                throw NoPage();
        }
    }

    private void AddRecords(FormBuilder form)
    {
        form.Section("",
            Add("met", "People met", save.UG_PeopleMet, value => save.UG_PeopleMet = value),
            Add("given", "Gifts given", save.UG_GiftsGiven, value => save.UG_GiftsGiven = value),
            Add("received", "Gifts received", save.UG_GiftsReceived, value => save.UG_GiftsReceived = value),
            Add("spheres", "Spheres dug up", save.UG_Spheres, value => save.UG_Spheres = value),
            Add("fossils", "Fossils dug up", save.UG_Fossils, value => save.UG_Fossils = value),
            Add("trapped", "Players caught in your traps", save.UG_TrapPlayers, value => save.UG_TrapPlayers = value),
            Add("traps", "Traps you walked into", save.UG_TrapSelf, value => save.UG_TrapSelf = value),
            Add("helped", "Others helped", save.UG_HelpedOthers, value => save.UG_HelpedOthers = value),
            Add("moved", "Times your base moved", save.UG_MyBaseMoved, value => save.UG_MyBaseMoved = value));
        form.Section("Flags",
            Add("taken", "Flags taken", save.UG_FlagsTaken, value => save.UG_FlagsTaken = value),
            Add("lost", "Your flag was taken", save.UG_FlagsFromMe, value => save.UG_FlagsFromMe = value),
            Add("recovered", "Your flag was recovered", save.UG_FlagsRecovered, value => save.UG_FlagsRecovered = value),
            Add("captured", "Flags registered at the PC", save.UG_FlagsCaptured, value => save.UG_FlagsCaptured = value));

        FormField Add(string id, string label, uint value, Action<uint> set) => form.Int(id, label, value, 0, SAV4Sinnoh.UG_MAX, changed => set((uint)changed));
    }

    private delegate Span<byte> Pouch();

    private static void AddPouch(FormBuilder form, IReadOnlyList<ComboItem> items, Pouch getPouch) =>
        form.AddList(form.Section(), "item", [.. getPouch().ToArray().Where(item => item != 0).Select(item => (int)item)], Size, 0, items, chosen =>
        {
            var pouch = getPouch();
            pouch.Clear();
            for (var i = 0; i < chosen.Length; i++)
                pouch[i] = (byte)chosen[i];
        });

    /// <summary>The first half of the pouch has the kinds and the second half the sizes.</summary>
    private void AddSpheres(FormBuilder form)
    {
        var pouch = save.GetUGI_Spheres().ToArray();
        List<(byte Kind, byte Size)> spheres = [.. Enumerable.Range(0, Size).Select(i => (pouch[i], pouch[Size + i])).Where(sphere => sphere.Item1 != 0)];
        var table = form.Table("", "Sphere", "Size");
        for (var i = 0; i < spheres.Count; i++)
        {
            var index = i;
            table.Rows.Add(new FormRow($"{i + 1}",
            [
                form.Choice($"kind{i}", $"Sphere {i + 1}", spheres[i].Kind, Spheres, kind => Set(index, (byte)kind, spheres[index].Size)),
                form.Int($"size{i}", $"Size of sphere {i + 1}", spheres[i].Size, 1, 99, size => Set(index, spheres[index].Kind, (byte)size)),
            ]));
        }
        if (spheres.Count < Size)
        {
            form.Section("", form.Choice("add", "Add", 0, Spheres, kind =>
            {
                spheres.Add(default);
                Set(spheres.Count - 1, (byte)kind, 1);
            }));
        }

        void Set(int index, byte kind, byte size)
        {
            spheres[index] = (kind, size);
            spheres.RemoveAll(sphere => sphere.Kind == 0);
            var pouch = save.GetUGI_Spheres();
            pouch.Clear();
            for (var i = 0; i < spheres.Count; i++)
                (pouch[i], pouch[Size + i]) = spheres[i];
        }
    }
}
