using PKHeX.Core;
using static PKHeX.Core.Zukan4;

namespace PkhexBridge;

/// <summary>The Pokédex of generation 4, from SAV_Pokedex4.cs.</summary>
internal sealed class Pokedex4Form(SAV4 save) : DexForm
{
    /// <summary>By the bit that the save has for each.</summary>
    private static readonly string[] Languages = ["Japanese", "English", "French", "German", "Italian", "Spanish"];

    private static readonly IReadOnlyList<ComboItem> Genders =
    [
        new("Male", 0b00), new("Female", 0b11), new("Male first, then female", 0b10), new("Female first, then male", 0b01),
    ];

    private Zukan4 Dex => save.Dex;

    protected override IEnumerable<ushort> All => Enumerable.Range(1, save.MaxSpeciesID).Select(species => (ushort)species);

    protected override bool GetSeen(ushort species) => Dex.GetSeen(species);
    protected override bool GetCaught(ushort species) => Dex.GetCaught(species);

    protected override void SetSeen(ushort species, bool on)
    {
        if (!on)
        {
            Dex.ClearSeen(species);
            SetForms(species, []);
        }
        else if (!Dex.GetSeen(species))
        {
            Dex.ModifyAll(species, SetDexArgs.SeenAll | SetDexArgs.SetAllForms);
        }
    }

    protected override void SetCaught(ushort species, bool on)
    {
        if (on)
            SetSeen(species, true);
        Dex.SetCaught(species, on);
    }

    protected override void Complete(ushort species) => Dex.ModifyAll(species, SetDexArgs.Complete);

    protected override void AddGeneral(FormBuilder form)
    {
        string[] modes = ["Not received", "Simple", "Shows forms", "National", "National with languages"];
        var items = FormBuilder.Items(save is SAV4HGSS ? modes.Where((_, i) => i != 2) : modes);
        form.Section("Pokédex", form.Choice("mode", "Version", GetMode(), items, SetMode));
    }

    // PKHeX does not find these in HeartGold and SoulSilver, because it looks for the version that means both.
    private int GetMode() => save switch
    {
        not SAV4HGSS => save.DexUpgraded,
        _ when save.General[0x15ED] != 0 => 3,
        _ when save.General[0x15EF] != 0 => 2,
        _ when save.General[0x15EE] != 0 && (save.General[0x10D1] & 8) != 0 => 1,
        _ => 0,
    };

    private void SetMode(int mode)
    {
        if (save is not SAV4HGSS)
        {
            save.DexUpgraded = mode;
            return;
        }
        save.General[0x15ED] = (byte)(mode >= 3 ? 1 : 0);
        save.General[0x15EF] = (byte)(mode >= 2 ? 1 : 0);
        save.General[0x15EE] = (byte)(mode >= 1 ? 1 : 0);
        save.General[0x10D1] = (byte)((save.General[0x10D1] & ~8) | (mode >= 1 ? 8 : 0));
    }

    protected override void AddDetails(FormBuilder form, ushort species)
    {
        if (!Dex.GetSeen(species))
            return;
        if (save.Personal[species].IsDualGender)
        {
            var genders = Dex.GetSeenGenderFirst(species) | (Dex.GetSeenGenderSecond(species) << 1);
            form.Section("Seen", form.Choice("genders", "Genders", genders, Genders, chosen =>
            {
                Dex.SetSeenGenderFirst(species, chosen & 1);
                Dex.SetSeenGenderSecond(species, chosen >> 1);
            }));
        }

        if (Dex.GetForms(species).Length != 0)
        {
            var names = GetFormNames4Dex(species);
            form.AddList(form.Section("Forms seen, the first one first"), "form", GetForms(species), names.Length, -1, Named(names), chosen =>
            {
                if (chosen.Length == 0)
                    throw Invalid("A Pokémon that was seen has at least one form.");
                SetForms(species, chosen);
            }, isUnique: true);
        }

        if (Dex.HasLanguage(species))
        {
            form.Section("Languages", [.. Languages.Select((language, index) =>
                form.Bool($"language{index}", language, Dex.GetLanguageBitIndex(species, index), on => Dex.SetLanguageBitIndex(species, index, on)))]);
        }
    }

    /// <summary>Two forms take one bit each. The game puts the same form in both if it is the only one.</summary>
    private static bool HasOneBitForms(ushort species) => species is (int)Species.Shellos or (int)Species.Gastrodon or (int)Species.Shaymin or (int)Species.Giratina;

    private int[] GetForms(ushort species)
    {
        var forms = Dex.GetForms(species);
        if (HasOneBitForms(species) && forms[0] == FORM_NONE)
            return [1]; // PKHeX takes the second form alone for no form
        var count = GetFormNames4Dex(species).Length;
        return [.. forms.Where(form => form < count).Distinct().Select(form => (int)form)];
    }

    private void SetForms(ushort species, IReadOnlyList<int> forms)
    {
        var size = Dex.GetForms(species).Length;
        if (size == 0)
            return;
        // Places without a form must say so: left out, they would mean the first form.
        var places = new byte[size];
        Array.Fill(places, HasOneBitForms(species) && forms.Count > 0 ? (byte)forms[0] : FORM_NONE);
        for (var i = 0; i < forms.Count; i++)
            places[i] = (byte)forms[i];
        Dex.SetForms(species, places);
    }
}
