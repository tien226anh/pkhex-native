using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>
/// Looks for a legal version of a Pokémon that changes as little as possible. PKHeX's suggestions come first. If they are
/// not enough, the Pokémon is made again from a real way to get it, and then gets back what it had.
/// </summary>
/// <param name="slot">Where the Pokémon is.</param>
/// <param name="limit">When to stop, with or without a result.</param>
internal sealed class Legalizer(SaveFile save, StorageSlotType slot, TimeSpan limit)
{
    /// <summary>How long to look for something better than what was found already.</summary>
    private static readonly TimeSpan Improving = TimeSpan.FromSeconds(1.5);

    /// <summary>
    /// How long PKHeX may take to make one Pokémon. It tries random numbers until all conditions are met, which never
    /// ends if that is impossible, and it cannot be interrupted.
    /// </summary>
    private static readonly TimeSpan Making = TimeSpan.FromMilliseconds(500);

    /// <summary>How many of those that did not end may go on in the background. After that, there are no conditions any more.</summary>
    private const int MostStuck = 2;
    private static int _stuck;

    /// <summary>What a Pokémon can lose and still count as the same. The place and the ball always may change.</summary>
    private const int Perfect = 40;

    private readonly Stopwatch _time = Stopwatch.StartNew();

    /// <summary>Kinds of encounters and conditions that did not end.</summary>
    private readonly HashSet<(Type, int)> _hopeless = [];

    /// <summary>What is left of the problems after <see cref="Find"/> has found nothing.</summary>
    public string? Problem { get; private set; }

    /// <summary>The best legal version, or null.</summary>
    public PKM? Find(PKM pk)
    {
        var mended = pk.Clone();
        if (Suggestions.Try(() => Mend(mended, null) ? mended : null) is not null)
            return mended;
        // The Pokémon as it is, so that the message fits what is on screen.
        Problem = GetProblem(Analyze(mended)) ?? GetProblem(Analyze(pk));
        if (pk.IsEgg)
            return null;

        PKM? best = null;
        var lowest = int.MaxValue;
        HashSet<(IEncounterable, bool)> tried = [];
        foreach (var (encounter, version, keepMoves) in GetEncounters(pk))
        {
            if (IsOver(best is not null))
                break;
            if (!tried.Add((encounter, keepMoves)))
                continue;
            if (Remake(pk, encounter, version, keepMoves) is not { } made)
                continue;
            var loss = GetLoss(pk, made);
            if (loss < lowest)
                (best, lowest) = (made, loss);
            if (lowest <= Perfect)
                break;
        }
        return best;
    }

    private bool IsOver(bool found) => _time.Elapsed >= (found && Improving < limit ? Improving : limit);

    private LegalityAnalysis Analyze(PKM pk) => new(pk, save.Personal, slot);

    /// <summary>The first problem in a report.</summary>
    public static string? GetProblem(LegalityAnalysis legality)
    {
        const string invalid = "Invalid: ";
        if (legality.Valid)
            return null;
        var line = legality.Report().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
        return line?.StartsWith(invalid) == true ? line[invalid.Length..] : line;
    }

    // Step 1: suggestions

    /// <summary>Applies the suggestions for the problems it has. Returns whether it is legal then.</summary>
    /// <param name="original">For a Pokémon that was made again: how it was, because its origin is right already.</param>
    private bool Mend(PKM pk, PKM? original)
    {
        const int rounds = 3;
        for (var round = 0; round < rounds; round++)
        {
            Settle(pk);
            var legality = Analyze(pk);
            if (legality.Valid)
                return true;
            if (_time.Elapsed >= limit)
                return false;
            foreach (var kind in GetProblems(pk, legality))
                Mend(pk, original, legality, kind, round);
        }
        Settle(pk);
        return Analyze(pk).Valid;
    }

    private static HashSet<CheckIdentifier> GetProblems(PKM pk, LegalityAnalysis legality)
    {
        HashSet<CheckIdentifier> kinds = [];
        if (Array.Exists(legality.Info.Moves, move => !move.Valid))
            kinds.Add(CheckIdentifier.CurrentMove);
        if (pk.Format >= 6 && Array.Exists(legality.Info.Relearn, move => !move.Valid))
            kinds.Add(CheckIdentifier.RelearnMove);
        foreach (var check in legality.Results)
        {
            if (!check.Valid)
                kinds.Add(check.Identifier);
        }
        return kinds;
    }

    private void Mend(PKM pk, PKM? original, LegalityAnalysis legality, CheckIdentifier kind, int round)
    {
        switch (kind)
        {
            case CheckIdentifier.CurrentMove:
                MendMoves(pk, legality, round);
                break;
            case CheckIdentifier.RelearnMove:
                pk.SetRelearnMoves(Suggestions.GetRelearnMoves(legality));
                break;
            case CheckIdentifier.Ball:
                pk.Ball = original is not null && round == 0 && original.Ball != 0 ? original.Ball : Suggestions.GetBall(pk, legality);
                break;
            case CheckIdentifier.Encounter or CheckIdentifier.Level or CheckIdentifier.Evolution when original is null:
                Suggestions.GetMet(pk)?.Apply(pk);
                break;
            case CheckIdentifier.Ribbon or CheckIdentifier.RibbonMark:
                Suggestions.FixRibbons(pk, legality);
                break;
            case CheckIdentifier.EVs:
                LowerEvs(pk, clear: round > 0);
                break;
            case CheckIdentifier.HeldItem:
                pk.HeldItem = 0;
                break;
            case CheckIdentifier.Nickname when round > 0:
                pk.ClearNickname();
                break;
            case CheckIdentifier.Misc or CheckIdentifier.Nature when pk.Format >= 8 && pk.StatAlignment != pk.Nature && !pk.StatAlignment.IsMint:
                // Mints only have one name for the five natures that change nothing.
                pk.StatAlignment = pk.StatAlignment.IsFixed ? Nature.Serious : pk.Nature;
                break;
            case CheckIdentifier.GVs when pk is IGanbaru ganbaru:
                for (var i = 0; i < 6; i++)
                    ganbaru.SetGV(i, Math.Min(ganbaru.GetGV(i), ganbaru.GetMax(pk, i)));
                break;
        }
        Suggestions.GetAwakenedValues(pk)?.Invoke(pk);
        Suggestions.GetPlusMoves(pk, legality)?.Invoke(pk);
        if (Suggestions.GetObedience(pk) is { } level)
            ((IObedienceLevel)pk).ObedienceLevel = level;
    }

    /// <summary>Replaces the moves that it cannot have.</summary>
    /// <param name="round">
    /// At first, it keeps the others and how many there are. Some games also want all four, and some moves are only
    /// possible without each other.
    /// </param>
    private void MendMoves(PKM pk, LegalityAnalysis legality, int round)
    {
        var suggested = Suggestions.GetMoves(pk);
        if (suggested[0] == 0)
            return;
        List<ushort> moves = [];
        for (var i = 0; i < 4 && round < 2; i++)
        {
            if (legality.Info.Moves[i].Valid && pk.GetMove(i) is > 0 and var move && !moves.Contains(move))
                moves.Add(move);
        }
        var wanted = round > 0 ? 4 : Enumerable.Range(0, 4).Count(i => pk.GetMove(i) != 0);
        foreach (var move in suggested)
        {
            if (moves.Count < Math.Max(wanted, 1) && move != 0 && !moves.Contains(move))
                moves.Add(move);
        }
        while (moves.Count < 4)
            moves.Add(0);
        Suggestions.SetMoves(pk, moves.ToArray(), save.Personal);
    }

    /// <summary>Takes away what is above the limits, from the lowest ones first, because those matter least.</summary>
    /// <param name="clear">Take away all, because lowering them was not enough.</param>
    private static void LowerEvs(PKM pk, bool clear)
    {
        Span<int> evs = stackalloc int[6];
        if (clear)
        {
            pk.SetEVs(evs);
            return;
        }
        if (pk.Format < 3)
            return;
        pk.GetEVs(evs);
        var most = pk.Format >= 6 ? EffortValues.Max252 : EffortValues.Max255;
        for (var i = 0; i < evs.Length; i++)
            evs[i] = Math.Min(evs[i], most);
        int[] order = [0, 1, 2, 3, 4, 5];
        var values = evs.ToArray();
        Array.Sort(order, (a, b) => values[a].CompareTo(values[b]));
        var over = values.Sum() - EffortValues.Max510;
        foreach (var i in order)
        {
            var less = Math.Clamp(over, 0, evs[i]);
            evs[i] -= less;
            over -= less;
        }
        pk.SetEVs(evs);
    }

    /// <summary>Works out what follows from the rest, as storing it does.</summary>
    private void Settle(PKM pk)
    {
        PokemonEditor.Tidy(pk);
        PokemonEditor.Complete(pk, save);
    }

    // Step 2: ways to get it

    /// <summary>
    /// The ways to get it: with the moves it has, then with any. This game comes first, then others that can reach it.
    /// </summary>
    private IEnumerable<(IEncounterable Encounter, GameVersion Version, bool KeepMoves)> GetEncounters(PKM pk)
    {
        const int most = 400; // for each game
        var versions = GameUtil.GetVersionsWithinRange(pk, pk.Context).Distinct().Where(CanReach)
            .OrderBy(GetDistance).ThenByDescending(version => version.Generation).ToArray();
        ushort[] known = [pk.Move1, pk.Move2, pk.Move3, pk.Move4];
        foreach (var keepMoves in (bool[])[true, false])
        {
            foreach (var version in versions)
            {
                ushort[] moves = keepMoves ? known : [];
                var found = Suggestions.Try(() => EncounterMovesetGenerator
                    .GenerateEncounters(pk.Clone(), save, moves, version)
                    .Where(encounter => encounter is IEncounterConvertible && !HomeTrackerIsMissing(encounter)).Take(most)
                    .OrderBy(encounter => GuessLoss(pk, encounter)).ToArray());
                foreach (var encounter in found ?? [])
                    yield return (encounter, version, keepMoves);
            }
        }

        bool CanReach(GameVersion version) => version.IsValidSavedVersion() && (pk.Format < 8 || version.Context == pk.Context || version == GameVersion.GO);
        int GetDistance(GameVersion version) =>
            version == pk.Version ? 0 : save.Version == version || save.Version.Contains(version) ? 1 : version.Context == pk.Context ? 2 : 3;
    }

    /// <summary>Only Pokémon HOME gives out trackers, so what has to come through it cannot be made here.</summary>
    private bool HomeTrackerIsMissing(IEncounterable encounter) => save.Generation >= 8 && HomeTrackerUtil.IsRequired(encounter, save.Context);

    /// <summary>A guess at how much would change. Making the Pokémon tells for sure, but takes longer.</summary>
    private static int GuessLoss(PKM pk, IEncounterable encounter)
    {
        var distance = 0;
        if (encounter.LevelMin > pk.CurrentLevel)
            distance += 8;
        if (encounter.Shiny.IsValid(pk) is false)
            distance += 8;
        if (encounter is MysteryGift or IFixedTrainer { IsFixedTrainer: true })
            distance += 4; // these have a trainer of their own
        if (encounter.Location != pk.MetLocation)
            distance += 2;
        if (encounter.IsEgg != pk.WasEgg)
            distance++;
        return distance;
    }

    private PKM? Remake(PKM pk, IEncounterable encounter, GameVersion version, bool keepMoves)
    {
        var strict = GetCriteria(pk, encounter);
        EncounterCriteria[] criteria =
        [
            strict,
            strict.WithoutIVs(),
            new() { Shiny = strict.Shiny, Nature = strict.Nature },
            new() { Shiny = strict.Shiny },
            EncounterCriteria.Unrestricted,
        ];
        foreach (var trainer in GetTrainers(pk, version))
        {
            for (var i = 0; i < criteria.Length; i++)
            {
                if (_time.Elapsed >= limit)
                    return null;
                if (Make((IEncounterConvertible)encounter, trainer, criteria[i], i, last: i == criteria.Length - 1) is not { } made)
                    continue;
                foreach (var everything in (bool[])[true, false])
                {
                    if (Suggestions.Try(() => Restore(pk, made, keepMoves, everything)) is { } restored)
                        return restored;
                }
            }
        }
        return null;
    }

    /// <summary>Its own trainer, then the one of the save.</summary>
    private IEnumerable<SimpleTrainerInfo> GetTrainers(PKM pk, GameVersion version)
    {
        var own = new SimpleTrainerInfo(save, version);
        var language = pk is GBPKM ? save.Language : pk.Language;
        if (pk.OriginalTrainerName.Length > 0 && (pk.OriginalTrainerName != save.OT || pk.ID32 != save.ID32 || (language != save.Language && language > 0)))
        {
            yield return own with
            {
                OT = pk.OriginalTrainerName, ID32 = pk.ID32, Gender = (byte)(pk.OriginalTrainerGender & 1), Language = language > 0 ? language : own.Language,
            };
        }
        yield return own;
    }

    /// <summary>What the original has, without what this encounter never gives, because PKHeX would search forever.</summary>
    private static EncounterCriteria GetCriteria(PKM pk, IEncounterable encounter)
    {
        var info = pk.PersonalInfo;
        var ability = pk.Format < 3 || info.AbilityCount < 2 || info is IPersonalAbility12 { IsAbility12Same: true } and not IPersonalAbility12H
            ? AbilityPermission.Any12H
            : PokemonEditor.GetAbilityIndex(pk) switch { 0 => AbilityPermission.OnlyFirst, 1 => AbilityPermission.OnlySecond, _ => AbilityPermission.OnlyHidden };
        if (encounter.Ability != AbilityPermission.Any12H && (encounter.Ability != AbilityPermission.Any12 || ability == AbilityPermission.OnlyHidden))
            ability = AbilityPermission.Any12H;
        var hasGender = info.IsDualGender && pk.Gender < 2 && encounter is not IFixedGender { IsFixedGender: true };
        var criteria = new EncounterCriteria
        {
            Shiny = encounter.Shiny != Shiny.Random ? Shiny.Random : pk.IsShiny ? Shiny.Always : Shiny.Never,
            Gender = hasGender ? (Gender)pk.Gender : Gender.Random,
            Nature = pk.Format >= 3 && pk.Nature.IsFixed ? pk.Nature : Nature.Random,
            Ability = ability,
            Form = (sbyte)pk.Form,
            IV_HP = (sbyte)pk.IV_HP, IV_ATK = (sbyte)pk.IV_ATK, IV_DEF = (sbyte)pk.IV_DEF,
            IV_SPA = (sbyte)pk.IV_SPA, IV_SPD = (sbyte)pk.IV_SPD, IV_SPE = (sbyte)pk.IV_SPE,
        };
        // A new Pokémon has no IVs yet.
        return pk.IVTotal == 0 ? criteria.WithoutIVs() : criteria;
    }

    /// <summary>Makes a Pokémon on a thread of its own, which is left behind if it does not end.</summary>
    private PKM? Make(IEncounterConvertible encounter, SimpleTrainerInfo trainer, EncounterCriteria criteria, int conditions, bool last)
    {
        var kind = (encounter.GetType(), conditions);
        if (_hopeless.Contains(kind) || (!last && Volatile.Read(ref _stuck) >= MostStuck))
            return null;
        PKM? made = null;
        var thread = new Thread(() =>
        {
            try
            {
                made = encounter.ConvertToPKM(trainer, criteria);
            }
            catch (Exception)
            {
                // Some encounters cannot be made with some conditions, or for some trainers.
            }
        }) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
        thread.Start();
        var left = limit - _time.Elapsed;
        if (thread.Join(left < Making ? (left > TimeSpan.Zero ? left : TimeSpan.Zero) : Making))
            return made;
        _hopeless.Add(kind);
        Interlocked.Increment(ref _stuck);
        new Thread(() =>
        {
            thread.Join();
            Interlocked.Decrement(ref _stuck);
        }) { IsBackground = true }.Start();
        return null;
    }

    // Step 3: what it had

    /// <summary>Gives a new Pokémon what the original had. Null if it is not legal then.</summary>
    /// <param name="everything">Also what matters less, such as ribbons.</param>
    private PKM? Restore(PKM original, PKM made, bool keepMoves, bool everything)
    {
        if (EntityConverter.ConvertToType(made.Clone(), save.PKMType, out _)?.Clone() is not { } pk)
            return null;
        if (save is ILangDeviantSave game && pk is GBPKM old && old.Japanese != game.Japanese)
            return null;
        if (pk is IHomeTrack { HasTracker: true })
            return null;
        if (pk.IsEgg)
            pk.ForceHatchPKM(save);
        Evolve(original, pk);

        for (var i = 0; i < 6; i++)
            pk.SetEV(i, original.GetEV(i));
        if (pk is IAwakened awakened && original is IAwakened trained)
        {
            for (var i = 0; i < 6; i++)
                awakened.SetAV(i, trained.GetAV(i));
        }
        if (pk is IGanbaru ganbaru && original is IGanbaru effort)
        {
            for (var i = 0; i < 6; i++)
                ganbaru.SetGV(i, effort.GetGV(i));
        }
        if (original is not GBPKM && original.IsNicknamed)
            (pk.Nickname, pk.IsNicknamed) = (original.Nickname, true);
        else if (original is GBPKM named && SpeciesName.IsNicknamedAnyLanguage(named.Species, named.Nickname, named.Context))
            pk.Nickname = original.Nickname;
        pk.HeldItem = original.HeldItem;
        if (pk.Format >= 8)
            pk.StatAlignment = original.StatAlignment == original.Nature ? pk.Nature : original.StatAlignment;
        if (keepMoves && original.Move1 != 0)
        {
            Suggestions.SetMoves(pk, [original.Move1, original.Move2, original.Move3, original.Move4], save.Personal);
            (pk.Move1_PPUps, pk.Move2_PPUps, pk.Move3_PPUps, pk.Move4_PPUps) = (original.Move1_PPUps, original.Move2_PPUps, original.Move3_PPUps, original.Move4_PPUps);
            pk.HealPP();
        }
        if (pk is IMoveShop8Mastery shop)
            shop.SetMoveShopFlags(pk);
        if (pk is PB7 partner)
            partner.ResetSpiritMood();
        if (everything)
            RestoreDetails(original, pk);
        save.AdaptToSaveFile(pk);
        if (everything && pk.Format >= 2 && pk.CurrentHandler == 0)
            pk.OriginalTrainerFriendship = Math.Max(pk.OriginalTrainerFriendship, original.CurrentFriendship);
        return Mend(pk, original) && pk is not IHomeTrack { HasTracker: true } ? pk : null;
    }

    private static void Evolve(PKM original, PKM pk)
    {
        var level = Math.Max(pk.CurrentLevel, original.CurrentLevel);
        if (pk.Species != original.Species || pk.Form != original.Form)
        {
            var ability = pk.Format >= 3 ? PokemonEditor.GetAbilityIndex(pk) : 0;
            var evolves = pk.Species != original.Species;
            (pk.Species, pk.Form) = (original.Species, original.Form);
            pk.Gender = pk.GetSaneGender();
            if (pk is IFormArgument && original is IFormArgument argument)
                pk.ChangeFormArgument(argument.FormArgument);
            if (pk.Format >= 3)
                pk.RefreshAbility(Math.Min(ability, pk.PersonalInfo.AbilityCount - 1));
            if (!pk.IsNicknamed || pk is GBPKM)
                pk.ClearNickname();
            if (evolves)
                level = Math.Max(level, EncounterSuggestion.GetLowestLevel(pk, Math.Max((byte)1, pk.CurrentLevel)));
        }
        pk.CurrentLevel = Math.Min(level, (byte)Experience.MaxLevel);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The project keeps all of PKHeX.Core.")]
    private static void RestoreDetails(PKM original, PKM pk)
    {
        (pk.PokerusStrain, pk.PokerusDays) = (original.PokerusStrain, original.PokerusDays);
        if (pk is IAppliedMarkings<bool> marks && original is IAppliedMarkings<bool> marked)
        {
            for (var i = 0; i < marks.MarkingCount; i++)
                marks.SetMarking(i, marked.GetMarking(i));
        }
        if (pk is IAppliedMarkings<MarkingColor> colors && original is IAppliedMarkings<MarkingColor> colored)
        {
            for (var i = 0; i < colors.MarkingCount; i++)
                colors.SetMarking(i, colored.GetMarking(i));
        }
        if (pk is IContestStats contest && original is IContestStats shown)
            (contest.ContestCool, contest.ContestBeauty, contest.ContestCute, contest.ContestSmart, contest.ContestTough, contest.ContestSheen) =
                (shown.ContestCool, shown.ContestBeauty, shown.ContestCute, shown.ContestSmart, shown.ContestTough, shown.ContestSheen);
        if (pk is IHyperTrain hyper && original is IHyperTrain wasHyper)
            hyper.HyperTrainFlags = wasHyper.HyperTrainFlags;
        if (pk is IDynamaxLevel dynamax && original is IDynamaxLevel wasDynamax)
            dynamax.DynamaxLevel = wasDynamax.DynamaxLevel;
        if (pk is ITeraType tera && original is ITeraType wasTera)
            tera.SetTeraType(wasTera.TeraType);
        if (pk is IFavorite favorite && original is IFavorite wasFavorite)
            favorite.IsFavorite = wasFavorite.IsFavorite;
        // Those that it cannot have go again.
        foreach (var ribbon in Changes.GetRibbons(original))
        {
            if (ribbon.HasRibbon)
                ReflectUtil.SetValue(pk, ribbon.Name, true);
            else if (ribbon.RibbonCount > 0)
                ReflectUtil.SetValue(pk, ribbon.Name, ribbon.RibbonCount);
        }
    }

    // Step 4: what was lost

    /// <summary>How much the user would miss. 0 means nothing.</summary>
    private static int GetLoss(PKM original, PKM pk)
    {
        var loss = 0;
        if (pk.IsShiny != original.IsShiny)
            loss += 1000;
        if (pk.OriginalTrainerName != original.OriginalTrainerName || pk.ID32 != original.ID32)
            loss += 500;
        loss += 200 * Changes.GetLostMoves(original, pk).Count;
        if (pk.IsNicknamed != original.IsNicknamed)
            loss += 200;
        if (pk.CurrentLevel != original.CurrentLevel)
            loss += 150;
        if (pk.Format >= 3 && pk.Nature != original.Nature)
            loss += pk.Format >= 8 && pk.StatAlignment == original.StatAlignment ? 50 : 100;
        if (pk.Gender != original.Gender)
            loss += 90;
        if (pk.Ability != original.Ability)
            loss += 80;
        var ivs = 0;
        for (var i = 0; i < 6; i++)
            ivs += Math.Abs(pk.GetIV(i) - original.GetIV(i));
        if (ivs > 0)
            loss += 45 + (ivs / 4);
        for (var i = 0; i < 6; i++)
        {
            if (pk.GetEV(i) == original.GetEV(i))
                continue;
            loss += 50;
            break;
        }
        if (pk.HeldItem != original.HeldItem)
            loss += 50;
        if (pk.Ball != original.Ball)
            loss += 5;
        if (pk.Version != original.Version)
            loss += 5;
        if (pk.MetLocation != original.MetLocation)
            loss += 5;
        return loss;
    }
}
