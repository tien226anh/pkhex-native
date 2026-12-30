using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Pokédex of generation 5, from SAV_Pokedex5.cs.</summary>
internal sealed class Pokedex5Form(SAV5 save) : DexForm
{
    /// <summary>What can be seen of a species, by the region of the save that has it.</summary>
    private static readonly string[] Kinds = ["Male", "Female", "Shiny male", "Shiny female"];
    private static readonly string[] KindsWithoutGender = ["Normal", "", "Shiny", ""];

    /// <summary>By the bit that the save has for each.</summary>
    private static readonly string[] Languages = ["Japanese", "English", "French", "Italian", "German", "Spanish", "Korean"];

    /// <summary>The save has no languages for the new species of generation 5.</summary>
    private const int LastWithLanguages = 493;

    private Zukan5 Dex => save.Zukan;

    protected override IEnumerable<ushort> All => Enumerable.Range(1, save.MaxSpeciesID).Select(species => (ushort)species);

    protected override bool GetSeen(ushort species) => Dex.GetSeen(species);
    protected override bool GetCaught(ushort species) => Dex.GetCaught(species);

    protected override void SetSeen(ushort species, bool on)
    {
        if (on)
        {
            if (!Dex.GetSeen(species))
                Dex.CompleteSeen(species, shinyToo: false, save.Personal[species]);
            return;
        }
        Dex.ClearSeen(species);
        Dex.ClearDisplayed(species);
        Dex.SetCaught(species, false);
        Dex.SetAllLanguage(species, false);
        var (first, count) = Dex.GetFormIndex(species);
        for (var i = 0; i < count; i++)
        {
            for (var region = 0; region < 4; region++)
                Dex.SetFormFlag(first + i, region, false);
        }
    }

    protected override void SetCaught(ushort species, bool on)
    {
        Dex.SetCaught(species, on);
        if (!on)
        {
            Dex.SetAllLanguage(species, false);
            return;
        }
        SetSeen(species, true);
        if (species <= LastWithLanguages && !Enumerable.Range(0, Languages.Length).Any(language => Dex.GetLanguageFlag(species, language)))
            Dex.SetLanguageFlag(species, GetLanguage(save.Language), true);
    }

    /// <summary>PKHeX leaves Korean out when it looks up the bit.</summary>
    private static int GetLanguage(int language) => language switch
    {
        >= (int)LanguageID.Japanese and <= (int)LanguageID.German => language - 1,
        (int)LanguageID.Spanish or (int)LanguageID.Korean => language - 2,
        _ => 1,
    };

    protected override void Complete(ushort species)
    {
        Dex.CompleteSeen(species, shinyToo: false, save.Personal[species]);
        Dex.SetCaught(species);
        Dex.SetAllLanguage(species);
    }

    protected override void AddGeneral(FormBuilder form)
    {
        form.Section("Pokédex",
            form.Bool("national", "National Pokédex received", Dex.IsNationalDexUnlocked, on => Dex.IsNationalDexUnlocked = Dex.IsNationalDexMode = on),
            form.Bool("nationalShown", "Shows the National Pokédex", Dex.IsNationalDexMode, on => Dex.IsNationalDexMode = on),
            form.Choice("shown", "Shown first", Dex.InitialSpecies, "species", species => Dex.InitialSpecies = (ushort)species),
            form.Hex("spinda", "Spots of Spinda", Dex.Spinda, 8, pid => Dex.Spinda = (uint)pid, "The PID of the first Spinda that was seen"))
            .Actions.Add(form.Action("shiny", "Shiny ones seen", () =>
            {
                foreach (var species in All.Where(GetSeen))
                    Dex.CompleteSeen(species, shinyToo: true, save.Personal[species]);
            }, "Mark every Pokémon that was seen as also seen shiny?"));
    }

    protected override void AddDetails(FormBuilder form, ushort species)
    {
        var info = save.Personal[species];
        var names = info.Genderless ? KindsWithoutGender : Kinds;
        List<int> kinds = [.. Enumerable.Range(0, Kinds.Length).Where(kind => (kind & 1) == 0 ? !info.OnlyFemale : !info.OnlyMale && !info.Genderless)];
        var seen = form.Section("Seen as").Fields;
        foreach (var kind in kinds)
        {
            seen.Add(form.Bool($"seen{kind}", names[kind], Dex.GetSeen(species, kind), on =>
            {
                Dex.SetSeen(species, kind, on);
                if (!on && Dex.GetDisplayed(species, kind))
                    ShowKind(kinds.FirstOrDefault(other => Dex.GetSeen(species, other), -1));
                else if (on && !Dex.GetDisplayedAny(species))
                    ShowKind(kind);
            }));
        }
        var shown = kinds.FirstOrDefault(kind => Dex.GetDisplayed(species, kind), -1);
        seen.Add(form.Choice("shownKind", "Shown", shown, [new("None", -1), .. kinds.Select(kind => new ComboItem(names[kind], kind))], ShowKind));

        if (Dex.GetFormIndex(species).Count > 0)
            AddForms(form, species);
        if (species <= LastWithLanguages)
        {
            form.Section("Languages", [.. Languages.Select((language, index) =>
                form.Bool($"language{index}", language, Dex.GetLanguageFlag(species, index), on => Dex.SetLanguageFlag(species, index, on)))]);
        }

        // The Pokédex shows one of the kinds that were seen.
        void ShowKind(int kind)
        {
            Dex.ClearDisplayed(species);
            if (kind < 0)
                return;
            Dex.SetDisplayed(species, kind);
            Dex.SetSeen(species, kind);
        }
    }

    private void AddForms(FormBuilder form, ushort species)
    {
        var (first, count) = Dex.GetFormIndex(species);
        var names = FormNames.GetItems(species, save.Context).Take(count).Select(item => item.Text).ToList();

        // The number of a choice has the form and whether it is shiny.
        List<ComboItem> choices = [new("None", -1)];
        var shown = -1;
        var table = form.Table("Forms seen", "Normal", "Shiny");
        for (var i = 0; i < names.Count; i++)
        {
            var index = first + i;
            table.Rows.Add(new FormRow(names[i], [AddSeen(0), AddSeen(1)]));

            FormField AddSeen(int shiny)
            {
                var (label, number) = (shiny == 0 ? names[i] : $"Shiny {names[i]}", (index * 2) + shiny);
                choices.Add(new ComboItem(label, number));
                if (Dex.GetFormFlag(index, 2 + shiny))
                    shown = number;
                return form.Bool($"form{i}.{shiny}", label, Dex.GetFormFlag(index, shiny), on =>
                {
                    Dex.SetFormFlag(index, shiny, on);
                    if (!on && shown == number)
                        ShowForm(-1);
                    else if (on && shown < 0)
                        ShowForm(number);
                });
            }
        }
        form.Section("", form.Choice("shownForm", "Form shown", shown, choices, ShowForm));

        void ShowForm(int number)
        {
            for (var i = 0; i < count; i++)
            {
                Dex.SetFormFlag(first + i, 2, false);
                Dex.SetFormFlag(first + i, 3, false);
            }
            if (number < 0)
                return;
            Dex.SetFormFlag(number / 2, 2 + (number % 2), true);
            Dex.SetFormFlag(number / 2, number % 2, true);
        }
    }
}
