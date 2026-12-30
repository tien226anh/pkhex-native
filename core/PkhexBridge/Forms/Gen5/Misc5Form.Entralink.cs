using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Entralink with its missions and the forest where Pokémon from the Dream World wait.</summary>
internal sealed partial class Misc5Form
{
    private const int MaxLevel = 999;

    private void AddEntralink(FormBuilder form)
    {
        var entralink = save.Entralink;
        form.Section("White Forest", AddLevel("white", entralink.WhiteForestLevel, level => entralink.WhiteForestLevel = level,
            () => _b2w2!.Festa.WhiteEXP, points => _b2w2!.Festa.WhiteEXP = points));
        form.Section("Black City", AddLevel("black", entralink.BlackCityLevel, level => entralink.BlackCityLevel = level,
            () => _b2w2!.Festa.BlackEXP, points => _b2w2!.Festa.BlackEXP = points));

        if (_b2w2 is null)
        {
            var missions = ((Entralink5BW)entralink).MissionsComplete;
            form.Section("Missions", form.Int("missions", "Completed", missions, 0, byte.MaxValue, value => ((Entralink5BW)entralink).MissionsComplete = (byte)value));
            form.Section("Black City and White Forest").Actions.AddRange(AddForestCity(form, _bw!));
            return;
        }

        var powers = (Entralink5B2W2)entralink;
        form.Section("Pass Powers",
            form.Choice("power1", "First", powers.PassPower1, PassPowers, value => powers.PassPower1 = (byte)value),
            form.Choice("power2", "Second", powers.PassPower2, PassPowers, value => powers.PassPower2 = (byte)value),
            form.Choice("power3", "Third", powers.PassPower3, PassPowers, value => powers.PassPower3 = (byte)value));

        FormField[] AddLevel(string id, ushort level, Action<ushort> setLevel, Func<byte> getPoints, Action<byte> setPoints)
        {
            if (_b2w2 is null)
                return [form.Int(id, "Level", level, 0, MaxLevel, value => setLevel((ushort)value))];
            var needed = FestaBlock5.GetExpNeededForLevelUp(level);
            return
            [
                form.Int(id, "Level", level, 0, MaxLevel, value =>
                {
                    setLevel((ushort)value);
                    setPoints((byte)Math.Min(getPoints(), FestaBlock5.GetExpNeededForLevelUp((int)value) - 1));
                }),
                form.Int($"{id}Points", "Points", getPoints(), 0, needed - 1, value => setPoints((byte)value),
                    level >= MaxLevel ? null : $"{needed} points lead to the next level"),
            ];
        }
    }

    /// <summary>The people who live in the city or the forest, and what is for sale.</summary>
    private static FormAction[] AddForestCity(FormBuilder form, SAV5BW bw) =>
    [
        form.ImportAction("cityImport", "Import", (_, data) =>
        {
            if (data.Length != WhiteBlack5BW.ForestCitySize)
                throw Invalid($"The file must have {WhiteBlack5BW.ForestCitySize} bytes, not {data.Length}.");
            data.CopyTo(bw.Forest.ForestCity.Span);
            form.Message = "The residents were replaced.";
        }),
        form.ExportAction("cityExport", "Export", () => new FormFile($"{(bw.Version == GameVersion.W ? "White Forest" : "Black City")}.fc5", bw.Forest.ForestCity.ToArray())),
    ];

    private static readonly IReadOnlyList<ComboItem> PassPowers = CreatePassPowers();

    private static List<ComboItem> CreatePassPowers()
    {
        List<ComboItem> items = [new("None", (int)PassPower5.None)];
        ReadOnlySpan<(string Name, PassPower5 First, int Count)> steps =
        [
            ("Encounter Power +", PassPower5.EncounterPlus1, 3), ("Encounter Power -", PassPower5.EncounterNegative1, 3),
            ("Hatching Power +", PassPower5.HatchingPlus1, 3), ("Befriending Power +", PassPower5.BefriendingPlus1, 3),
            ("Bargain Power +", PassPower5.BargainPlus1, 3), ("HP Restoring Power +", PassPower5.HPPlus1, 3), ("PP Restoring Power +", PassPower5.PPPlus1, 3),
            ("Exp. Point Power +", PassPower5.EXPPlus1, 3), ("Exp. Point Power -", PassPower5.EXPNegative1, 3),
            ("Prize Money Power +", PassPower5.PrizeMoneyPlus1, 3), ("Capture Power +", PassPower5.CapturePlus1, 3),
            ("Search Power +", PassPower5.SearchPlus1, 3), ("Hidden Grotto Power +", PassPower5.HiddenGrottoPlus1, 3), ("Charm Power +", PassPower5.CharmPlus1, 3),
        ];
        foreach (var (name, first, count) in steps)
        {
            for (var i = 0; i < count; i++)
                items.Add(new ComboItem($"{name}{i + 1}", (int)first + i));
        }
        items.AddRange(
        [
            new("Hatching Power S", (int)PassPower5.HatchingS), new("Bargain Power S", (int)PassPower5.BargainS),
            new("Befriending Power S", (int)PassPower5.BefriendingS), new("Exp. Point Power S", (int)PassPower5.EXPS),
            new("Prize Money Power S", (int)PassPower5.PrizeMoneyS), new("Capture Power S", (int)PassPower5.CaptureS),
            new("Full Recovery Power S", (int)PassPower5.HPFullRecoveryS), new("Search Power S", (int)PassPower5.SearchS),
            new("Hidden Grotto Power S", (int)PassPower5.HiddenGrottoS), new("Charm Power S", (int)PassPower5.CharmS),
            new("Hatching Power MAX", (int)PassPower5.HatchMAX), new("Bargain Power MAX", (int)PassPower5.BargainMAX),
            new("Befriending Power MAX", (int)PassPower5.BefriendingMAX), new("Exp. Point Power MAX", (int)PassPower5.EXPMAX),
            new("Prize Money Power MAX", (int)PassPower5.PrizeMoneyMAX), new("Capture Power MAX", (int)PassPower5.CaptureMAX),
            new("Search Power MAX", (int)PassPower5.SearchMAX), new("Hidden Grotto Power MAX", (int)PassPower5.HiddenGrottoMAX),
            new("Charm Power MAX", (int)PassPower5.CharmMAX),
        ]);
        return items;
    }

    // Funfest Missions

    /// <summary>In the order of <see cref="Funfest5Mission"/>.</summary>
    private static readonly string[] Missions =
    [
        "The First Berry Search!", "Collect Berries!", "Find Lost Items!", "Find Lost Boys!", "Enjoy Shopping!", "Find Audino!", "Search for 3 Pokémon!",
        "Train with Martial Artists!", "Sparring with 10 Trainers!", "Get Rich Quick! (Black 2)", "Treasure Hunting! (White 2)", "Exciting Trading! (Black 2)",
        "Exhilarating Trading! (White 2)", "Find Emolga!", "Wings Falling on the Drawbridge", "Find Treasures!", "Mushrooms Hide-and-Seek!",
        "Find Mysterious Ores! (Black 2)", "Find Shining Ores! (White 2)", "The 2 Lost Treasures", "Big Harvest of Berries!", "Ring the Bell!",
        "The Bell That Rings 3 Times", "Path to an Ace!", "Shocking Shopping!", "Memory Training!", "Push the Limit of Your Memory!", "Find Rustling Grass!",
        "Find Shards!", "Forgotten Lost Items (Black 2)", "Not-Found Lost Items (White 2)", "What is the Best Price? (Black 2)",
        "What is the Real Price? (White 2)", "Give Me the Item!", "Do a Great Trade-Up!", "Search Hidden Grottoes!", "Noisy Hidden Grottoes! (Black 2)",
        "Quiet Hidden Grottoes! (White 2)", "Fishing Competition!", "Mulch Collector!", "Where Are Fluttering Hearts?", "Rock-Paper-Scissors Competition!",
        "Take a Walk with Eggs!", "Find Steelix!", "The Berry-Hunting Adventure!",
    ];

    private static readonly ComboItem[] MissionLevels = [new("None", 7), new("Level 1", 0), new("Level 2, one star", 1), new("Level 3, two stars", 2), new("Level 3, three stars", 3)];

    private static void AddFunfest(FormBuilder form, FestaBlock5 festa)
    {
        const int max = FestaBlock5.MaxScore;
        form.Section("",
            form.Int("hosted", "Hosted", festa.Hosted, 0, max, value => festa.Hosted = (ushort)value),
            form.Int("participated", "Took part", festa.Participated, 0, max, value => festa.Participated = (ushort)value),
            form.Int("completed", "Completed", festa.Completed, 0, max, value => festa.Completed = (ushort)value),
            form.Int("topScores", "Top scores", festa.TopScores, 0, max, value => festa.TopScores = (ushort)value),
            form.Int("participants", "Most participants", festa.Participants, 0, byte.MaxValue, value => festa.Participants = (byte)value))
            .Actions.Add(form.Action("missionsAll", "Unlock all missions", () =>
            {
                for (var i = 0; i < Missions.Length; i++)
                    festa.UnlockFunfestMission(i);
            }));

        for (var i = 0; i < Missions.Length; i++)
        {
            var mission = i;
            var score = festa.GetMissionRecord(mission);
            var isUnlocked = festa.IsFunfestMissionUnlocked(mission);
            var section = form.Section(Missions[i],
                form.Int($"score{i}", "Best score", score.Score, 0, max, value => Change(record => record with { Score = (int)value })),
                form.Int($"total{i}", "Best total", score.Total, 0, max, value => Change(record => record with { Total = (int)value })),
                form.Choice($"level{i}", "Level", score.Level, MissionLevels, value => Change(record => record with { Level = value })),
                form.Bool($"new{i}", "New", score.IsNew, on => Change(record => record with { IsNew = on })));
            if (!isUnlocked)
                section.Actions.Add(form.Action($"unlock{i}", "Unlock", () => festa.UnlockFunfestMission(mission)));

            void Change(Func<Funfest5Score, Funfest5Score> change) => festa.SetMissionRecord(mission, change(festa.GetMissionRecord(mission)));
        }
    }

    // Entree Forest

    private const EntreeForestArea Sides = EntreeForestArea.Left | EntreeForestArea.Center | EntreeForestArea.Right;
    private const int FirstAreas = 2; // are always open

    private static readonly string[] AreaNames = ["Deepest area", .. Enumerable.Range(1, 9).Select(i => $"Area {i}")];

    private static readonly ComboItem[] Animations =
    [
        new("Looks around", 0), new("Walks in a square of 3 × 3", 1), new("Walks in a square of 5 × 5", 2), new("Walks up and down", 3),
        new("Walks left and right", 4), new("Walks left and right, looks around", 5), new("Turns clockwise", 6), new("Turns counterclockwise", 7),
    ];

    private static string GetAreaName(EntreeForestArea area)
    {
        var name = AreaNames[System.Numerics.BitOperations.Log2((uint)(area & ~Sides))];
        return area switch
        {
            _ when area.HasFlag(EntreeForestArea.Left) => $"{name}, left",
            _ when area.HasFlag(EntreeForestArea.Right) => $"{name}, right",
            _ when area.HasFlag(EntreeForestArea.Center) => $"{name}, centre",
            _ => name,
        };
    }

    private void AddForest(FormBuilder form)
    {
        var forest = save.EntreeForest;
        var slots = forest.Slots;
        var general = form.Section("",
            form.Int("areas", "Areas open", forest.Unlock38Areas + FirstAreas, FirstAreas, 8, value => forest.Unlock38Areas = (int)value - FirstAreas),
            form.Bool("ninth", "Area 9 open", forest.Unlock9thArea, on => forest.Unlock9thArea = on));
        general.Actions.Add(form.Action("openAll", "Open all areas", forest.UnlockAllAreas));
        general.Actions.Add(form.Action("random", "Fill at random", () => FillForest(forest), "Replace every Pokémon in the forest with one that the Dream World has?"));
        general.Actions.Add(form.Action("clear", "Remove all", forest.DeleteAll, "Remove every Pokémon from the forest?"));
        form.Section("Areas", [.. slots.Select(slot => slot.Area).Distinct().OrderBy(area => area & ~Sides).Select(area =>
            FormBuilder.Link($"area:{(int)area}", GetAreaName(area), $"{slots.Count(slot => slot.Area == area && slot.Species != 0)} Pokémon"))]);
    }

    private void AddForestPage(FormBuilder form, string page)
    {
        var slots = save.EntreeForest.Slots;
        if (page.StartsWith("area:"))
            AddArea(form, slots, (EntreeForestArea)GetNumber(page, (int)(EntreeForestArea.Center | EntreeForestArea.Ninth) + 1));
        else if (page.StartsWith("slot:"))
            AddSlot(form, slots, GetNumber(page, slots.Length));
        else
            throw NoPage();
    }

    private static void AddArea(FormBuilder form, EntreeSlot[] slots, EntreeForestArea area)
    {
        List<int> inside = [.. Enumerable.Range(0, slots.Length).Where(i => slots[i].Area == area)];
        if (inside.Count == 0)
            throw NoPage();
        (form.Title, form.Parent) = (GetAreaName(area), ForestPage);
        var table = form.Table("", "Pokémon", "More");
        for (var i = 0; i < inside.Count; i++)
        {
            var slot = slots[inside[i]];
            table.Rows.Add(new FormRow($"{i + 1}",
            [
                AddSpecies(form, $"species{inside[i]}", $"Pokémon {i + 1}", slot),
                FormBuilder.Link($"slot:{inside[i]}", $"More about Pokémon {i + 1}"),
            ], $"pokemon/{slot.Species}"));
        }
    }

    private static FormField AddSpecies(FormBuilder form, string id, string label, EntreeSlot slot) => form.Choice(id, label, slot.Species, "species", species =>
    {
        if (species == slot.Species)
            return;
        slot.Delete();
        slot.Species = (ushort)species;
        if (species != 0)
            slot.Gender = PersonalTable.B2W2[species].RandomGender();
    });

    private void AddSlot(FormBuilder form, EntreeSlot[] slots, int index)
    {
        var slot = slots[index];
        (form.Title, form.Parent) = ($"{GetAreaName(slot.Area)}: Pokémon {slots.Take(index + 1).Count(other => other.Area == slot.Area)}", $"area:{(int)slot.Area}");
        var fields = form.Section("", AddSpecies(form, "species", "Pokémon", slot)).Fields;
        if (slot.Species == 0)
            return;
        var info = PersonalTable.B2W2[slot.Species];
        ComboItem[] genders = info.Genderless ? [new("None", 2)] : [.. info.OnlyFemale ? [] : new[] { new ComboItem("Male", 0) }, .. info.OnlyMale ? [] : new[] { new ComboItem("Female", 1) }];
        fields.Add(form.Choice("gender", "Gender", slot.Gender, genders, gender => slot.Gender = (byte)gender));
        if (FormNames.HasForms(slot.Species, save.Context))
            fields.Add(form.Choice("form", "Form", slot.Form, FormNames.GetItems(slot.Species, save.Context), number => slot.Form = (byte)number));
        fields.Add(form.Choice("move", "Special move", slot.Move, "moves", move => slot.Move = (ushort)move));
        fields.Add(form.Choice("animation", "Movement", (int)slot.Animation, Animations, animation => slot.Animation = (EntreeForestAnimation)animation));
    }

    private void FillForest(EntreeForest forest)
    {
        var random = Util.Rand;
        List<EncounterStatic5Entree> left = [];
        foreach (var slot in forest.Slots)
        {
            if (left.Count == 0)
                left = Encounters5Dream.GetAll(_bw is not null);
            var index = random.Next(left.Count);
            var encounter = left[index];
            left.RemoveAt(index);
            slot.Species = encounter.Species;
            slot.Form = encounter.Form;
            slot.Gender = ((IFixedGender)encounter).IsFixedGender ? encounter.Gender : PersonalTable.B2W2[encounter.Species].RandomGender();
            List<ushort> moves = [.. new[] { encounter.Moves.Move1, encounter.Moves.Move2, encounter.Moves.Move3, encounter.Moves.Move4 }.Where(move => move != 0)];
            slot.Move = moves.Count == 0 ? (ushort)0 : moves[random.Next(moves.Count)];
            slot.Animation = (EntreeForestAnimation)random.Next(Animations.Length);
        }
        forest.UnlockAllAreas();
    }
}
