using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Secret Bases of the player and of others in Ruby, Sapphire and Emerald, from SAV_SecretBase3.cs.</summary>
internal sealed class SecretBase3Form(ISaveBlock3LargeHoenn large) : SaveForm
{
    private const int TeamSize = 6;

    /// <summary>These read and write the save directly.</summary>
    private readonly List<SecretBase3> _bases = large.SecretBases.Bases;

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
        {
            if (_bases.Count == 0)
                form.Lines("", ["This save has no Secret Bases."]);
            else
                form.Section("", [.. _bases.Select((secret, index) => FormBuilder.Link($"base:{index}", $"Secret Base {index + 1}", secret.OriginalTrainerName))]);
        }
        else if (page.StartsWith("base:"))
        {
            AddBase(form, GetNumber(page, _bases.Count));
        }
        else if (page.StartsWith("member:"))
        {
            AddMember(form, GetNumber(page, _bases.Count * TeamSize));
        }
        else
        {
            throw NoPage();
        }
    }

    private void AddBase(FormBuilder form, int index)
    {
        var secret = _bases[index];
        (form.Title, form.Parent) = ($"Secret Base {index + 1}", Main);
        form.Section("Trainer",
            form.Text("name", "Name", secret.OriginalTrainerName, 7, name =>
            {
                if (name.Length == 0)
                    throw Invalid("The name cannot be empty, because that means there is no Secret Base.");
                if (name != secret.OriginalTrainerName) // setting it again would clear what is behind the text
                    secret.OriginalTrainerName = name;
            }),
            form.Choice("gender", "Gender", secret.OriginalTrainerGender, FormBuilder.Items("Male", "Female"), gender => secret.OriginalTrainerGender = (byte)gender),
            form.Int("tid", "Trainer ID", secret.TID16, 0, ushort.MaxValue, id => secret.TID16 = (ushort)id),
            form.Int("sid", "Secret ID", secret.SID16, 0, ushort.MaxValue, id => secret.SID16 = (ushort)id),
            FormBuilder.Info("class", "Trainer class (from the ID)", secret.OriginalTrainerClassName),
            form.Int("entered", "Times entered", secret.TimesEntered, 0, byte.MaxValue, times => secret.TimesEntered = (byte)times),
            form.Bool("battled", "Battled today", secret.BattledToday, on => secret.BattledToday = on),
            form.Bool("registered", "Registered", secret.RegistryStatus == 1, on => secret.RegistryStatus = on ? 1 : 0));
        form.Section("Team", [.. secret.Team.Team.Select((pk, slot) => FormBuilder.Link($"member:{(index * TeamSize) + slot}", $"Pokémon {slot + 1}",
            pk.Species == 0 ? "Empty" : $"{GameInfo.Strings.specieslist[pk.Species]}, level {pk.Level}", pk.Species == 0 ? null : SpriteName.Get(pk.Species, pk.Form)))]);
    }

    private void AddMember(FormBuilder form, int number)
    {
        var (index, slot) = Math.DivRem(number, TeamSize);
        var secret = _bases[index];
        var pk = secret.Team.Team[slot];
        (form.Title, form.Parent) = ($"Pokémon {slot + 1}", $"base:{index}");
        var fields = form.Section("", form.Choice("species", "Species", pk.Species, "species", species => Change(member =>
        {
            member.Species = (ushort)species;
            if (species == 0)
                (member.PID, member.HeldItem, member.Level, member.EVAll, member.Move1, member.Move2, member.Move3, member.Move4) = (0, 0, 0, 0, 0, 0, 0, 0);
            else
                member.Level = Math.Max(member.Level, LowestLevel);
        }))).Fields;
        if (pk.Species == 0)
            return;
        fields.AddRange(
        [
            form.Int("level", "Level", pk.Level, LowestLevel, Experience.MaxLevel, level => Change(member => member.Level = (byte)level)),
            form.Hex("pid", "PID", pk.PID, 8, pid => Change(member => member.PID = (uint)pid),
                pk.Species == (int)Species.Unown ? $"Form {(char)(pk.Form switch { 26 => '!', 27 => '?', _ => 'A' + pk.Form })}" : null),
            form.Choice("item", "Held item", pk.HeldItem, "items", item => Change(member => member.HeldItem = (ushort)item)),
            form.Int("evs", "EVs of every stat", pk.EVAll, 0, 85, evs => Change(member => member.EVAll = (byte)evs)),
            form.Choice("move1", "Move 1", pk.Move1, "moves", move => Change(member => member.Move1 = (ushort)move)),
            form.Choice("move2", "Move 2", pk.Move2, "moves", move => Change(member => member.Move2 = (ushort)move)),
            form.Choice("move3", "Move 3", pk.Move3, "moves", move => Change(member => member.Move3 = (ushort)move)),
            form.Choice("move4", "Move 4", pk.Move4, "moves", move => Change(member => member.Move4 = (ushort)move)),
        ]);

        void Change(Action<SecretBase3PKM> change)
        {
            var team = secret.Team; // a copy
            change(team.Team[slot]);
            secret.Team = team;
        }
    }

    private const byte LowestLevel = 2;
}
