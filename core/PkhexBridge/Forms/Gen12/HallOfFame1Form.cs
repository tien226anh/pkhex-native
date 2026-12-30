using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The teams that beat the Pokémon League in generation 1, from SAV_HallOfFame1.cs.</summary>
internal sealed class HallOfFame1Form(SAV1 save) : SaveForm
{
    private readonly HallOfFameReader1 _fame = save.HallOfFame;

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddTeams(form);
        else if (page.StartsWith("team:"))
            AddTeam(form, GetNumber(page, HallOfFameReader1.TeamCount));
        else
            throw NoPage();
    }

    private void AddTeams(FormBuilder form)
    {
        var main = form.Section("", form.Int("count", "Victories", save.HallOfFameCount, 0, byte.MaxValue, count => save.HallOfFameCount = (byte)count));
        main.Actions.Add(form.Action("addParty", "Add the current party", () =>
        {
            // The game keeps counting when the list is full. PKHeX would set the number back to 50.
            var count = Math.Min(save.HallOfFameCount + 1, byte.MaxValue);
            _fame.RegisterParty(save, save.HallOfFameCount);
            save.HallOfFameCount = (byte)count;
            form.Message = "The party is in the Hall of Fame.";
        }));
        main.Actions.Add(form.Action("clear", "Delete all teams", () =>
        {
            _fame.Clear();
            save.HallOfFameCount = 0;
        }, "Delete all teams from the Hall of Fame?"));

        var teams = form.Section("Teams");
        for (var team = 0; team < HallOfFameReader1.TeamCount; team++)
        {
            var species = GetSpecies(team);
            teams.Fields.Add(FormBuilder.Link($"team:{team}", $"Team {team + 1}", HallOfFame.Describe(species), species.Count > 0 ? SpriteName.Get(species[0]) : null));
        }
    }

    private List<ushort> GetSpecies(int team) =>
        [.. Enumerable.Range(0, HallOfFameReader1.SlotsPerTeam).Select(slot => _fame.GetEntity(team, slot).Species).Where(species => species != 0)];

    private void AddTeam(FormBuilder form, int team)
    {
        (form.Title, form.Parent) = ($"Team {team + 1}", Main);
        for (var i = 0; i < HallOfFameReader1.SlotsPerTeam; i++)
        {
            var slot = i;
            var pk = _fame.GetEntity(team, slot);
            var section = form.Section($"Pokémon {slot + 1}", form.Choice($"species{slot}", "Species", pk.Species, "species", species => SetSpecies(team, slot, (ushort)species)));
            if (pk.Species == 0)
                continue;
            section.Fields.Add(form.Int($"level{slot}", "Level", pk.Level, 1, Experience.MaxLevel, level => SetLevel(team, slot, (byte)level)));
            section.Fields.Add(form.Text($"nickname{slot}", "Nickname", pk.Nickname, save.Japanese ? 5 : 10, name => SetNickname(team, slot, name)));
        }
        form.Section().Actions.Add(form.Action("delete", "Delete this team", () => Delete(team), "Delete this team? The teams after it move up."));
    }

    private void SetLevel(int team, int slot, byte level)
    {
        var pk = _fame.GetEntity(team, slot);
        pk.Level = level;
    }

    private void SetNickname(int team, int slot, string name)
    {
        var pk = _fame.GetEntity(team, slot);
        if (pk.Nickname != name) // setting it again would clear what is behind the text
            pk.Nickname = name;
    }

    private void SetSpecies(int team, int slot, ushort species)
    {
        var pk = _fame.GetEntity(team, slot);
        if (species == 0)
        {
            pk.Clear();
            return;
        }
        var rename = pk.Species == 0 || pk.Nickname == HallOfFame.GetDefaultName(save, pk.Species);
        if (pk.Species == 0)
            pk.Level = 1;
        pk.Species = species;
        if (rename)
            pk.Nickname = HallOfFame.GetDefaultName(save, species);
    }

    private void Delete(int team)
    {
        _fame.Delete(team);
        // The game shows as many teams as it counted.
        var shown = Math.Min((int)save.HallOfFameCount, HallOfFameReader1.TeamCount);
        if (team < shown)
            save.HallOfFameCount = (byte)(shown - 1);
    }
}

/// <summary>What the Hall of Fame editors have in common.</summary>
internal static class HallOfFame
{
    public static string Describe(IReadOnlyCollection<ushort> species) =>
        species.Count == 0 ? "Empty" : string.Join(", ", species.Select(id => GameInfo.Strings.specieslist[id]));

    /// <summary>What the games call a Pokémon without a nickname.</summary>
    public static string GetDefaultName(SaveFile save, ushort species) =>
        SpeciesName.GetSpeciesNameGeneration(species, save.Language > 0 ? save.Language : (int)LanguageID.English, save.Generation);
}
