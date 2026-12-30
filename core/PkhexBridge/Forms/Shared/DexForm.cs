using PKHeX.Core;

namespace PkhexBridge;

/// <summary>A Pokédex that knows more about each species than whether it was seen and caught.</summary>
internal abstract class DexForm : SaveForm
{
    /// <summary>The species that the Pokédex has, in the order to show them.</summary>
    protected abstract IEnumerable<ushort> All { get; }

    protected abstract bool GetSeen(ushort species);
    protected abstract bool GetCaught(ushort species);

    /// <summary>Also sets or clears everything that comes with being seen.</summary>
    protected abstract void SetSeen(ushort species, bool on);

    /// <summary>A caught species was also seen.</summary>
    protected abstract void SetCaught(ushort species, bool on);

    /// <summary>Everything a species can have: forms, languages and so on.</summary>
    protected abstract void Complete(ushort species);

    /// <summary>Adds what belongs to the whole Pokédex.</summary>
    protected virtual void AddGeneral(FormBuilder form)
    {
    }

    /// <summary>Adds what the page of a species has besides being seen and caught.</summary>
    protected abstract void AddDetails(FormBuilder form, ushort species);

    protected virtual string GetNumberText(ushort species) => species.ToString("000");

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddAll(form);
        else if (page.StartsWith("species:"))
            AddSpecies(form, (ushort)GetNumber(page, All.Max() + 1));
        else
            throw NoPage();
    }

    private void AddAll(FormBuilder form)
    {
        var all = form.Section("",
            FormBuilder.Info("seen", "Seen", All.Count(GetSeen).ToString()),
            FormBuilder.Info("caught", "Caught", All.Count(GetCaught).ToString())).Actions;
        all.Add(form.Action("complete", "Complete all", () => ForAll(Complete), "Mark every Pokémon as caught, with all its forms and languages?"));
        all.Add(form.Action("seenAll", "All seen", () => ForAll(species => SetSeen(species, true))));
        all.Add(form.Action("caughtAll", "All caught", () => ForAll(species => SetCaught(species, true))));
        all.Add(form.Action("caughtNone", "None caught", () => ForAll(species => SetCaught(species, false)), "Mark every Pokémon as not caught?"));
        all.Add(form.Action("seenNone", "None seen", () => ForAll(species => SetSeen(species, false)), "Clear the whole Pokédex?"));
        AddGeneral(form);

        var names = GameInfo.Strings.specieslist;
        var table = form.Table("Pokémon", "Seen", "Caught", "More");
        foreach (var species in form.Find(All, species => $"{GetNumberText(species)} {names[species]}"))
        {
            table.Rows.Add(new FormRow($"{GetNumberText(species)} {names[species]}",
            [
                form.Bool($"seen{species}", $"{names[species]} seen", GetSeen(species), on => SetSeen(species, on)),
                form.Bool($"caught{species}", $"{names[species]} caught", GetCaught(species), on => SetCaught(species, on)),
                FormBuilder.Link($"species:{species}", $"More about {names[species]}"),
            ], $"pokemon/{species}"));
        }

        void ForAll(Action<ushort> change)
        {
            foreach (var species in All)
                change(species);
        }
    }

    private void AddSpecies(FormBuilder form, ushort species)
    {
        if (!All.Contains(species))
            throw NoPage();
        (form.Title, form.Parent) = ($"{GetNumberText(species)} {GameInfo.Strings.specieslist[species]}", Main);
        form.Section("",
            form.Bool("seen", "Seen", GetSeen(species), on => SetSeen(species, on)),
            form.Bool("caught", "Caught", GetCaught(species), on => SetCaught(species, on)))
            .Actions.Add(form.Action("complete", "Complete", () => Complete(species)));
        AddDetails(form, species);
    }

    protected static IReadOnlyList<ComboItem> Named(IReadOnlyList<string> names, int none = -1) =>
        [new ComboItem("None", none), .. names.Select((name, index) => new ComboItem(name.Length == 0 ? "Normal" : name, index))];
}
