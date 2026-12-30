using System.Diagnostics.CodeAnalysis;
using PKHeX.Core;

namespace PkhexBridge;

internal sealed partial class PokemonEditor
{
    private void AddCosmetic(FormBuilder form)
    {
        AddMarkings(form);
        if (_pk is IContestStats contest)
            AddContest(form, contest);
        if (_pk is IScaledSize or IScaledSize3)
            AddSize(form);
        if (_pk is G4PKM pk4)
        {
            AddShinyLeaves(form, pk4);
        }
        if (_pk is PK5 pk5)
            form.Section("", form.Int("pokeStarFame", "Pokéstar Studios fame", pk5.PokeStarFame, 0, byte.MaxValue, fame => pk5.PokeStarFame = (byte)fame));
        if (_pk is PB7 pb7)
        {
            form.Section("Partner",
                form.Int("spirit", "Spirit", pb7.Spirit, 0, byte.MaxValue, value => pb7.Spirit = (byte)value, disabled: !pb7.IsStarter),
                form.Int("mood", "Mood", pb7.Mood, 0, byte.MaxValue, value => pb7.Mood = (byte)value, disabled: !pb7.IsStarter),
                form.Date("receivedDate", "Received on", pb7.ReceivedDate, date => pb7.ReceivedDate = date),
                form.Int("receivedHour", "Hour", pb7.ReceivedHour, 0, 23, value => pb7.ReceivedHour = (byte)value),
                form.Int("receivedMinute", "Minute", pb7.ReceivedMinute, 0, 59, value => pb7.ReceivedMinute = (byte)value),
                form.Int("receivedSecond", "Second", pb7.ReceivedSecond, 0, 59, value => pb7.ReceivedSecond = (byte)value));
        }
    }

    private void AddMarkings(FormBuilder form)
    {
        // Generation 3 has them in another order.
        ReadOnlySpan<string> names = Format == 3
            ? ["Circle", "Square", "Triangle", "Heart"]
            : ["Circle", "Triangle", "Square", "Heart", "Star", "Diamond"];
        var section = form.Section("Markings");
        for (var i = 0; i < names.Length; i++)
        {
            var index = i;
            if (_pk is IAppliedMarkings<MarkingColor> colors)
                section.Fields.Add(form.Choice($"marking{i}", names[i], (int)colors.GetMarking(i), FormBuilder.Items("None", "Blue", "Pink"), color => colors.SetMarking(index, (MarkingColor)color)));
            else if (_pk is IAppliedMarkings<bool> marks && i < marks.MarkingCount)
                section.Fields.Add(form.Bool($"marking{i}", names[i], marks.GetMarking(i), value => marks.SetMarking(index, value)));
        }
        if (_pk is IAppliedMarkings { MarkingCount: 6 })
            section.Actions.Add(form.Action("markIvs", "Mark the best IVs", () => _pk.SetMarkings()));
        if (_pk is IFavorite favorite)
            section.Fields.Add(form.Bool("favorite", "Favorite", favorite.IsFavorite, value => favorite.IsFavorite = value));
    }

    private void AddContest(FormBuilder form, IContestStats contest)
    {
        FormField Stat(string id, string name, byte value, Action<byte> set) => form.Int(id, name, value, 0, byte.MaxValue, number => set((byte)number));
        form.Section("Contest",
            Stat("cool", "Cool", contest.ContestCool, value => contest.ContestCool = value),
            Stat("beauty", "Beauty", contest.ContestBeauty, value => contest.ContestBeauty = value),
            Stat("cute", "Cute", contest.ContestCute, value => contest.ContestCute = value),
            Stat("smart", Format <= 5 ? "Smart" : "Clever", contest.ContestSmart, value => contest.ContestSmart = value),
            Stat("tough", "Tough", contest.ContestTough, value => contest.ContestTough = value),
            Stat("sheen", "Sheen", contest.ContestSheen, value => contest.ContestSheen = value));
    }

    private void AddSize(FormBuilder form)
    {
        var fields = form.Section("Size").Fields;
        if (_pk is IScaledSize size)
        {
            fields.Add(form.Int("height", "Height", size.HeightScalar, 0, byte.MaxValue, value =>
            {
                size.HeightScalar = (byte)value;
                if (_pk is PA8 pa8)
                    pa8.Scale = pa8.HeightScalar; // always the same in Legends: Arceus
            }, $"{PokeSizeUtil.GetSizeRating(size.HeightScalar)}"));
            fields.Add(form.Int("weight", "Weight", size.WeightScalar, 0, byte.MaxValue, value => size.WeightScalar = (byte)value, $"{PokeSizeUtil.GetSizeRating(size.WeightScalar)}"));
        }
        if (_pk is IScaledSize3 scale and not PA8)
        {
            var rating = _pk is PK9 ? $"{PokeSizeDetailedUtil.GetSizeRating(scale.Scale)}" : $"{PokeSizeUtil.GetSizeRating(scale.Scale)}";
            fields.Add(form.Int("scale", "Scale", scale.Scale, 0, byte.MaxValue, value => scale.Scale = (byte)value, rating));
        }
        if (_pk is IScaledSizeValue absolute)
        {
            fields.Add(FormBuilder.Info("heightAbsolute", "Height in the game", $"{absolute.HeightAbsolute:0.##}"));
            fields.Add(FormBuilder.Info("weightAbsolute", "Weight in the game", $"{absolute.WeightAbsolute:0.##}"));
        }
        if (_pk is ICombatPower power)
            fields.Add(FormBuilder.Info("cp", "CP", $"{power.Stat_CP}"));
    }

    private void AddShinyLeaves(FormBuilder form, G4PKM pk)
    {
        const int allLeaves = 0b1_1111, crown = 1 << 5;
        var section = form.Section("Shiny leaves");
        for (var i = 0; i < 5; i++)
        {
            var leaf = 1 << i;
            section.Fields.Add(form.Bool($"leaf{i}", $"Leaf {i + 1}", (pk.ShinyLeaf & leaf) != 0,
                value => pk.ShinyLeaf = value ? pk.ShinyLeaf | leaf : pk.ShinyLeaf & ~(leaf | crown)));
        }
        // Boxes do not keep this.
        if (Save is SAV4HGSS && _at.Area == SlotAccess.Party)
            form.Section("Walking with you", form.Int("mood", "Mood", pk.WalkingMood, sbyte.MinValue, sbyte.MaxValue, value => pk.WalkingMood = (sbyte)value));
        // The crown is made of the five leaves.
        section.Fields.Add(form.Bool("leafCrown", "Crown", (pk.ShinyLeaf & crown) != 0,
            value => pk.ShinyLeaf = value ? pk.ShinyLeaf | crown : pk.ShinyLeaf & ~crown, disabled: (pk.ShinyLeaf & allLeaves) != allLeaves));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The project keeps all of PKHeX.Core.")]
    private void AddRibbons(FormBuilder form)
    {
        var names = GameInfo.Strings.Ribbons;
        var ribbons = RibbonInfo.GetRibbonInfo(_pk);
        var problems = GetRibbonProblems();

        var actions = form.Section();
        if (_pk is IRibbonSetAffixed affixed)
            actions.Fields.Add(form.Choice("affixed", "Shown ribbon or mark", affixed.AffixedRibbon, "ribbons", ribbon => affixed.AffixedRibbon = (sbyte)ribbon));
        actions.Actions.Add(form.Action("ribbonsLegal", "All legal ones", () =>
        {
            RibbonApplicator.RemoveAllValidRibbons(_pk);
            RibbonApplicator.SetAllValidRibbons(_pk);
        }));
        actions.Actions.Add(form.Action("ribbonsFix", "Fix only the wrong ones", () => RibbonApplicator.FixInvalidRibbons(RibbonArguments)));
        actions.Actions.Add(form.Action("ribbonsClear", "None", () =>
        {
            foreach (var ribbon in ribbons)
                SetRibbon(ribbon, 0);
            if (_pk is IRibbonSetAffixed set)
                set.AffixedRibbon = AffixedRibbon.None;
        }));

        var fields = form.Section("Ribbons").Fields;
        foreach (var ribbon in ribbons.OrderBy(ribbon => names.GetName(ribbon.Name), StringComparer.Ordinal))
        {
            var (name, mark) = (names.GetName(ribbon.Name), problems.GetValueOrDefault(ribbon.Name));
            fields.Add(ribbon.Type is RibbonValueType.Boolean
                ? form.Bool(ribbon.Name, name, ribbon.HasRibbon, value => SetRibbon(ribbon, value ? 1 : 0), mark)
                : form.Int(ribbon.Name, name, ribbon.RibbonCount, 0, ribbon.MaxCount, count => SetRibbon(ribbon, (int)count), mark: mark));
        }
    }

    private RibbonVerifierArguments RibbonArguments => new(_pk, Legality.EncounterMatch, Legality.Info.EvoChainsAllGens);

    private Dictionary<string, string> GetRibbonProblems()
    {
        Span<RibbonResult> results = stackalloc RibbonResult[RibbonVerifier.MaxRibbonCount];
        var count = RibbonVerifier.GetRibbonResults(RibbonArguments, results);
        var problems = new Dictionary<string, string>();
        foreach (var result in results[..count])
            problems[result.PropertyName] = result.IsMissing ? "Missing" : Illegal;
        return problems;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The project keeps all of PKHeX.Core.")]
    private void SetRibbon(RibbonInfo ribbon, int value) =>
        ReflectUtil.SetValue(_pk, ribbon.Name, ribbon.Type is RibbonValueType.Boolean ? value != 0 : (byte)value);

    private void AddMemories(FormBuilder form)
    {
        if (_pk.IsEgg)
        {
            form.Lines("", ["An egg has no memories yet."]);
            return;
        }
        // Pokémon caught in these games lose their memories when they are stored.
        if (_pk is ITrainerMemories memories && _pk is not (PB8 { BDSP: true } or PA8 { LA: true }))
        {
            var hasHandler = _pk.HandlingTrainerName.Length > 0;
            // Trainers of earlier games have no memories.
            if (_pk.Generation >= 6)
            {
                AddMemory(form, "ot", $"With {_pk.OriginalTrainerName} (original trainer)", _pk.OriginalTrainerName, _pk.Generation,
                    new Memory(memories.OriginalTrainerMemory, memories.OriginalTrainerMemoryVariable, memories.OriginalTrainerMemoryIntensity, memories.OriginalTrainerMemoryFeeling),
                    memory => (memories.OriginalTrainerMemory, memories.OriginalTrainerMemoryVariable, memories.OriginalTrainerMemoryIntensity, memories.OriginalTrainerMemoryFeeling, _handlerChanged) = (memory.Id, memory.Variable, memory.Intensity, memory.Feeling, true));
            }
            // Pokémon that came to generation 7 always have the same memory.
            if (hasHandler && !(_pk is PK7 && _pk.Generation < 7))
            {
                AddMemory(form, "ht", $"With {_pk.HandlingTrainerName}", _pk.HandlingTrainerName, Format,
                    new Memory(memories.HandlingTrainerMemory, memories.HandlingTrainerMemoryVariable, memories.HandlingTrainerMemoryIntensity, memories.HandlingTrainerMemoryFeeling),
                    memory => (memories.HandlingTrainerMemory, memories.HandlingTrainerMemoryVariable, memories.HandlingTrainerMemoryIntensity, memories.HandlingTrainerMemoryFeeling, _handlerChanged) = (memory.Id, memory.Variable, memory.Intensity, memory.Feeling, true));
            }
        }
        FormField Byte(string id, string label, uint value, Action<byte> set) => form.Int(id, label, value, 0, byte.MaxValue, number => set((byte)number));
        var care = form.Section("Care").Fields;
        if (_pk is IAffection affection && Format <= 7)
        {
            care.Add(Byte("otAffection", "Affection for the original trainer", affection.OriginalTrainerAffection, value => affection.OriginalTrainerAffection = value));
            care.Add(Byte("htAffection", "Affection for the latest other trainer", affection.HandlingTrainerAffection, value => affection.HandlingTrainerAffection = value));
        }
        if (_pk is IFullnessEnjoyment enjoyment)
        {
            care.Add(Byte("fullness", "Fullness", enjoyment.Fullness, value => enjoyment.Fullness = value));
            care.Add(Byte("enjoyment", "Enjoyment", enjoyment.Enjoyment, value => enjoyment.Enjoyment = value));
        }
        if (_pk is ISociability sociability)
            care.Add(Byte("sociability", "Sociability", sociability.Sociability, value => sociability.Sociability = value));
        if (_pk is IGeoTrack places)
            AddPlaces(form, places);
    }

    private readonly record struct Memory(byte Id, ushort Variable, byte Intensity, byte Feeling);

    private void AddMemory(FormBuilder form, string id, string title, string trainer, int generation, Memory memory, Action<Memory> set)
    {
        var section = form.Section(title,
            form.Choice($"{id}Memory", "Memory", memory.Id, "memories", value => set(value == 0 ? default : memory with { Id = (byte)value, Variable = 0 })));
        if (memory.Id == 0)
            return;

        var strings = Lists.Memory;
        var type = Memories.GetMemoryArgType(memory.Id, generation);
        var arguments = Lists.MemoryArguments(type, generation);
        var argument = "";
        if (type != MemoryArgType.None)
        {
            var label = type switch
            {
                MemoryArgType.Species => "Species",
                MemoryArgType.Move => "Move",
                MemoryArgType.Item => "Item",
                _ => "Place",
            };
            var field = form.Choice($"{id}Variable", label, memory.Variable, arguments, value => set(memory with { Variable = (ushort)value }));
            section.Fields.Add(field);
            argument = field.Display ?? "";
        }
        var qualities = FormBuilder.Items([strings.None[0].Text is { Length: > 0 } none ? none : "None", .. strings.GetMemoryQualities()[1..]]);
        var feelings = FormBuilder.Items(strings.GetMemoryFeelings(generation).ToArray());
        var quality = form.Choice($"{id}Intensity", "How well", memory.Intensity, qualities, value => set(memory with { Intensity = (byte)value }));
        var feeling = form.Choice($"{id}Feeling", "Feeling", memory.Feeling, feelings, value => set(memory with { Feeling = (byte)value }));
        section.Fields.AddRange([quality, feeling]);
        var texts = GameInfo.Strings.memories;
        var text = memory.Id < texts.Length ? texts[memory.Id] : $"{memory.Id}";
        section.Fields.Add(FormBuilder.Info($"{id}Text", "In words", string.Format(text, _pk.Nickname, trainer, argument, feeling.Display, quality.Display)));
    }

    private void AddPlaces(FormBuilder form, IGeoTrack geo)
    {
        (byte Country, byte Region)[] places =
        [
            (geo.Geo1_Country, geo.Geo1_Region), (geo.Geo2_Country, geo.Geo2_Region), (geo.Geo3_Country, geo.Geo3_Region),
            (geo.Geo4_Country, geo.Geo4_Region), (geo.Geo5_Country, geo.Geo5_Region),
        ];
        void Set(int index, int country, int region)
        {
            var (c, r) = ((byte)country, (byte)region);
            _handlerChanged = true;
            switch (index)
            {
                case 0: (geo.Geo1_Country, geo.Geo1_Region) = (c, r); break;
                case 1: (geo.Geo2_Country, geo.Geo2_Region) = (c, r); break;
                case 2: (geo.Geo3_Country, geo.Geo3_Region) = (c, r); break;
                case 3: (geo.Geo4_Country, geo.Geo4_Region) = (c, r); break;
                default: (geo.Geo5_Country, geo.Geo5_Region) = (c, r); break;
            }
        }
        var section = form.Section("Where it has been");
        for (var i = 0; i < places.Length; i++)
        {
            var (index, country, region) = (i, places[i].Country, places[i].Region);
            if (i > 0 && places[i - 1].Country == 0 && country == 0)
                break; // the games do not allow gaps
            section.Fields.Add(form.Choice($"country{i}", $"Country {i + 1}", country, "countries", value => Set(index, value, 0)));
            if (country != 0)
                section.Fields.Add(form.Choice($"region{i}", $"Region {i + 1}", region, Lists.Regions(country), value => Set(index, country, value)));
        }
        section.Actions.Add(form.Action("clearPlaces", "Clear", () =>
        {
            for (var i = 0; i < places.Length; i++)
                Set(i, 0, 0);
        }));
    }

    private void AddTraining(FormBuilder form)
    {
        var training = (ISuperTrainRegimen)_pk;
        var pk6 = _pk as PK6;
        var secret = form.Section("Secret Super Training",
            form.Bool("secretUnlocked", "Unlocked", training.SecretSuperTrainingUnlocked, value =>
            {
                training.SecretSuperTrainingUnlocked = value;
                if (value)
                    return;
                training.SuperTrainSupremelyTrained = false;
                for (var i = 0; i < SuperTrainRegimenExtensions.CountRegimen; i++)
                {
                    if (IsSecret(i))
                        training.SetRegimenState(i, false);
                }
            }),
            form.Bool("secretComplete", "Completed", training.SuperTrainSupremelyTrained, value => training.SuperTrainSupremelyTrained = value,
                disabled: !training.SecretSuperTrainingUnlocked));
        if (pk6 is not null)
        {
            var bags = GameInfo.Strings.trainingbags;
            secret.Fields.Add(form.Choice("bag", "Training bag", pk6.TrainingBag, FormBuilder.Items(["None", .. bags.Skip(1)]), bag => pk6.TrainingBag = (byte)bag));
            secret.Fields.Add(form.Int("bagHits", "Hits left on the bag", pk6.TrainingBagHits, 0, byte.MaxValue, hits => pk6.TrainingBagHits = (byte)hits));
        }
        secret.Actions.Add(form.Action("trainingAll", "Complete everything", () =>
        {
            training.SecretSuperTrainingUnlocked = training.SuperTrainSupremelyTrained = true;
            for (var i = 0; i < SuperTrainRegimenExtensions.CountRegimen; i++)
                training.SetRegimenState(i, true);
        }));
        secret.Actions.Add(form.Action("trainingClear", "None", () =>
        {
            training.SecretSuperTrainingUnlocked = training.SuperTrainSupremelyTrained = false;
            for (var i = 0; i < SuperTrainRegimenExtensions.CountRegimen; i++)
                training.SetRegimenState(i, false);
            for (var i = 0; i < SuperTrainRegimenExtensions.CountRegimenDistribution; i++)
                training.SetRegimenStateDistribution(i, false);
        }));

        var regular = form.Section("Regimens").Fields;
        for (var i = 0; i < SuperTrainRegimenExtensions.CountRegimen; i++)
        {
            var index = i;
            regular.Add(form.Bool($"regimen{i}", SuperTrainRegimenExtensions.GetRegimenName(i), training.GetRegimenState(i),
                value => training.SetRegimenState(index, value), disabled: IsSecret(i) && !training.SecretSuperTrainingUnlocked));
        }
        var distributed = form.Section("Special regimens").Fields;
        for (var i = 0; i < SuperTrainRegimenExtensions.CountRegimenDistribution; i++)
        {
            var index = i;
            distributed.Add(form.Bool($"special{i}", SuperTrainRegimenExtensions.GetRegimenNameDistribution(i), training.GetRegimenStateDistribution(i),
                value => training.SetRegimenStateDistribution(index, value)));
        }
    }

    /// <summary>Regimens from level 4 on have to be unlocked. Their names end in, for example, "4_1".</summary>
    private static bool IsSecret(int regimen) => SuperTrainRegimenExtensions.GetRegimenName(regimen).FirstOrDefault(char.IsAsciiDigit) >= '4';
}
