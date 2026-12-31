using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    private const string Illegal = "Illegal";

    /// <summary>The moves it can have, for the app to show first.</summary>
    public IReadOnlyList<int> GetLegalMoves()
    {
        var info = new LegalMoveInfo();
        info.ReloadMoves(Legality);
        return [.. Lists.Get("moves").Select(move => move.Value).Where(move => info.CanLearn((ushort)move))];
    }

    private void AddMoves(FormBuilder form)
    {
        var hasPpUps = Legal.IsPPUpAvailable(_pk);
        var table = form.Table("Moves", hasPpUps ? ["Move", "PP", "PP Ups"] : ["Move", "PP"]);
        for (var i = 0; i < 4; i++)
            table.Rows.Add(MoveRow(form, i, hasPpUps));
        var actions = form.Section();
        actions.Actions.Add(SuggestMoves(form));
        actions.Actions.Add(form.Action("healPp", "Restore PP", _pk.HealPP));
        if (hasPpUps)
        {
            actions.Actions.Add(form.Action("maxPpUps", "Most PP Ups", () =>
            {
                for (var i = 0; i < 4; i++)
                    SetPpUps(i, Legal.IsPPUpAvailable(_pk.GetMove(i)) ? 3 : 0);
            }));
        }
        if (Format < 6)
            return;

        Span<ushort> relearn = stackalloc ushort[4];
        _pk.GetRelearnMoves(relearn);
        var section = form.Section("Relearn moves");
        for (var i = 0; i < 4; i++)
        {
            var index = i;
            section.Fields.Add(form.Choice($"relearn{i}", $"Relearn move {i + 1}", relearn[i], "relearnMoves", move => _pk.SetRelearnMove(index, (ushort)move),
                Legality.Info.Relearn[i].Valid ? null : Illegal));
        }
        section.Actions.Add(SuggestRelearnMoves(form));
        if (_pk is PA8 pa8)
            form.Section("Alpha move", form.Choice("alphaMove", "Move it mastered as an alpha", pa8.AlphaMove, "relearnMoves", move => pa8.AlphaMove = (ushort)move));
    }

    private FormRow MoveRow(FormBuilder form, int index, bool hasPpUps)
    {
        var number = index + 1;
        var move = _pk.GetMove(index);
        var (pp, ups) = index switch
        {
            0 => (_pk.Move1_PP, _pk.Move1_PPUps),
            1 => (_pk.Move2_PP, _pk.Move2_PPUps),
            2 => (_pk.Move3_PP, _pk.Move3_PPUps),
            _ => (_pk.Move4_PP, _pk.Move4_PPUps),
        };
        List<FormField?> cells =
        [
            form.Choice($"move{index}", $"Move {number}", move, "moves", value => SetMove(index, (ushort)value), Legality.Info.Moves[index].Valid ? null : Illegal),
        ];
        if (move == 0)
        {
            cells.AddRange(hasPpUps ? [null, null] : [null]);
            return new FormRow("", cells);
        }
        cells.Add(form.Int($"pp{index}", $"Move {number} PP", pp, 0, Math.Max(pp, _pk.GetMovePP(move, ups)), value => SetPp(index, (int)value)));
        if (hasPpUps)
            cells.Add(form.Int($"ppUps{index}", $"Move {number} PP Ups", ups, 0, Legal.IsPPUpAvailable(move) ? 3 : 0, value => SetPpUps(index, (int)value)));
        return new FormRow("", cells, $"type/{SlotMethods.GetMoveType(_pk, move):00}");
    }

    private void SetMove(int index, ushort move)
    {
        _pk.SetMove(index, move);
        if (!Legal.IsPPUpAvailable(move))
            SetPpUps(index, 0);
        _pk.HealPPIndex(index);
    }

    private void SetPp(int index, int value)
    {
        switch (index)
        {
            case 0: _pk.Move1_PP = value; break;
            case 1: _pk.Move2_PP = value; break;
            case 2: _pk.Move3_PP = value; break;
            default: _pk.Move4_PP = value; break;
        }
    }

    private void SetPpUps(int index, int value)
    {
        switch (index)
        {
            case 0: _pk.Move1_PPUps = value; break;
            case 1: _pk.Move2_PPUps = value; break;
            case 2: _pk.Move3_PPUps = value; break;
            default: _pk.Move4_PPUps = value; break;
        }
        _pk.HealPPIndex(index);
    }

    // Technical records, move shop and plus moves

    private static string MoveName(ushort move) => GameInfo.Strings.Move[move];

    private void AddTechnicalRecords(FormBuilder form)
    {
        var record = (ITechRecord)_pk;
        var evolutions = Legality.Info.EvoChainsAllGens.Get(_pk.Context);
        var section = form.Section();
        AddFillActions(form, section.Actions, [
            ("Current moves", TechnicalRecordApplicatorOption.LegalCurrent), ("All legal ones", TechnicalRecordApplicatorOption.LegalAll),
            ("Everything", TechnicalRecordApplicatorOption.ForceAll), ("None", TechnicalRecordApplicatorOption.None),
        ], option => record.SetRecordFlags(_pk, option, Legality));
        var moves = record.Permit.RecordPermitIndexes;
        var first = _pk.Context == EntityContext.Gen9a ? 1 : 0;
        for (var i = 0; i < moves.Length; i++)
        {
            var index = i;
            var legal = record.Permit.IsRecordPermitted(i) || record.IsRecordPermitted(evolutions, i);
            section.Fields.Add(form.Bool($"record{i}", $"{i + first:000} {MoveName(moves[i])}", record.GetMoveRecordFlag(i),
                value => record.SetMoveRecordFlag(index, value), legal ? null : "Cannot learn"));
        }
    }

    private void AddMoveShop(FormBuilder form)
    {
        var shop = (IMoveShop8Mastery)_pk;
        var section = form.Section();
        section.Actions.Add(form.Action("fillCurrent", "Current moves", () => shop.SetMoveShopFlags(_pk)));
        section.Actions.Add(form.Action("fillLegal", "All legal ones", () => shop.SetMoveShopFlagsAll(_pk)));
        section.Actions.Add(form.Action("fillAll", "Everything", () =>
        {
            shop.SetPurchasedFlagsAll(_pk);
            shop.SetMoveShopFlagsAll(_pk);
        }));
        section.Actions.Add(form.Action("clear", "None", () =>
        {
            shop.ClearMoveShopFlags();
            shop.ClearMoveShopFlagsMastered();
        }));
        var table = form.Table("", "Bought", "Mastered");
        var moves = shop.Permit.RecordPermitIndexes;
        for (var i = 0; i < moves.Length; i++)
        {
            var (index, name) = (i, MoveName(moves[i]));
            table.Rows.Add(new FormRow(name, [
                form.Bool($"bought{i}", $"{name} bought", shop.GetPurchasedRecordFlag(i), value => shop.SetPurchasedRecordFlag(index, value),
                    shop.Permit.IsRecordPermitted(i) ? null : "Cannot learn"),
                form.Bool($"mastered{i}", $"{name} mastered", shop.GetMasteredRecordFlag(i), value => shop.SetMasteredRecordFlag(index, value)),
            ]));
        }
    }

    private void AddPlusMoves(FormBuilder form)
    {
        var (plus, permit) = ((IPlusRecord)_pk, (IPermitPlus)_pk.PersonalInfo);
        var section = form.Section();
        AddFillActions(form, section.Actions, [
            ("Learned by level", PlusRecordApplicatorOption.LegalCurrent), ("Also from machines", PlusRecordApplicatorOption.LegalCurrentTM),
            ("Also Seeds of Mastery", PlusRecordApplicatorOption.LegalSeedTM), ("None", PlusRecordApplicatorOption.None),
        ], option => plus.SetPlusFlags(permit, option, Legality));
        var learn = new bool[_pk.MaxMoveID + 1];
        LearnPossible.Get(_pk, Legality.EncounterMatch, Legality.Info.EvoChainsAllGens, learn);
        var moves = permit.PlusMoveIndexes;
        for (var i = 0; i < moves.Length; i++)
        {
            var index = i;
            section.Fields.Add(form.Bool($"plus{i}", MoveName(moves[i]), plus.GetMovePlusFlag(i), value => plus.SetMovePlusFlag(index, value),
                learn[moves[i]] ? null : "Cannot learn"));
        }
    }

    private static void AddFillActions<T>(FormBuilder form, List<FormAction> actions, (string Label, T Option)[] options, Action<T> apply) where T : Enum
    {
        foreach (var (label, option) in options)
            actions.Add(form.Action($"fill{option}", label, () => apply(option)));
    }
}
