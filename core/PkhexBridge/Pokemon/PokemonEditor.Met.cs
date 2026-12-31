using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    /// <summary>Decides which places there are to choose from.</summary>
    private GameVersion LocationVersion => GetLocationVersion(_pk);

    /// <inheritdoc cref="LocationVersion"/>
    internal static GameVersion GetLocationVersion(PKM pk)
    {
        if (pk.Format == 2)
            return GameVersion.C;
        if (GameUtil.GetMetLocationVersionGroup(pk.Version) is not GameVersion.Invalid && pk.Version is not GameVersion.Any)
            return pk.Version;
        return pk.Context.GetSingleGameVersion();
    }

    private void AddMet(FormBuilder form)
    {
        var section = form.Section();
        var fields = section.Fields;
        if (Format >= 3)
        {
            fields.Add(form.Choice("version", "Game", (int)_pk.Version, "games", SetVersion));
            if (_pk is IBattleVersion battle)
                fields.Add(form.Choice("battleVersion", "Battle version", (int)battle.BattleVersion, "battleGames", version => battle.BattleVersion = (GameVersion)version));
            fields.Add(form.Choice("ball", "Ball", _pk.Ball, Lists.Balls, ball => _pk.Ball = (byte)ball) with { Picture = _pk.Ball == 0 ? null : $"ball/{_pk.Ball}" });
        }
        fields.Add(form.Choice("metLocation", "Met at", _pk.MetLocation, Lists.Locations(LocationVersion, _pk.Context, egg: false), location => _pk.MetLocation = (ushort)location));
        // Generation 2 has 6 bits for the level, later ones 7.
        fields.Add(form.Int("metLevel", "Met at level", _pk.MetLevel, 0, Format == 2 ? 63 : 100, level => _pk.MetLevel = (byte)level));
        if (Format >= 4)
            fields.Add(form.Date("metDate", "Met on", _pk.MetDate, date => _pk.MetDate = date));
        if (Format == 2 && _pk is ICaughtData2 caught)
            fields.Add(form.Choice("timeOfDay", "Time of day", caught.MetTimeOfDay, FormBuilder.Items("None", "Morning", "Day", "Night"), time => caught.MetTimeOfDay = time));
        if (_pk is IGroundTile tile && _pk.Gen4 && Format < 7)
            fields.Add(form.Choice("groundTile", "Encounter", (int)tile.GroundTile, Lists.GroundTiles, type => tile.GroundTile = (GroundTileType)type));
        if (_pk is IObedienceLevel obedience)
            fields.Add(form.Int("obedience", "Obedience level", obedience.ObedienceLevel, 0, 100, level => obedience.ObedienceLevel = (byte)level));
        if (Format >= 3)
            fields.Add(form.Bool("fateful", "Fateful encounter", _pk.FatefulEncounter, value => _pk.FatefulEncounter = value));

        section.Actions.Add(SuggestMet(form));
        if (Format >= 3)
            section.Actions.Add(SuggestBall(form));
        if (_pk is IObedienceLevel)
            section.Actions.Add(SuggestObedience(form));
        if (Format >= 4)
            AddEggMet(form);
    }

    private void AddEggMet(FormBuilder form)
    {
        var metAsEgg = EncounterStateUtil.IsMetAsEgg(_pk);
        var fields = form.Section("Egg", form.Bool("metAsEgg", "Received as an egg", metAsEgg, SetMetAsEgg,
            disabled: !metAsEgg && SuggestedEggLocation == LocationEdits.GetNoneLocation(_pk))).Fields; // it could not be told from other Pokémon
        if (!metAsEgg)
            return;
        fields.Add(form.Choice("eggLocation", "Received at", _pk.EggLocation, Lists.Locations(LocationVersion, _pk.Context, egg: true), location => _pk.EggLocation = (ushort)location));
        fields.Add(form.Date("eggDate", "Received on", _pk.EggMetDate, date => _pk.EggMetDate = date));
    }

    private ushort SuggestedEggLocation => EncounterSuggestion.GetSuggestedEncounterEggLocationEgg(_pk, _pk.IsEgg && _pk.Version != Save.Version);

    private void SetMetAsEgg(bool value)
    {
        if (value)
        {
            _pk.EggMetDate = Today;
            _pk.EggLocation = SuggestedEggLocation;
            return;
        }
        if (_pk.IsEgg)
            SetEgg(false);
        _pk.EggMetDate = null;
        _pk.EggLocation = LocationEdits.GetNoneLocation(_pk);
    }

    private void SetVersion(int version)
    {
        var before = GameUtil.GetMetLocationVersionGroup(LocationVersion);
        var metAsEgg = Format >= 4 && EncounterStateUtil.IsMetAsEgg(_pk);
        _pk.Version = (GameVersion)version;
        if (_pk is IGroundTile tile && !_pk.Gen4)
            tile.GroundTile = GroundTileType.None;
        if (GameUtil.GetMetLocationVersionGroup(LocationVersion) == before)
            return;
        // The old places do not exist in this game.
        _pk.MetLocation = EncounterSuggestion.TryGetSuggestedTransferLocation(_pk);
        if (Format >= 4)
        {
            _pk.EggLocation = metAsEgg
                ? EncounterSuggestion.GetSuggestedEncounterEggLocationEgg(_pk, true)
                : LocationEdits.GetNoneLocation(_pk);
        }
    }
}
