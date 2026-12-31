using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    private void AddLegality(FormBuilder form)
    {
        var report = Lines(Legality.Report());
        if (Legality.Valid)
        {
            form.Lines("Legal", report);
        }
        else
        {
            form.Lines("Problems", report);
            var fixes = form.Section("Suggestions").Actions;
            fixes.Add(SuggestMoves(form));
            if (Format >= 6)
                fixes.Add(SuggestRelearnMoves(form));
            if (Format >= 2)
                fixes.Add(SuggestMet(form));
            if (Format >= 3)
            {
                fixes.Add(SuggestBall(form));
                fixes.Add(form.Action("ribbonsFix", "Fix the ribbons", () => RibbonApplicator.FixInvalidRibbons(RibbonArguments)));
            }
            if (_pk is IAwakened)
                fixes.Add(SuggestAwakenedValues(form));
            if (_pk is IPlusRecord)
                fixes.Add(SuggestPlusMoves(form));
            if (_pk is IObedienceLevel)
                fixes.Add(SuggestObedience(form));
        }
        form.Lines("All checks", Lines(Legality.Report(verbose: true)));
    }

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string MoveNames(ReadOnlySpan<ushort> moves)
    {
        List<string> names = [];
        foreach (var move in moves)
        {
            if (move != 0)
                names.Add(MoveName(move));
        }
        return names.Count == 0 ? "None" : string.Join(", ", names);
    }

    /// <summary>PKHeX fails on some Pokémon that cannot exist, such as one from an unknown game. Those get no suggestion.</summary>
    private static FormAction Suggest(string id, string label, Func<string, string, FormAction?> suggest)
    {
        try
        {
            return suggest(id, label) ?? FormBuilder.NoAction(id, label);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IndexOutOfRangeException)
        {
            return FormBuilder.NoAction(id, label);
        }
    }

    private FormAction SuggestMoves(FormBuilder form) => Suggest("suggestMoves", "Suggest moves", (id, label) =>
    {
        if (_suggested.Moves is null)
            _pk.GetMoveSet(_suggested.Moves = new ushort[4]);
        var moves = _suggested.Moves;
        Span<ushort> current = stackalloc ushort[4];
        _pk.GetMoves(current);
        if (moves[0] == 0 || (_pk.IsEgg ? current.SequenceEqual(moves) : !moves.AsSpan().ContainsAnyExcept(current)))
            return null;
        return form.Action(id, label, () =>
        {
            _pk.SetMoves(moves);
            if (_pk is ITechRecord record)
            {
                record.ClearRecordFlags();
                record.SetRecordFlags(moves, new LegalityAnalysis(_pk, Save.Personal).Info.EvoChainsAllGens.Get(_pk.Context));
            }
            _pk.HealPP();
        }, $"Change the moves to {MoveNames(moves)}?");
    });

    private FormAction SuggestRelearnMoves(FormBuilder form) => Suggest("suggestRelearn", "Suggest relearn moves", (id, label) =>
    {
        if (_suggested.RelearnMoves is null)
            Legality.GetSuggestedRelearnMoves(_suggested.RelearnMoves = new ushort[4]);
        var moves = _suggested.RelearnMoves;
        Span<ushort> current = stackalloc ushort[4];
        _pk.GetRelearnMoves(current);
        return current.SequenceEqual(moves)
            ? null
            : form.Action(id, label, () => _pk.SetRelearnMoves(moves), $"Change the relearn moves to {MoveNames(moves)}?");
    });

    private FormAction SuggestMet(FormBuilder form) => Suggest("suggestMet", "Suggest where it was met", (id, label) =>
    {
        var encounter = _pk.Species == 0 ? null : EncounterSuggestion.GetSuggestedMetInfo(_pk);
        if (encounter is null || (Format >= 3 && encounter.Location == 0))
            return null;
        var location = encounter.Location;
        // Only Crystal remembers where a Pokémon was met.
        if (Format < 3 && encounter.Encounter is { } match && !match.Version.Contains(GameVersion.C))
            location = 0;
        var level = location == 0 ? (byte)0 : encounter.GetSuggestedMetLevel(_pk);
        var lowest = Math.Max(encounter.LevelMin, EncounterSuggestion.GetLowestLevel(_pk, encounter.LevelMin));
        var tile = encounter.HasGroundTile(Format) ? encounter.GetSuggestedGroundTile() : (GroundTileType?)null;
        if (_pk.CurrentLevel >= lowest && _pk.MetLevel == level && _pk.MetLocation == location && (tile is null || (_pk as IGroundTile)?.GroundTile == tile))
            return null;

        var places = Lists.Get(Lists.Locations(LocationVersion, _pk.Context, egg: false));
        var place = places.FirstOrDefault(item => item.Value == location)?.Text ?? $"#{location}";
        var question = $"Change it to met at {(location == 0 ? "an unknown place" : place)}, level {level}?";
        if (_pk.CurrentLevel < lowest)
            question += $" Its own level becomes {lowest}.";
        return form.Action(id, label, () =>
        {
            _pk.MetLocation = location;
            _pk.MetLevel = level;
            if (tile is { } type && _pk is IGroundTile ground)
                ground.GroundTile = type;
            if (_pk is { Gen6: true, WasEgg: true })
                _pk.SetHatchMemory6();
            if (_pk is ICaughtData2 caught)
                caught.MetTimeOfDay = location == 0 ? 0 : encounter.GetSuggestedMetTimeOfDay();
            if (_pk.CurrentLevel < lowest)
                _pk.CurrentLevel = lowest;
        }, question);
    });

    private FormAction SuggestBall(FormBuilder form) => Suggest("suggestBall", "Suggest a ball", (id, label) =>
    {
        if (_suggested.Ball is null)
        {
            var copy = _pk.Clone();
            BallApplicator.ApplyBallLegalByColor(copy, Legality, PersonalColorUtil.GetColor(copy));
            _suggested.Ball = copy.Ball;
        }
        var ball = _suggested.Ball.Value;
        if (ball == _pk.Ball)
            return null;
        var name = Lists.Balls.FirstOrDefault(item => item.Value == ball)?.Text ?? $"#{ball}";
        return form.Action(id, label, () => _pk.Ball = ball, $"Change the ball to {name}?");
    });

    /// <summary>In Let's Go, every level gained also raises these.</summary>
    private FormAction SuggestAwakenedValues(FormBuilder form) => Suggest("suggestAvs", "Suggest AVs", (id, label) =>
    {
        var (current, copy) = ((IAwakened)_pk, _pk.Clone());
        var lowest = (IAwakened)copy;
        lowest.AwakeningMinimum();
        return current.IsAwakeningAboveOrEqual(lowest) ? null : form.Action(id, label, () =>
        {
            for (var i = 0; i < 6; i++)
                current.SetAV(i, Math.Max(current.GetAV(i), lowest.GetAV(i)));
        }, "Raise the AVs that are too low for this level?");
    });

    /// <summary>In Legends: Z-A, moves learned by level have to be marked as Plus moves from a certain level on.</summary>
    private FormAction SuggestPlusMoves(FormBuilder form) => Suggest("suggestPlus", "Suggest Plus moves", (id, label) =>
    {
        if (_pk.PersonalInfo is not IPermitPlus permit)
            return null;
        var legality = Legality;
        void Apply(PKM pk) => ((IPlusRecord)pk).SetPlusFlags(permit, PlusRecordApplicatorOption.LegalCurrent, legality);
        var copy = _pk.Clone();
        Apply(copy);
        return copy.Data.SequenceEqual(_pk.Data) ? null : form.Action(id, label, () => Apply(_pk), "Set the Plus moves to the ones it knows at this level?");
    });

    private FormAction SuggestObedience(FormBuilder form)
    {
        const string id = "suggestObedience", label = "Suggest an obedience level";
        var obedience = (IObedienceLevel)_pk;
        var level = obedience.GetSuggestedObedienceLevel(_pk, _pk.MetLevel);
        return level == obedience.ObedienceLevel
            ? FormBuilder.NoAction(id, label)
            : form.Action(id, label, () => obedience.ObedienceLevel = level, $"Change the obedience level to {level}?");
    }
}
