using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The clothes that Battle Revolution has for each kind of trainer, from SAV_Gear.cs.</summary>
internal sealed class RevolutionGearForm(SAV4BR save) : SaveForm
{
    private const string OutfitPage = "outfits";

    /// <summary>The first tab has the id that every editor needs.</summary>
    public override IReadOnlyList<PageInfo> Pages { get; } =
    [
        .. Enumerable.Range(1, RevolutionNames.PlayerModels).Select(model => new PageInfo(model == 1 ? Main : $"model:{model}", RevolutionNames.Models[model])),
        new(OutfitPage, "Outfits"),
    ];

    public override void Add(FormBuilder form, string page)
    {
        if (page == OutfitPage)
        {
            AddOutfits(form);
            return;
        }
        var model = page == Main ? (int)ModelBR.YoungBoy : page.StartsWith("model:") ? GetNumber(page, RevolutionNames.PlayerModels + 1) : throw NoPage();
        if (model == 0)
            throw NoPage();
        AddGear(form, (ModelBR)model);
    }

    private void AddGear(FormBuilder form, ModelBR model)
    {
        var gear = save.GearUnlock;
        var names = RevolutionNames.Gear;
        var actions = form.Section().Actions;
        actions.Add(form.Action("all", "All gear for everyone", gear.UnlockAll));
        actions.Add(form.Action("clear", "Clear for everyone", gear.Clear, "Take away all gear except what every trainer starts with?"));
        for (var category = GearCategory.Head; category <= GearCategory.Badges; category++)
        {
            var (first, count) = GearUnlock.GetOffsetCount(model, category);
            var isShared = category == GearCategory.Badges && model == ModelBR.YoungBoy;
            form.Section(RevolutionNames.Categories[(int)category] + (isShared ? " for everyone" : ""),
                [.. Enumerable.Range(first, count).Select(i => form.Bool($"gear{i}", names[i], gear.Get(i), on => gear.Set(i, on)))]);
        }
    }

    private void AddOutfits(FormBuilder form) => form.Section("Outfits in other colours",
        form.Bool("groudon", "Groudon", save.GearShinyGroudonOutfit, on => save.GearShinyGroudonOutfit = on),
        form.Bool("lucario", "Lucario", save.GearShinyLucarioOutfit, on => save.GearShinyLucarioOutfit = on),
        form.Bool("electivire", "Electivire", save.GearShinyElectivireOutfit, on => save.GearShinyElectivireOutfit = on),
        form.Bool("kyogre", "Kyogre", save.GearShinyKyogreOutfit, on => save.GearShinyKyogreOutfit = on),
        form.Bool("roserade", "Roserade", save.GearShinyRoseradeOutfit, on => save.GearShinyRoseradeOutfit = on),
        form.Bool("pachirisu", "Pachirisu", save.GearShinyPachirisuOutfit, on => save.GearShinyPachirisuOutfit = on));
}
