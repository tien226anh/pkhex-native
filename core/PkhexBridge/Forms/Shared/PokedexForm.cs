using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Pokédex of generations 1 to 3, from SAV_SimplePokedex.cs. Later games have editors of their own.</summary>
internal sealed class PokedexForm(SaveFile save) : SaveForm
{
    private IEnumerable<ushort> All => Enumerable.Range(1, save.MaxSpeciesID).Select(species => (ushort)species);

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var all = form.Section("",
            FormBuilder.Info("seen", "Seen", All.Count(save.GetSeen).ToString()),
            FormBuilder.Info("caught", "Caught", All.Count(save.GetCaught).ToString())).Actions;
        all.Add(form.Action("seenAll", "All seen", () => SetAll(save.SetSeen, true)));
        all.Add(form.Action("caughtAll", "All caught", () => SetAll(save.SetCaught, true)));
        all.Add(form.Action("seenNone", "None seen", () => SetAll(save.SetSeen, false)));
        all.Add(form.Action("caughtNone", "None caught", () => SetAll(save.SetCaught, false)));

        var names = GameInfo.Strings.specieslist;
        var table = form.Table("", "Seen", "Caught");
        foreach (var species in form.Find(All, species => $"{species:000} {names[species]}"))
        {
            table.Rows.Add(new FormRow($"{species:000} {names[species]}",
            [
                form.Bool($"seen{species}", $"{names[species]} seen", save.GetSeen(species), on => save.SetSeen(species, on)),
                form.Bool($"caught{species}", $"{names[species]} caught", save.GetCaught(species), on => save.SetCaught(species, on)),
            ], $"pokemon/{species}"));
        }
    }

    private void SetAll(Action<ushort, bool> set, bool on)
    {
        foreach (var species in All)
            set(species, on);
    }

    public override void Finish()
    {
        if (save is not SAV3 gba)
            return;
        if (gba is SAV3FRLG { IsVirtualConsole: true })
        {
            // Some species never came to this version.
            foreach (var species in All.Where(species => species > 150 && Legal.IsForeignFRLG(species)))
                save.SetCaught(species, false);
        }
        gba.MirrorSeenFlags();
    }
}
