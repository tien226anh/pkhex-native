using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Pokéathlon of HeartGold and SoulSilver, from SAV_Pokeathlon4.cs.</summary>
internal sealed class PokeathlonForm(SAV4HGSS save) : SaveForm
{
    private const int MaxScore = ushort.MaxValue;
    private const int FirstDataCard = 505;

    private static readonly string[] Courses = ["Speed", "Power", "Skill", "Stamina", "Jump"];
    private static readonly string[] Events =
        ["Hurdle Dash", "Pennant Capture", "Circle Push", "Block Smash", "Disc Catch", "Lamp Jump", "Relay Run", "Ring Drop", "Snow Throw", "Goal Roll"];

    private static readonly IReadOnlyList<ComboItem> Genders = [new("Male", 0), new("Female", 1), new("None", 2)];

    private Pokeathlon4 Data => save.Pokeathlon;

    public override IReadOnlyList<PageInfo> Pages { get; } =
        [new(Main, "General"), new("medals", "Medals"), new("records", "Records"), new("courses", "Courses"), new("events", "Events")];

    public override void Add(FormBuilder form, string page)
    {
        switch (page.Split(':')[0])
        {
            case Main:
                AddGeneral(form);
                break;
            case "medals":
                AddMedals(form);
                break;
            case "records":
                AddRecords(form);
                break;
            case "courses":
                var courses = form.Section();
                for (var i = 0; i < Courses.Length; i++)
                    courses.Fields.Add(FormBuilder.Link($"course:{i}", $"{Courses[i]} Course", $"Best score: {Data.GetCourseRecord((PokeathlonStat4)i).ScoreMax}"));
                break;
            case "events":
                AddEvents(form);
                break;
            case "course":
                AddCourse(form, GetNumber(page, Courses.Length));
                break;
            case "own":
                AddOwnEvent(form, GetNumber(page, Events.Length));
                break;
            case "friends":
                AddFriendsEvent(form, GetNumber(page, Events.Length));
                break;
            default:
                throw NoPage();
        }
    }

    private void AddGeneral(FormBuilder form)
    {
        form.Section("", form.Int("points", "Athlete Points", Data.Points, 0, Pokeathlon4.MaxPoints, points => Data.Points = (uint)points));

        var shop = form.Section("Bought today at the Athlete Shop");
        for (var i = 0; i < 12; i++)
        {
            var bit = 1u << i;
            shop.Fields.Add(form.Bool($"shop{i}", $"Prize {i + 1}", (Data.FlagsDailyShop & bit) != 0,
                on => Data.FlagsDailyShop = (ushort)(on ? Data.FlagsDailyShop | bit : Data.FlagsDailyShop & ~bit)));
        }

        var cards = form.Section("Data Cards");
        var names = GameInfo.Strings.itemlist;
        for (var i = 0; i < (int)DataCard4.Count; i++)
        {
            var bit = 1u << i;
            cards.Fields.Add(form.Bool($"card{i}", names[FirstDataCard + i], (Data.FlagsDataCard & bit) != 0,
                on => Data.FlagsDataCard = on ? Data.FlagsDataCard | bit : Data.FlagsDataCard & ~bit));
        }
        form.Lines("", ["The Data Cards are also Key Items. Add them in the item editor as well."]);
    }

    private void AddMedals(FormBuilder form)
    {
        var medals = Data.Medals;
        var all = form.Section("", FormBuilder.Info("total", "Medals", medals.GetTotalCount().ToString())).Actions;
        all.Add(form.Action("all", "All medals", () => Data.Medals.SetAllMedals()));
        all.Add(form.Action("none", "No medals", () => Data.Medals.Clear(), "Remove all medals?"));

        var species = GameInfo.Strings.specieslist;
        var table = form.Table("Pokémon", Courses);
        foreach (var number in form.Find(Enumerable.Range(1, save.MaxSpeciesID).Select(i => (ushort)i), i => $"{i:000} {species[i]}"))
        {
            var bits = medals.GetMedal(number);
            table.Rows.Add(new FormRow($"{number:000} {species[number]}",
                [.. Courses.Select((course, i) => form.Bool($"medal{number}.{i}", $"{species[number]}: {course}", (bits & (1 << i)) != 0,
                    on => Data.Medals.SetMedal(number, (byte)(on ? bits | (1 << i) : bits & ~(1 << i)))))],
                $"pokemon/{number}"));
        }
    }

    private delegate void SetCounter(ref PokeathlonGlobalCounters4 counters, uint value);

    private void AddRecords(FormBuilder form)
    {
        var counters = Data.GlobalCounters;
        const uint max = PokeathlonGlobalCounters4.MaxStat;
        form.Section("",
            Add("time", "Time spent, in minutes", counters.TimeSpent, PokeathlonGlobalCounters4.MaxPlay, (ref c, value) => c.TimeSpent = value),
            Add("fame", "Fame", counters.Fame, PokeathlonGlobalCounters4.MaxFame, (ref c, value) => c.Fame = value) with { Display = $"Level {PokeathlonGlobalCounters4.GetFameLevel(counters.Fame)}" },
            FormBuilder.Info("score", "Total score", $"{Data.CalculateGlobalScore()}, worth {Pokeathlon4.CalculateFriendshipTrophyCount(Data.CalculateGlobalScore())} of 10 Friendship Trophies"));
        form.Section("Competitions",
            Add("joined", "Joined", counters.SessionsJoined, max, (ref c, value) => c.SessionsJoined = value),
            Add("first", "Came first", counters.PlacedFirst, max, (ref c, value) => c.PlacedFirst = value),
            Add("last", "Came last", counters.PlacedLast, max, (ref c, value) => c.PlacedLast = value),
            Add("bonuses", "Bonuses earned", counters.BonusesEarned, max, (ref c, value) => c.BonusesEarned = value));
        form.Section("With friends",
            Add("friendsJoined", "Joined", counters.ConnectionJoined, max, (ref c, value) => c.ConnectionJoined = value),
            Add("friendsFirst", "Came first", counters.ConnectionFirst, max, (ref c, value) => c.ConnectionFirst = value),
            Add("friendsLast", "Came last", counters.ConnectionLast, max, (ref c, value) => c.ConnectionLast = value));
        form.Section("Your Pokémon",
            Add("instructions", "Instructions given", counters.Instructions, max, (ref c, value) => c.Instructions = value),
            Add("failed", "Failed", counters.Failed, max, (ref c, value) => c.Failed = value),
            Add("jumped", "Jumped", counters.Jumped, max, (ref c, value) => c.Jumped = value),
            Add("acquired", "Points acquired", counters.Acquired, max, (ref c, value) => c.Acquired = value),
            Add("tackled", "Tackled", counters.Tackled, max, (ref c, value) => c.Tackled = value),
            Add("fell", "Fell down", counters.FellDown, max, (ref c, value) => c.FellDown = value),
            Add("dashed", "Dashed", counters.Dashed, max, (ref c, value) => c.Dashed = value),
            Add("switched", "Switched", counters.Switched, max, (ref c, value) => c.Switched = value),
            Add("impeded", "Got in their own way", counters.SelfImpeded, max, (ref c, value) => c.SelfImpeded = value));
        var events = form.Section("Events",
            FormBuilder.Info("eventFirst", "Came first in total", counters.TotalEventFirst.ToString()),
            Add("eventLast", "Came last in total", counters.TotalEventLast, max, (ref c, value) => c.TotalEventLast = value)).Fields;
        for (var i = 0; i < Events.Length; i++)
        {
            var number = (PokeathlonEvent4)i;
            events.Add(Add($"event{i}", $"Came first in {Events[i]}", counters[number], max, (ref c, value) => c[number] = value));
        }

        FormField Add(string id, string label, uint value, uint limit, SetCounter set) => form.Int(id, label, value, 0, limit, changed =>
        {
            var current = Data.GlobalCounters;
            set(ref current, (uint)changed);
        });
    }

    private void AddEvents(FormBuilder form)
    {
        var table = form.Table("", "Best score", "Own records", "Friends");
        for (var i = 0; i < Events.Length; i++)
        {
            var number = (PokeathlonEvent4)i;
            table.Rows.Add(new FormRow(Events[i],
            [
                form.Int($"best{i}", $"Best score in {Events[i]}", Data.GetBestScore(number), 0, MaxScore, score => Data.SetBestScore(number, (ushort)score)),
                FormBuilder.Link($"own:{i}", $"Own records in {Events[i]}"),
                FormBuilder.Link($"friends:{i}", $"Records of friends in {Events[i]}"),
            ]));
        }
    }

    private void AddCourse(FormBuilder form, int index)
    {
        (form.Title, form.Parent) = ($"{Courses[index]} Course", "courses");
        var course = Data.GetCourseRecord((PokeathlonStat4)index);
        form.Section("Scores",
            form.Int("score0", "First event", course.Score0, 0, MaxScore, score => course.Score0 = (ushort)score),
            form.Int("score1", "Second event", course.Score1, 0, MaxScore, score => course.Score1 = (ushort)score),
            form.Int("score2", "Third event", course.Score2, 0, MaxScore, score => course.Score2 = (ushort)score),
            form.Int("scoreMax", "Best total", course.ScoreMax, 0, MaxScore, score => course.ScoreMax = (ushort)score));
        for (var i = 0; i < PokeathlonCourseRecord4.CountParticipant; i++)
        {
            var pk = course.GetParticipant(i);
            var fields = form.Section($"Pokémon {i + 1}").Fields;
            AddSpecies(form, fields, $"{i}", "Species", pk.Species, pk.Form, 0x1F, (species, number) =>
            {
                (pk.Species, pk.Form) = (species, number);
                pk.Gender = GetGender(species, pk.Gender);
            });
            if (pk.Species == 0)
                continue;
            fields.Add(form.Choice($"gender{i}", "Gender", pk.Gender, Genders, gender => pk.Gender = (byte)gender));
            fields.Add(form.Bool($"shiny{i}", "Shiny", pk.IsShiny, on => pk.IsShiny = on));
            fields.Add(form.Hex($"pid{i}", "PID", pk.EncryptionConstant, 8, pid => pk.EncryptionConstant = (uint)pid));
            fields.Add(form.Int($"tid{i}", "Trainer ID", pk.TID16, 0, ushort.MaxValue, id => pk.TID16 = (ushort)id));
            fields.Add(form.Int($"sid{i}", "Secret ID", pk.SID16, 0, ushort.MaxValue, id => pk.SID16 = (ushort)id));
        }
    }

    /// <summary>Keeps the gender if the species can have it.</summary>
    private static byte GetGender(ushort species, byte gender)
    {
        var info = PersonalTable.HGSS[species];
        return info.IsDualGender ? Math.Min(gender, (byte)1) : (byte)info.FixedGender();
    }

    private static void AddSpecies(FormBuilder form, List<FormField> fields, string id, string label, ushort species, byte number, int maxForm, Action<ushort, byte> set)
    {
        fields.Add(form.Choice($"species{id}", label, species, "species", chosen => set((ushort)chosen, 0)));
        // More forms than fit exist only for species whose number of forms fits too: Unown has the most.
        if (FormNames.HasForms(species, EntityContext.Gen4))
            fields.Add(form.Choice($"form{id}", $"Form of {label}", number, [.. FormNames.GetItems(species, EntityContext.Gen4).Where(item => item.Value <= maxForm)], chosen => set(species, (byte)chosen)));
    }

    private void AddOwnEvent(FormBuilder form, int index)
    {
        (form.Title, form.Parent) = ($"{Events[index]}: own records", "events");
        AddEvent(form, Data.GetEventSelf((PokeathlonEvent4)index), null);
    }

    private void AddFriendsEvent(FormBuilder form, int index)
    {
        (form.Title, form.Parent) = ($"{Events[index]}: records of friends", "events");
        var data = Data.GetEventConnection((PokeathlonEvent4)index);
        AddEvent(form, data.Inner, data);
    }

    private static void AddEvent(FormBuilder form, PokeathlonEventData4 data, PokeathlonConnection4? friends)
    {
        form.Section("", form.Int("attempts", "Attempts", data.Attempts, 0, PokeathlonEventData4.MaxAttempts, count => data.Attempts = (uint)count));
        for (var i = 0; i < PokeathlonEventData4.MaxRecord; i++)
        {
            var record = data.GetRecord(i);
            var fields = form.Section($"Place {i + 1}", form.Int($"record{i}", "Record", record.Record, 0, MaxScore, value => record.Record = (ushort)value)).Fields;
            Add(0, record.Entry0, entry => record.Entry0 = entry);
            Add(1, record.Entry1, entry => record.Entry1 = entry);
            Add(2, record.Entry2, entry => record.Entry2 = entry);
            if (friends?.GetTrainer(i) is { } trainer)
                AddTrainer(form, fields, i, trainer);

            void Add(int slot, SpeciesForm10 entry, Action<SpeciesForm10> set) =>
                AddSpecies(form, fields, $"{i}.{slot}", $"Pokémon {slot + 1}", entry.Species, entry.Form, 0x3F,
                    (species, number) => set(new SpeciesForm10 { Species = species, Form = number }));
        }
    }

    private static void AddTrainer(FormBuilder form, List<FormField> fields, int index, PokeathlonEventTrainer4 trainer)
    {
        fields.Add(form.Text($"name{index}", "Trainer", trainer.OriginalTrainerName, 7, name =>
        {
            if (trainer.OriginalTrainerName != name)
                trainer.OriginalTrainerName = name;
        }));
        fields.Add(form.Int($"tid{index}", "Trainer ID", trainer.TID16, 0, ushort.MaxValue, id => trainer.TID16 = (ushort)id));
        fields.Add(form.Int($"sid{index}", "Secret ID", trainer.SID16, 0, ushort.MaxValue, id => trainer.SID16 = (ushort)id));
        fields.Add(form.Choice($"language{index}", "Language", trainer.Language, GameLanguages, language => trainer.Language = (byte)language));
    }

    private static readonly IReadOnlyList<ComboItem> GameLanguages =
        [new ComboItem("None", 0), .. GameInfo.LanguageDataSource(4, EntityContext.Gen4)];
}
