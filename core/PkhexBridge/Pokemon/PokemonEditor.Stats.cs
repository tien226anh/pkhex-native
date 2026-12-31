using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    private static readonly string[] StatIds = ["hp", "atk", "def", "spe", "spa", "spd"];
    private static readonly string[] StatNames = ["HP", "Attack", "Defense", "Speed", "Sp. Atk", "Sp. Def"];

    /// <summary>PKHeX counts speed fourth, but players expect it last. In generation 1 the two special stats are one.</summary>
    private int[] StatOrder => Format == 1 ? [0, 1, 2, 3, 4] : [0, 1, 2, 4, 5, 3];

    private string GetStatName(int index) => Format == 1 && index == 4 ? "Special" : StatNames[index];

    private void AddCardStats(FormBuilder form)
    {
        List<string> columns = ["Total", "IV", _pk is IAwakened ? "AV" : "EV"];
        if (_pk is IGanbaru)
            columns.Add("GV");
        if (Format >= 3 && _pk is not IAwakened)
            form.Section("", FormBuilder.Meter("evTotal", "EV total", _pk.EVTotal, EffortValues.Max510) with { Mark = _pk.EVTotal > EffortValues.Max510 ? "Too many" : null });
        var table = form.Table("Stats", [.. columns]);
        var (up, down) = Format >= 3 ? Alignment.GetNatureModification() : (0, 0);
        foreach (var index in StatOrder)
            table.Rows.Add(StatRow(form, index) with { Trend = up == down || index == 0 ? null : index == up + 1 ? "up" : index == down + 1 ? "down" : null });
    }

    private void AddStats(FormBuilder form)
    {
        var (up, down) = Format >= 3 ? Alignment.GetNatureModification() : (0, 0);
        var table = _pk is IHyperTrain ? form.Table("", "Base", "Trained") : form.Table("", "Base");
        foreach (var index in StatOrder)
        {
            var name = GetStatName(index);
            List<FormField?> cells = [FormBuilder.Info($"base.{StatIds[index]}", $"{name} base", $"{Save.Personal.GetFormEntry(_pk.Species, _pk.Form).GetBaseStatValue(index)}")];
            if (_pk is IHyperTrain trained)
            {
                cells.Add(form.Bool($"trained.{StatIds[index]}", $"{name} hyper trained", trained.IsHyperTrained(index), value =>
                {
                    if (value != trained.IsHyperTrained(index))
                        trained.HyperTrainInvert(index);
                }));
            }
            table.Rows.Add(new FormRow(name, cells));
        }

        AddStatActions(form, form.Section().Actions);
        var totals = form.Section();
        if (Format >= 3)
        {
            totals.Fields.Add(FormBuilder.Info("ivTotal", "IV total", $"{_pk.IVTotal}"));
            if (_pk is IAwakened awakened)
                totals.Fields.Add(FormBuilder.Info("avTotal", "AV total", $"{awakened.AwakeningSum()}"));
            if (!Alignment.IsNeutralOrInvalid(up, down))
                totals.Fields.Add(FormBuilder.Info("natureEffect", "Nature", $"More {StatNames[up + 1]}, less {StatNames[down + 1]}"));
            if (_pk.Characteristic is >= 0 and var characteristic)
                totals.Fields.Add(FormBuilder.Info("characteristic", "Characteristic", GameInfo.Strings.characteristics[characteristic]));
        }
        if (Format is >= 2 and <= 7 || _pk is PB8)
        {
            var types = FormBuilder.Items(GameInfo.Strings.types.Skip(1).Take(HiddenPower.TypeCount));
            totals.Fields.Add(form.Choice("hiddenPower", "Hidden Power", _pk.HPType, types, SetHiddenPower));
            if (Format <= 5)
                totals.Fields.Add(FormBuilder.Info("hiddenPowerPower", "Hidden Power strength", $"{_pk.HPPower}"));
        }
        AddBattleGimmicks(form);
        if (KeepsStatus)
            AddStatus(form);
    }

    /// <summary>The nature that counts for the stats.</summary>
    private Nature Alignment => Format >= 8 ? _pk.StatAlignment : _pk.Nature;

    /// <summary>Where the bars of the stats end: what a strong Pokémon of this level reaches, or more if this one has more.</summary>
    private int StatScale
    {
        get
        {
            const int strong = 2 * 130 + 31 + 63; // base, IV and EVs
            var pk = _pk;
            int[] stats = [((strong * pk.CurrentLevel / 100) + 5) * 11 / 10, pk.Stat_HPMax, pk.Stat_ATK, pk.Stat_DEF, pk.Stat_SPE, pk.Stat_SPA, pk.Stat_SPD];
            return stats.Max();
        }
    }

    private FormRow StatRow(FormBuilder form, int index)
    {
        var (id, name) = (StatIds[index], GetStatName(index));
        var pk = _pk;
        var total = index switch { 0 => pk.Stat_HPMax, 1 => pk.Stat_ATK, 2 => pk.Stat_DEF, 3 => pk.Stat_SPE, 4 => pk.Stat_SPA, _ => pk.Stat_SPD };
        List<FormField?> cells = [FormBuilder.Meter($"total.{id}", name, total, StatScale)];
        // In generation 1 and 2, HP comes from the other IVs and the two special stats share one.
        var derived = Format <= 2 && index is 0 or 5 && Format <= 2;
        cells.Add(derived
            ? FormBuilder.Info($"iv.{id}", $"{name} IV", $"{pk.GetIV(index)}")
            : form.Int($"iv.{id}", $"{name} IV", pk.GetIV(index), 0, pk.MaxIV, value => pk.SetIV(index, (int)value)));
        if (pk is IAwakened awakened)
            cells.Add(form.Int($"av.{id}", $"{name} AV", awakened.GetAV(index), 0, AwakeningUtil.AwakeningMax, value => awakened.SetAV(index, (byte)value)));
        else if (Format <= 2 && index == 5)
            cells.Add(FormBuilder.Info($"ev.{id}", $"{name} EV", $"{pk.GetEV(index)}"));
        else
            cells.Add(form.Int($"ev.{id}", $"{name} EV", pk.GetEV(index), 0, pk.MaxEV, value => pk.SetEV(index, (int)value)));
        if (pk is IGanbaru ganbaru)
        {
            var max = ganbaru.GetMax(pk, index);
            cells.Add(form.Int($"gv.{id}", $"{name} GV", ganbaru.GetGV(index), 0, GanbaruExtensions.TrueMax,
                value => ganbaru.SetGV(index, (byte)value), mark: ganbaru.GetGV(index) > max ? $"Over {max}" : null));
        }
        return new FormRow(name, cells);
    }

    private void SetHiddenPower(int type)
    {
        Span<int> ivs = stackalloc int[6];
        _pk.GetIVs(ivs);
        HiddenPower.SetIVs(type, ivs, _pk.Context);
        _pk.SetIVs(ivs);
    }

    private void AddStatActions(FormBuilder form, List<FormAction> actions)
    {
        actions.Add(form.Action("maxIvs", "Best IVs", () => SetAllIvs(_pk.MaxIV)));
        if (_pk is IAwakened awakened)
        {
            actions.Add(form.Action("maxAvs", "Best AVs", () => awakened.SetSuggestedAwakenedValues(_pk)));
            actions.Add(form.Action("randomAvs", "Random AVs", () => awakened.AwakeningSetRandom()));
            actions.Add(form.Action("clearAvs", "Lowest AVs", awakened.AwakeningMinimum));
        }
        else
        {
            actions.Add(form.Action("maxEvs", "Best EVs", () => SetEvs(evs => EffortValues.SetMax(evs, _pk))));
            actions.Add(form.Action("randomEvs", "Random EVs", () => SetEvs(evs => EffortValues.SetRandom(evs, Format))));
            actions.Add(form.Action("clearEvs", "No EVs", () => SetEvs(evs => evs.Clear())));
        }
        actions.Add(form.Action("randomIvs", "Random IVs", RandomizeIvs));
        actions.Add(form.Action("clearIvs", "No IVs", () => SetAllIvs(0)));
        if (_pk is IGanbaru ganbaru)
        {
            actions.Add(form.Action("maxGvs", "Best GVs", () => ganbaru.SetSuggestedGanbaruValues(_pk)));
            actions.Add(form.Action("clearGvs", "No GVs", ganbaru.ClearGanbaruValues));
        }
    }

    private void SetEvs(Action<Span<int>> fill)
    {
        Span<int> evs = stackalloc int[6];
        fill(evs);
        _pk.SetEVs(evs);
    }

    private void SetAllIvs(int value)
    {
        Span<int> ivs = stackalloc int[6];
        ivs.Fill(value);
        _pk.SetIVs(ivs);
    }

    /// <summary>Keeps the number of perfect IVs that this kind of encounter always has.</summary>
    private void RandomizeIvs()
    {
        switch (Legality.EncounterMatch)
        {
            case IFlawlessIVCount { FlawlessIVCount: not 0 } fixedCount:
                _pk.SetRandomIVs(fixedCount.FlawlessIVCount);
                break;
            case IFixedIVSet { IVs: { IsSpecified: true } ivs }:
                _pk.SetRandomIVs(ivs);
                break;
            case IFlawlessIVCountConditional conditional when conditional.GetFlawlessIVCount(_pk) is { Max: not 0 } range:
                _pk.SetRandomIVs(Util.Rand.Next(range.Min, range.Max + 1));
                break;
            default:
                _pk.SetRandomIVs();
                break;
        }
    }

    private void AddBattleGimmicks(FormBuilder form)
    {
        List<FormField> fields = [];
        if (_pk is IDynamaxLevel dynamax)
            fields.Add(form.Int("dynamaxLevel", "Dynamax level", dynamax.DynamaxLevel, 0, 10, level => dynamax.DynamaxLevel = (byte)level));
        if (_pk is IGigantamax gigantamax)
            fields.Add(form.Bool("gigantamax", "Can Gigantamax", gigantamax.CanGigantamax, value => gigantamax.CanGigantamax = value));
        if (_pk is ITeraType tera)
        {
            var names = GameInfo.Strings.types;
            List<ComboItem> types = [.. Util.GetCBList(names.AsSpan(0, TeraTypeUtil.StellarTypeDisplayStringIndex))];
            types.Add(new ComboItem(names[TeraTypeUtil.StellarTypeDisplayStringIndex], TeraTypeUtil.Stellar));
            fields.Add(form.Choice("teraOriginal", "Tera type", (int)tera.TeraTypeOriginal, types, type => tera.TeraTypeOriginal = (MoveType)type));
            List<ComboItem> overrides = [new ComboItem("Not changed", TeraTypeUtil.OverrideNone), .. types];
            fields.Add(form.Choice("teraOverride", "Changed Tera type", (int)tera.TeraTypeOverride, overrides, type => tera.TeraTypeOverride = (MoveType)type));
        }
        if (_pk is IAlpha alpha)
            fields.Add(form.Bool("alpha", "Alpha", alpha.IsAlpha, value => alpha.IsAlpha = value));
        if (_pk is INoble noble)
            fields.Add(form.Bool("noble", "Noble", noble.IsNoble, value => noble.IsNoble = value));
        if (fields.Count > 0)
            form.Section("", [.. fields]);
    }

    /// <summary>Most boxes have no room for a status condition, and PKHeX does not know where some games store it.</summary>
    private bool KeepsStatus => _pk is not (CK3 or XK3 or SK2 or RK4) && (_pk is PK1 || _at.Area == SlotAccess.Party || (Save.SIZE_BOXSLOT >= _pk.SIZE_PARTY && _pk is not PK2));

    private void AddStatus(FormBuilder form)
    {
        var status = (StatusCondition)_pk.Status_Condition;
        // The type is not the stored number, so values other than these stay as they are.
        List<ComboItem> items =
        [
            new("None", 0), new("Asleep", (int)StatusCondition.Sleep1), new("Poisoned", (int)StatusCondition.Poison),
            new("Burned", (int)StatusCondition.Burn), new("Frozen", (int)StatusCondition.Freeze), new("Paralyzed", (int)StatusCondition.Paralysis),
        ];
        if (Format >= 3)
            items.Add(new ComboItem("Badly poisoned", (int)StatusCondition.PoisonBad));
        for (var turns = StatusCondition.Sleep2; turns <= StatusCondition.Sleep7; turns++)
            items.Add(new ComboItem($"Asleep for {(int)turns} turns", (int)turns));
        form.Section("", form.Choice("status", "Status", (int)status, items, value => _pk.Status_Condition = value));
    }
}
