using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The teams that beat the Pokémon League in generation 3, from SAV_HallOfFame3.cs.</summary>
internal sealed class HallOfFame3Form(SAV3 save) : SaveForm
{
    private readonly HallFame3Entry[] _teams = HallFame3Entry.GetEntries(save);

    public override void Finish() => HallFame3Entry.SetEntries(save, _teams);

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddTeams(form);
        else if (page.StartsWith("team:"))
            AddTeam(form, GetNumber(page, _teams.Length));
        else
            throw NoPage();
    }

    private void AddTeams(FormBuilder form)
    {
        var teams = form.Section("Teams");
        for (var i = 0; i < _teams.Length; i++)
        {
            var shown = _teams[i].Team.Where(pk => pk.Species != 0).ToList();
            teams.Fields.Add(FormBuilder.Link($"team:{i}", $"Team {i + 1}", HallOfFame.Describe([.. shown.Select(pk => pk.Species)]),
                shown.Count > 0 ? SpriteName.Get(shown[0].Species, shown[0].DisplayForm(save.Version), shown[0].IsShiny) : null));
        }
        form.Section("All teams").Actions.Add(form.Action("partyEverywhere", "Replace all with the party", () =>
        {
            foreach (var team in _teams)
                CopyParty(team);
        }, "Replace all 50 teams with the current party?"));
    }

    private void AddTeam(FormBuilder form, int index)
    {
        (form.Title, form.Parent) = ($"Team {index + 1}", Main);
        var team = _teams[index];
        form.Section().Actions.Add(form.Action("party", "Replace with the party", () => CopyParty(team)));
        for (var i = 0; i < team.Team.Length; i++)
        {
            var pk = team.GetMember(i);
            var section = form.Section($"Pokémon {i + 1}", form.Choice($"species{i}", "Species", pk.Species, "species", species => SetSpecies(pk, (ushort)species)));
            if (pk.Species == 0)
                continue;
            section.Fields.AddRange(
            [
                form.Text($"nickname{i}", "Nickname", pk.Nickname, save.Japanese ? 5 : 10, name =>
                {
                    if (pk.Nickname != name) // setting it again would clear what is behind the text
                        pk.Nickname = name;
                }),
                form.Int($"level{i}", "Level", pk.Level, 1, Experience.MaxLevel, level => pk.Level = (int)level),
                form.Hex($"pid{i}", "PID", pk.PID, 8, pid => pk.PID = (uint)pid, pk.IsShiny ? "Shiny" : null),
                form.Int($"tid{i}", "Trainer ID", pk.TID16, 0, ushort.MaxValue, id => pk.TID16 = (ushort)id),
                form.Int($"sid{i}", "Secret ID", pk.SID16, 0, ushort.MaxValue, id => pk.SID16 = (ushort)id),
            ]);
        }
    }

    private static void Clear(HallFame3PKM pk)
    {
        pk.Data.Clear();
        pk.Nickname = "";
    }

    private void SetSpecies(HallFame3PKM pk, ushort species)
    {
        if (species == 0)
        {
            Clear(pk);
            return;
        }
        var rename = pk.Species == 0 || pk.Nickname == HallOfFame.GetDefaultName(save, pk.Species);
        if (pk.Species == 0)
            (pk.Level, pk.ID32) = (1, save.ID32);
        pk.Species = species;
        if (rename)
            pk.Nickname = HallOfFame.GetDefaultName(save, species);
    }

    private void CopyParty(HallFame3Entry team)
    {
        for (var i = 0; i < team.Team.Length; i++)
        {
            if (i < save.PartyCount)
                team.GetMember(i).CopyFrom(save.GetPartySlotAtIndex(i));
            else
                Clear(team.GetMember(i));
        }
    }
}
