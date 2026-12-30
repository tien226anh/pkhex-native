using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Sets in the text format of Pokémon Showdown.</summary>
internal static class ShowdownText
{
    /// <summary>
    /// The lines of each set. PKHeX can split text too, but stops at the first set it does not know, so the others
    /// would be missing without any message.
    /// </summary>
    public static List<string[]> Split(string text)
    {
        List<string[]> sets = [];
        List<string> lines = [];
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n').Append(""))
        {
            if (line.StartsWith("===", StringComparison.Ordinal))
                continue; // the name of a team
            if (!string.IsNullOrWhiteSpace(line))
            {
                lines.Add(line.Trim());
            }
            else if (lines.Count > 0)
            {
                sets.Add([.. lines]);
                lines.Clear();
            }
        }
        return sets;
    }

    /// <summary>Changes a Pokémon to what a set says. Fails if the game does not have it.</summary>
    /// <returns>What could not be used.</returns>
    public static List<string> Apply(SaveFile save, PKM pk, string[] lines)
    {
        ShowdownParsing.TryParseAnyLanguage(string.Join('\n', lines), out var set);
        if (set is null || set.Species == 0)
            throw new BridgeException("invalid_set", "This is not a Showdown set, or it has an unknown species.");
        if (!save.Personal.IsSpeciesInGame(set.Species))
            throw new BridgeException("invalid_set", $"{GameInfo.Strings.Species[set.Species]} does not exist in this game.");

        var errors = BattleTemplateParseErrorLocalization.Get();
        List<string> notes = [.. set.InvalidLines.Select(line => line.Humanize(errors))];
        pk.ApplySetDetails(set);
        // PKHeX trains low IVs to the maximum, but a set can have them on purpose.
        if (pk is IHyperTrain trained)
            trained.HyperTrainFlags = 0;
        // No EVs at all mean the maximum in the first two generations, but not if the set says 0.
        if (pk is GBPKM old && !set.EVs.AsSpan().ContainsAnyExcept(0) && Array.Exists(lines, IsEvs))
            old.SetEVs(set.EVs);
        if (!save.Personal.IsPresentInGame(pk.Species, pk.Form) || FormInfo.IsBattleOnlyForm(pk.Species, pk.Form, pk.Format))
        {
            pk.Form = FormInfo.IsBattleOnlyForm(pk.Species, pk.Form, pk.Format) ? FormInfo.GetOutOfBattleForm(pk.Species, pk.Form, pk.Format) : (byte)0;
            pk.ResetPartyStats();
            notes.Add("This form cannot be in a box, so another one was used.");
        }
        if (Array.Exists(set.Moves, move => move > save.MaxMoveID))
        {
            pk.ClearInvalidMoves();
            notes.Add("Some moves do not exist in this game, so they were left out.");
        }
        if (set.HeldItem > 0 && pk.HeldItem == 0)
            notes.Add("Its held item does not exist in this game, so it was left out.");
        pk.RefreshChecksum();
        return notes;
    }

    private static bool IsEvs(string line) => line.StartsWith("EVs:", StringComparison.OrdinalIgnoreCase);

    public static string Write(PKM pk)
    {
        var text = ShowdownParsing.GetShowdownText(pk).ReplaceLineEndings("\n");
        if (pk is not GBPKM old)
            return text;
        // PKHeX writes the EVs of the first two generations as they are stored, up to 65535. When it reads a set in
        // which none is above 252, it takes them for Showdown's own numbers, and if there are none, for the maximum.
        Span<int> evs = stackalloc int[6];
        old.GetEVs(evs);
        if (evs.ContainsAnyExceptInRange(0, 252))
            return text;
        for (var i = 0; i < evs.Length; i++)
            evs[i] = (int)Math.Sqrt(evs[i]);
        var line = $"EVs: {evs[0]} HP / {evs[1]} Atk / {evs[2]} Def / {evs[4]} SpA / {evs[5]} SpD / {evs[3]} Spe";
        var lines = text.Split('\n').Where(other => !IsEvs(other)).ToList();
        lines.Insert(1, line);
        return string.Join('\n', lines);
    }

    public static string Write(IEnumerable<PKM> pokemon) => string.Join("\n\n", pokemon.Select(Write));
}
