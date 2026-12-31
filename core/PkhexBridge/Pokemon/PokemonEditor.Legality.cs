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
                fixes.Add(form.Action("ribbonsFix", "Fix the ribbons", () => Suggestions.FixRibbons(_pk, Legality)));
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

    /// <summary>An action for a suggestion, which is greyed out if there is none.</summary>
    private static FormAction Suggest(string id, string label, Func<string, string, FormAction?> suggest) =>
        Suggestions.Try(() => suggest(id, label)) ?? FormBuilder.NoAction(id, label);

    private FormAction SuggestMoves(FormBuilder form) => Suggest("suggestMoves", "Suggest moves", (id, label) =>
    {
        var moves = _suggested.Moves ??= Suggestions.GetMoves(_pk);
        return moves[0] == 0 || Suggestions.HasMoves(_pk, moves)
            ? null
            : form.Action(id, label, () => Suggestions.SetMoves(_pk, moves, Save.Personal), $"Change the moves to {MoveNames(moves)}?");
    });

    private FormAction SuggestRelearnMoves(FormBuilder form) => Suggest("suggestRelearn", "Suggest relearn moves", (id, label) =>
    {
        var moves = _suggested.RelearnMoves ??= Suggestions.GetRelearnMoves(Legality);
        return Suggestions.HasRelearnMoves(_pk, moves)
            ? null
            : form.Action(id, label, () => _pk.SetRelearnMoves(moves), $"Change the relearn moves to {MoveNames(moves)}?");
    });

    private FormAction SuggestMet(FormBuilder form) => Suggest("suggestMet", "Suggest where it was met", (id, label) =>
    {
        if (Suggestions.GetMet(_pk) is not { } met)
            return null;
        var place = Name(Lists.Get(Lists.Locations(LocationVersion, _pk.Context, egg: false)), met.Location);
        var question = $"Change it to met at {(met.Location == 0 ? "an unknown place" : place)}, level {met.Level}?";
        if (_pk.CurrentLevel < met.LowestLevel)
            question += $" Its own level becomes {met.LowestLevel}.";
        return form.Action(id, label, () => met.Apply(_pk), question);
    });

    private FormAction SuggestBall(FormBuilder form) => Suggest("suggestBall", "Suggest a ball", (id, label) =>
    {
        var ball = _suggested.Ball ??= Suggestions.GetBall(_pk, Legality);
        return ball == _pk.Ball ? null : form.Action(id, label, () => _pk.Ball = ball, $"Change the ball to {Name(Lists.Balls, ball)}?");
    });

    private FormAction SuggestAwakenedValues(FormBuilder form) => Suggest("suggestAvs", "Suggest AVs", (id, label) =>
        Suggestions.GetAwakenedValues(_pk) is { } apply ? form.Action(id, label, () => apply(_pk), "Raise the AVs that are too low for this level?") : null);

    private FormAction SuggestPlusMoves(FormBuilder form) => Suggest("suggestPlus", "Suggest Plus moves", (id, label) =>
        Suggestions.GetPlusMoves(_pk, Legality) is { } apply ? form.Action(id, label, () => apply(_pk), "Set the Plus moves to the ones it knows at this level?") : null);

    private FormAction SuggestObedience(FormBuilder form) => Suggest("suggestObedience", "Suggest an obedience level", (id, label) =>
        Suggestions.GetObedience(_pk) is { } level
            ? form.Action(id, label, () => ((IObedienceLevel)_pk).ObedienceLevel = level, $"Change the obedience level to {level}?")
            : null);
}
