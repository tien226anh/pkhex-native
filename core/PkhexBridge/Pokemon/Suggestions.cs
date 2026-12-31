using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Where a Pokémon can have been met.</summary>
/// <param name="LowestLevel">Its own level has to be at least this.</param>
internal sealed record MetSuggestion(ushort Location, byte Level, byte LowestLevel, GroundTileType? Tile, int TimeOfDay)
{
    public void Apply(PKM pk)
    {
        pk.MetLocation = Location;
        pk.MetLevel = Level;
        if (Tile is { } tile && pk is IGroundTile ground)
            ground.GroundTile = tile;
        if (pk is { Gen6: true, WasEgg: true })
            pk.SetHatchMemory6();
        if (pk is ICaughtData2 caught)
            caught.MetTimeOfDay = TimeOfDay;
        if (pk.CurrentLevel < LowestLevel)
            pk.CurrentLevel = LowestLevel;
    }
}

/// <summary>What PKHeX suggests for a Pokémon with problems. Null always means that there is nothing to change.</summary>
internal static class Suggestions
{
    /// <summary>PKHeX fails on some Pokémon that cannot exist, such as one from an unknown game. Those get no suggestion.</summary>
    public static T? Try<T>(Func<T?> suggest) where T : class
    {
        try
        {
            return suggest();
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    // Moves

    /// <summary>Four moves that it can have. They are partly random.</summary>
    public static ushort[] GetMoves(PKM pk)
    {
        var moves = new ushort[4];
        pk.GetMoveSet(moves);
        return moves;
    }

    public static bool HasMoves(PKM pk, ReadOnlySpan<ushort> moves)
    {
        Span<ushort> current = stackalloc ushort[4];
        pk.GetMoves(current);
        return pk.IsEgg ? current.SequenceEqual(moves) : !moves.ContainsAnyExcept(current);
    }

    public static void SetMoves(PKM pk, ReadOnlySpan<ushort> moves, IPersonalTable personal)
    {
        pk.SetMoves(moves);
        if (pk is ITechRecord record)
        {
            record.ClearRecordFlags();
            record.SetRecordFlags(moves, new LegalityAnalysis(pk, personal).Info.EvoChainsAllGens.Get(pk.Context));
        }
        pk.HealPP();
    }

    public static ushort[] GetRelearnMoves(LegalityAnalysis legality)
    {
        var moves = new ushort[4];
        legality.GetSuggestedRelearnMoves(moves);
        return moves;
    }

    public static bool HasRelearnMoves(PKM pk, ReadOnlySpan<ushort> moves)
    {
        Span<ushort> current = stackalloc ushort[4];
        pk.GetRelearnMoves(current);
        return current.SequenceEqual(moves);
    }

    /// <summary>In Legends: Z-A, moves learned by level have to be marked as Plus moves from a certain level on.</summary>
    public static Action<PKM>? GetPlusMoves(PKM pk, LegalityAnalysis legality)
    {
        if (pk is not IPlusRecord || pk.PersonalInfo is not IPermitPlus permit)
            return null;
        void Apply(PKM to) => ((IPlusRecord)to).SetPlusFlags(permit, PlusRecordApplicatorOption.LegalCurrent, legality);
        var copy = pk.Clone();
        Apply(copy);
        return copy.Data.SequenceEqual(pk.Data) ? null : Apply;
    }

    // Origin

    public static MetSuggestion? GetMet(PKM pk)
    {
        var encounter = pk.Species == 0 ? null : EncounterSuggestion.GetSuggestedMetInfo(pk);
        if (encounter is null || (pk.Format >= 3 && encounter.Location == 0))
            return null;
        var location = encounter.Location;
        // Only Crystal remembers where a Pokémon was met.
        if (pk.Format < 3 && encounter.Encounter is { } match && !match.Version.Contains(GameVersion.C))
            location = 0;
        var level = location == 0 ? (byte)0 : encounter.GetSuggestedMetLevel(pk);
        var lowest = Math.Max(encounter.LevelMin, EncounterSuggestion.GetLowestLevel(pk, encounter.LevelMin));
        var tile = encounter.HasGroundTile(pk.Format) ? encounter.GetSuggestedGroundTile() : (GroundTileType?)null;
        if (pk.CurrentLevel >= lowest && pk.MetLevel == level && pk.MetLocation == location && (tile is null || (pk as IGroundTile)?.GroundTile == tile))
            return null;
        return new MetSuggestion(location, level, lowest, tile, location == 0 ? 0 : encounter.GetSuggestedMetTimeOfDay());
    }

    public static byte GetBall(PKM pk, LegalityAnalysis legality)
    {
        var copy = pk.Clone();
        BallApplicator.ApplyBallLegalByColor(copy, legality, PersonalColorUtil.GetColor(copy));
        return copy.Ball;
    }

    public static byte? GetObedience(PKM pk) =>
        pk is IObedienceLevel obedience && obedience.GetSuggestedObedienceLevel(pk, pk.MetLevel) is var level && level != obedience.ObedienceLevel ? level : null;

    // Values

    /// <summary>In Let's Go, every level gained also raises these.</summary>
    public static Action<PKM>? GetAwakenedValues(PKM pk)
    {
        if (pk is not IAwakened current)
            return null;
        var lowest = (IAwakened)pk.Clone();
        lowest.AwakeningMinimum();
        if (current.IsAwakeningAboveOrEqual(lowest))
            return null;
        return to =>
        {
            var awakened = (IAwakened)to;
            for (var i = 0; i < 6; i++)
                awakened.SetAV(i, Math.Max(awakened.GetAV(i), lowest.GetAV(i)));
        };
    }

    public static void FixRibbons(PKM pk, LegalityAnalysis legality) =>
        RibbonApplicator.FixInvalidRibbons(new RibbonVerifierArguments(pk, legality.EncounterMatch, legality.Info.EvoChainsAllGens));
}
