using PKHeX.Core;

namespace PkhexBridge;

/// <summary>What else can be changed in saves of generation 5, from SAV_Misc5.cs.</summary>
internal sealed partial class Misc5Form(SAV5 save) : SaveForm
{
    private const string EntralinkPage = "entralink", FunfestPage = "funfest", ForestPage = "forest", SubwayPage = "subway", PropsPage = "props", RecordsPage = "records";

    private readonly SAV5BW? _bw = save as SAV5BW;
    private readonly SAV5B2W2? _b2w2 = save as SAV5B2W2;

    public override IReadOnlyList<PageInfo> Pages { get; } =
    [
        new(Main, "General"), new(EntralinkPage, "Entralink"), .. save is SAV5B2W2 ? new PageInfo[] { new(FunfestPage, "Funfest Missions") } : [],
        new(ForestPage, "Entree Forest"), new(SubwayPage, "Battle Subway"), new(PropsPage, "Musical Props"), new(RecordsPage, "Records"),
    ];

    /// <summary>The forest and the records are encrypted in the save.</summary>
    public override void Finish()
    {
        save.EntreeForest.EndAccess();
        save.Records.EndAccess();
    }

    public override void Add(FormBuilder form, string page)
    {
        switch (page)
        {
            case Main:
                AddGeneral(form);
                break;
            case EntralinkPage:
                AddEntralink(form);
                break;
            case FunfestPage when _b2w2 is not null:
                AddFunfest(form, _b2w2.Festa);
                break;
            case ForestPage:
                AddForest(form);
                break;
            case SubwayPage:
                AddSubway(form);
                break;
            case PropsPage:
                AddProps(form);
                break;
            case RecordsPage:
                AddRecords(form);
                break;
            default:
                AddForestPage(form, page);
                break;
        }
    }

    // General

    private static readonly (string Name, int Bit)[] PlacesBW =
    [
        ("Nuvema Town", 0), ("Accumula Town", 1), ("Striaton City", 2), ("Nacrene City", 3), ("Castelia City", 4), ("Nimbasa City", 5),
        ("Driftveil City", 6), ("Mistralton City", 7), ("Icirrus City", 8), ("Opelucid City", 9), ("Victory Road", 15), ("Pokémon League", 11),
        ("Lacunosa Town", 10), ("Undella Town", 13), ("Black City/White Forest", 12), ("Unity Tower", 14),
    ];

    private static readonly (string Name, int Bit)[] PlacesB2W2 =
    [
        ("Aspertia City", 24), ("Floccesy Town", 27), ("Virbank City", 25), ("Nuvema Town", 8), ("Accumula Town", 9), ("Striaton City", 10),
        ("Nacrene City", 11), ("Castelia City", 12), ("Nimbasa City", 13), ("Driftveil City", 14), ("Mistralton City", 15), ("Icirrus City", 16),
        ("Opelucid City", 17), ("Lacunosa Town", 18), ("Undella Town", 21), ("Black City/White Forest", 20), ("Lentimas Town", 28),
        ("Humilau City", 26), ("Victory Road", 66), ("Pokémon League", 19), ("Pokéstar Studios", 5), ("Join Avenue", 6), ("PWT", 7), ("Unity Tower", 22),
    ];

    private static readonly string[] Keys = ["Easy Mode", "Challenge Mode", "City", "Iron Chamber", "Iceberg Chamber"];

    private void AddGeneral(FormBuilder form)
    {
        if (_bw is not null)
            AddBlackWhite(form, _bw);
        else if (_b2w2 is not null)
            AddKeys(form, _b2w2.Keys);

        var (offset, places) = _bw is not null ? (0x204B2, PlacesBW) : (0x20392, PlacesB2W2);
        var fly = form.Section("Can fly to", [.. places.Select(place => form.Bool($"fly{place.Bit}", place.Name, GetPlace(place.Bit), on => SetPlace(place.Bit, on)))]);
        fly.Actions.Add(form.Action("flyAll", "All places", () =>
        {
            foreach (var (_, bit) in places)
                SetPlace(bit, true);
        }));

        bool GetPlace(int bit) => FlagUtil.GetFlag(save.Data, offset + (bit >> 3), bit & 7);
        void SetPlace(int bit, bool on) => FlagUtil.SetFlag(save.Data, offset + (bit >> 3), bit & 7, on);
    }

    private static readonly ComboItem[] RoamerStates = [new("Not roaming yet", 0), new("Roaming", 1), new("Defeated", 2), new("Caught", 3)];
    private static readonly ComboItem[] EventStates = [new("Not happened", 0), new("Go to Route 7", 1), new("Finished", 3)];

    private static void AddBlackWhite(FormBuilder form, SAV5BW bw)
    {
        form.Section("", form.Bool("liberty", "Liberty Pass", bw.Misc.IsLibertyTicketActivated, on => bw.Misc.IsLibertyTicketActivated = on));
        var species = GameInfo.Strings.specieslist;
        var encounters = bw.Encount;
        form.Section("Roaming Pokémon", AddRoamer(0, Species.Thundurus), AddRoamer(1, Species.Tornadus),
            form.Choice("roamerEvent", "The event at Route 7", bw.EventWork.GetWorkRoamer(), EventStates, state => bw.EventWork.SetWorkRoamer((ushort)state)));

        FormField AddRoamer(int index, Species roamer)
        {
            var state = encounters.GetRoamerState(index);
            // The game cannot go back to an earlier state.
            return form.Choice($"roamer{index}", species[(int)roamer], state, [.. RoamerStates.Where(item => item.Value >= 2 || item.Value == state)], chosen =>
            {
                if (chosen == state)
                    return;
                encounters.SetRoamerState(index, (byte)chosen);
                if (state != 1)
                    return;
                (index == 0 ? encounters.Roamer1 : encounters.Roamer2).Clear();
                encounters.SetRoamerState2C(index, 0);
            });
        }
    }

    private static void AddKeys(FormBuilder form, KeySystem5 system)
    {
        var table = form.Table("Keys", "Received", "Unlocked");
        for (var i = 0; i < Keys.Length; i++)
        {
            var key = (KeyType5)i;
            table.Rows.Add(new FormRow(Keys[i],
            [
                form.Bool($"key{i}", $"{Keys[i]}: key received", system.GetIsKeyObtained(key), on => system.SetIsKeyObtained(key, on)),
                form.Bool($"unlocked{i}", $"{Keys[i]} unlocked", system.GetIsKeyUnlocked(key), on => system.SetIsKeyUnlocked(key, on)),
            ]));
        }
        form.Section("",
            form.Choice("difficulty", "Difficulty", (int)system.ActiveDifficulty,
                [new("Easy", (int)Difficulty5.Easy), new("Normal", (int)Difficulty5.Normal), new("Challenge", (int)Difficulty5.Challenge)],
                value => system.ActiveDifficulty = (Difficulty5)value),
            form.Choice("city", "City", (int)system.ActiveCity, [new("White Forest", (int)City5.WhiteForest), new("Black City", (int)City5.BlackCity)],
                value => system.ActiveCity = (City5)value),
            form.Choice("chamber", "Mystery Door", (int)system.ActiveChamber,
                [new("Rock Peak Chamber", (int)Chamber5.Rock), new("Iron Chamber", (int)Chamber5.Iron), new("Iceberg Chamber", (int)Chamber5.Iceberg)],
                value => system.ActiveChamber = (Chamber5)value))
            .Actions.Add(form.Action("keysAll", "All keys", () =>
            {
                for (var i = 0; i < Keys.Length; i++)
                {
                    system.SetIsKeyObtained((KeyType5)i, true);
                    system.SetIsKeyUnlocked((KeyType5)i, true);
                }
            }));
    }

    // Musical props and records

    private void AddProps(FormBuilder form)
    {
        var musical = save.Musical;
        var names = Util.GetStringList("props", GameInfo.CurrentLanguage);
        form.Section("", FormBuilder.Info("owned", "Owned", $"{Enumerable.Range(0, names.Length).Count(musical.GetHasProp)} of {names.Length}"))
            .Actions.Add(form.Action("propsAll", "All props", musical.UnlockAllMusicalProps));
        form.Section("Props", [.. form.Find(Enumerable.Range(0, names.Length), i => names[i])
            .Select(i => form.Bool($"prop{i}", names[i], musical.GetHasProp(i), on => musical.SetHasProp(i, on)))]);
    }

    /// <summary>Nobody has written down yet what the records count.</summary>
    private void AddRecords(FormBuilder form)
    {
        var records = save.Records;
        var table = form.Table("Records", "Value");
        foreach (var i in form.Find(Enumerable.Range(0, Record5.Record32 + Record5.Record16), GetName))
        {
            var small = i - Record5.Record32;
            table.Rows.Add(new FormRow(GetName(i),
            [
                small < 0
                    ? form.Int($"record{i}", GetName(i), records.GetRecord32(i), 0, Record5.Max32, value => records.SetRecord32(i, (uint)value))
                    : form.Int($"record{i}", GetName(i), records.GetRecord16(small), 0, Record5.Max16, value => records.SetRecord16(small, (ushort)value)),
            ]));
        }

        static string GetName(int i) => i < Record5.Record32 ? $"Large record {i}" : $"Small record {i - Record5.Record32}";
    }

    // Battle Subway

    /// <param name="Set">Which seven battles a run that goes on is at, or 0.</param>
    private sealed record Train(string Name, Func<int> GetPast, Action<int> SetPast, Func<int> GetRecord, Action<int> SetRecord, Func<int> GetSet, Action<int> SetSet)
    {
        public int CurrentSet => (GetPast() / 7) + 1;
        public bool IsRunning => GetSet() == CurrentSet;
    }

    private void AddSubway(FormBuilder form)
    {
        var subway = save.BattleSubway;
        Train[] trains =
        [
            new("Single", () => subway.SinglePast, value => subway.SinglePast = value, () => subway.SingleRecord, value => subway.SingleRecord = value,
                () => subway.SingleSet, value => subway.SingleSet = value),
            new("Double", () => subway.DoublePast, value => subway.DoublePast = value, () => subway.DoubleRecord, value => subway.DoubleRecord = value,
                () => subway.DoubleSet, value => subway.DoubleSet = value),
            new("Multi", () => subway.MultiNPCPast, value => subway.MultiNPCPast = value, () => subway.MultiNPCRecord, value => subway.MultiNPCRecord = value,
                () => subway.MultiNPCSet, value => subway.MultiNPCSet = value),
            new("Multi with friends", () => subway.MultiFriendsPast, value => subway.MultiFriendsPast = value,
                () => subway.MultiFriendsRecord, value => subway.MultiFriendsRecord = value, () => subway.MultiFriendsSet, value => subway.MultiFriendsSet = value),
            new("Super Single", () => subway.SuperSinglePast, value => subway.SuperSinglePast = value,
                () => subway.SuperSingleRecord, value => subway.SuperSingleRecord = value, () => subway.SuperSingleSet, value => subway.SuperSingleSet = value),
            new("Super Double", () => subway.SuperDoublePast, value => subway.SuperDoublePast = value,
                () => subway.SuperDoubleRecord, value => subway.SuperDoubleRecord = value, () => subway.SuperDoubleSet, value => subway.SuperDoubleSet = value),
            new("Super Multi", () => subway.SuperMultiNPCPast, value => subway.SuperMultiNPCPast = value,
                () => subway.SuperMultiNPCRecord, value => subway.SuperMultiNPCRecord = value, () => subway.SuperMultiNPCSet, value => subway.SuperMultiNPCSet = value),
            new("Super Multi with friends", () => subway.SuperMultiFriendsPast, value => subway.SuperMultiFriendsPast = value,
                () => subway.SuperMultiFriendsRecord, value => subway.SuperMultiFriendsRecord = value,
                () => subway.SuperMultiFriendsSet, value => subway.SuperMultiFriendsSet = value),
        ];

        const int max = 9999;
        var table = form.Table("Wins in a row", "Last", "Record", "Goes on");
        for (var i = 0; i < trains.Length; i++)
        {
            var train = trains[i];
            table.Rows.Add(new FormRow(train.Name,
            [
                form.Int($"past{i}", $"{train.Name}: last", train.GetPast(), 0, max, value =>
                {
                    var isRunning = train.IsRunning;
                    train.SetPast((int)value);
                    if (isRunning)
                        train.SetSet(train.CurrentSet);
                }),
                form.Int($"record{i}", $"{train.Name}: record", train.GetRecord(), 0, max, value => train.SetRecord((int)value)),
                form.Bool($"running{i}", $"{train.Name}: the run goes on", train.IsRunning, on => train.SetSet(on ? train.CurrentSet : 0)),
            ]));
        }

        form.Section("Super trains open",
            form.Bool("superSingle", "Single", subway.SuperSingle, on => subway.SuperSingle = on),
            form.Bool("superDouble", "Double", subway.SuperDouble, on => subway.SuperDouble = on),
            form.Bool("superMulti", "Multi", subway.SuperMulti, on => subway.SuperMulti = on));

        var play = save.BattleSubwayPlay;
        form.Section("Other",
            form.Bool("met", "Met the partner of the Multi Train", subway.NPCMet, on => subway.NPCMet = on),
            form.Int("trainType", "Train of the current run", play.CurrentType, 0, byte.MaxValue, value => play.CurrentType = (int)value),
            form.Int("trainBattle", "Battle of the current run", play.CurrentBattle, 0, byte.MaxValue, value => play.CurrentBattle = (int)value),
            form.Bool("flag0", "Unknown flag 0", subway.Flag0, on => subway.Flag0 = on),
            form.Bool("flag1", "Unknown flag 1", subway.Flag1, on => subway.Flag1 = on),
            form.Bool("flag2", "Unknown flag 2", subway.Flag2, on => subway.Flag2 = on),
            form.Bool("flag3", "Unknown flag 3", subway.Flag3, on => subway.Flag3 = on),
            form.Bool("flag7", "Unknown flag 7", subway.Flag7, on => subway.Flag7 = on));
    }
}
