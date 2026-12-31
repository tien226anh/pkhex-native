using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>What matters most about a Pokémon, and a line about each of the other pages.</summary>
internal sealed partial class PokemonEditor
{
    public const string Card = "card";

    private void AddCard(FormBuilder form)
    {
        var facts = form.Section("",
            form.Text("nickname", "Nickname", _pk.Nickname, _pk.MaxStringLengthNickname, SetNickname, SpecialText.GetCharacters(_pk.Context)),
            form.Int("level", "Level", _pk.CurrentLevel, Experience.MinLevel, Experience.MaxLevel, level => _pk.CurrentLevel = (byte)level)).Fields;
        if (Format >= 3)
        {
            facts.Add(form.Choice("nature", "Nature", (int)_pk.Nature, Lists.Natures, SetNature));
            AddAbility(form, facts);
        }
        if (HasHeldItem)
            facts.Add(form.Choice("item", "Held item", _pk.HeldItem, "items", item => _pk.HeldItem = item) with { Picture = SpriteName.GetItem(_pk) is { } picture && _pk.HeldItem != 0 ? $"item/{picture}" : null });
        facts.Add(form.Choice("species", "Species", _pk.Species, "species", SetSpecies));

        AddCardStats(form);

        var moves = form.Table("Moves", "Move");
        for (var i = 0; i < 4; i++)
        {
            var (index, move) = (i, _pk.GetMove(i));
            moves.Rows.Add(new FormRow("",
                [form.Choice($"move{i}", $"Move {i + 1}", move, "moves", value => SetMove(index, (ushort)value), Legality.Info.Moves[i].Valid ? null : Illegal)],
                move == 0 ? null : $"type/{SlotMethods.GetMoveType(_pk, move):00}"));
        }
    }

    // The first problem

    /// <summary>The first problem that PKHeX lists, with the suggestion that solves it if there is one.</summary>
    /// <param name="form">The card, which gets the action.</param>
    private PokemonIssue? GetIssue(FormBuilder form)
    {
        if (_pk.Species == 0 || Legality.Valid || Lines(Legality.Report()) is not [var problem, ..])
            return null;
        var fix = GetProblemKind() switch
        {
            CheckIdentifier.CurrentMove => SuggestMoves(form),
            CheckIdentifier.RelearnMove => SuggestRelearnMoves(form),
            CheckIdentifier.Ball => SuggestBall(form),
            CheckIdentifier.Encounter or CheckIdentifier.Level => SuggestMet(form),
            _ => null,
        };
        const string invalid = "Invalid: ";
        return new PokemonIssue(problem.StartsWith(invalid) ? problem[invalid.Length..] : problem,
            fix is { Disabled: false } && Solves(form, fix, problem) ? fix : null);
    }

    /// <summary>What the first line of the report is about.</summary>
    private CheckIdentifier? GetProblemKind()
    {
        if (Array.Exists(Legality.Info.Moves, move => !move.Valid))
            return CheckIdentifier.CurrentMove;
        if (Format >= 6 && Array.Exists(Legality.Info.Relearn, move => !move.Valid))
            return CheckIdentifier.RelearnMove;
        foreach (var check in Legality.Results)
        {
            if (!check.Valid)
                return check.Identifier;
        }
        return null;
    }

    /// <summary>Tries a suggestion. Some only solve a part of the problem, or another one.</summary>
    private bool Solves(FormBuilder form, FormAction fix, string problem)
    {
        var (pk, legality) = (_pk, _legality);
        _pk = pk.Clone();
        try
        {
            form.Run(fix.Id);
            Complete();
            return !Lines(new LegalityAnalysis(_pk, Save.Personal, SlotAccess.GetStorageType(Save, _at)).Report()).Contains(problem);
        }
        finally
        {
            (_pk, _legality) = (pk, legality);
        }
    }

    // Summaries

    private string? Summarize(string page) => page switch
    {
        "main" => Join(GetFormName(), _pk.IsEgg ? "Egg" : null, GenderName, _pk is GBPKM ? null : Name(Lists.Languages, _pk.Language),
            Format < 2 ? string.Create(CultureInfo.InvariantCulture, $"{_pk.EXP:N0} experience") : _pk.IsEgg ? $"{_pk.OriginalTrainerFriendship} cycles left" : $"friendship {_pk.OriginalTrainerFriendship}"),
        "stats" => Join(Format >= 3 ? $"IV total {_pk.IVTotal}" : "Base values", _pk is IAwakened awakened ? $"AV total {awakened.AwakeningSum()}" : null,
            _pk is ITeraType tera ? $"Tera type {GetTeraName(tera.TeraType)}" : null,
            Format is >= 2 and <= 7 || _pk is PB8 ? $"Hidden Power {GameInfo.Strings.types[_pk.HPType + 1]}" : null),
        "moves" => Join(Legal.IsPPUpAvailable(_pk) ? $"PP Ups {_pk.Move1_PPUps}, {_pk.Move2_PPUps}, {_pk.Move3_PPUps}, {_pk.Move4_PPUps}" : "PP", Format >= 6 ? "relearn moves" : null),
        "met" => Join(GetPlace(), _pk.MetLevel == 0 ? null : $"level {_pk.MetLevel}", Format >= 3 && _pk.Ball != 0 ? Name(Lists.Balls, _pk.Ball) : null),
        "trainer" => Join(_pk.OriginalTrainerName, _pk.DisplayTID.ToString(_pk.TrainerIDDisplayFormat == TrainerIDFormat.SixDigit ? "000000" : "00000"),
            Format >= 6 && _pk.HandlingTrainerName.Length > 0 ? $"then {_pk.HandlingTrainerName}" : null),
        "cosmetic" => Join(Count(CountRibbons(), "ribbon"), _pk.IsShiny ? "shiny" : null, HasMarkings ? "marked" : null),
        "legality" => _pk.Species == 0 ? null : Legality.Valid ? "Legal" : Count(Lines(Legality.Report()).Length, "problem"),
        _ => null,
    };

    private static string Join(params ReadOnlySpan<string?> parts)
    {
        List<string> used = [];
        foreach (var part in parts)
        {
            if (!string.IsNullOrWhiteSpace(part))
                used.Add(part);
        }
        return string.Join(", ", used);
    }

    private static string Count(int count, string what) => count switch { 0 => $"No {what}s", 1 => $"1 {what}", _ => $"{count} {what}s" };

    private static string Name(IReadOnlyList<ComboItem> items, int value) => items.FirstOrDefault(item => item.Value == value)?.Text ?? $"#{value}";

    private string? GenderName => _pk.Species == 0 || Format < 2 ? null : _pk.Gender switch { 0 => "Male", 1 => "Female", _ => null };

    /// <summary>The name of its form, unless that is the usual one or its gender.</summary>
    private string? GetFormName()
    {
        var forms = _pk.Species == 0 ? [] : GetForms();
        return forms.Length > 1 && _pk.Form < forms.Length && !IsGenderForm(_pk.Form, forms) ? forms[_pk.Form] : null;
    }

    private string? GetPlace()
    {
        if (Format == 2 && _pk.MetLocation == 0)
            return "Unknown place";
        return Name(Lists.Get(Lists.Locations(LocationVersion, _pk.Context, egg: false)), _pk.MetLocation);
    }

    private static string GetTeraName(MoveType type) =>
        GameInfo.Strings.types[(int)type == TeraTypeUtil.Stellar ? TeraTypeUtil.StellarTypeDisplayStringIndex : (int)type];

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The project keeps all of PKHeX.Core.")]
    private int CountRibbons() => RibbonInfo.GetRibbonInfo(_pk).Count(ribbon => ribbon.HasRibbon || ribbon.RibbonCount > 0);

    private bool HasMarkings => _pk switch
    {
        IAppliedMarkings<MarkingColor> colors => Enumerable.Range(0, colors.MarkingCount).Any(i => colors.GetMarking(i) != MarkingColor.None),
        IAppliedMarkings<bool> marks => Enumerable.Range(0, marks.MarkingCount).Any(marks.GetMarking),
        _ => false,
    };
}
