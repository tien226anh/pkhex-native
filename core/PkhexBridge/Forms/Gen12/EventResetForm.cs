using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Pokémon that generation 1 shows on the map only once, from SAV_EventReset1.cs.</summary>
internal sealed class EventResetForm(SAV1 save) : SaveForm
{
    private readonly G1OverworldSpawner _spawner = new(save);

    public override void Finish() => _spawner.Save();

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        form.Lines("Special encounters", ["These Pokémon are there only once. Switch one off to bring it back."]);
        var section = form.Section("Already gone");
        foreach (var (label, pair) in _spawner.GetFlagPairs().Select(pair => (GetLabel(pair), pair)).OrderBy(entry => entry.Item1, StringComparer.CurrentCulture))
            section.Fields.Add(form.Bool(pair.Name, label, pair.IsHidden, pair.SetState));
    }

    /// <summary>The names in PKHeX are like "FlagVoltorb_3".</summary>
    private static string GetLabel(FlagPairG1Detail pair)
    {
        var parts = pair.Name[G1OverworldSpawner.FlagPropertyPrefix.Length..].Split('_');
        SpeciesName.TryGetSpecies(parts[0], (int)LanguageID.English, out var species);
        return string.Join(' ', [GameInfo.Strings.specieslist[species], .. parts[1..]]);
    }
}
