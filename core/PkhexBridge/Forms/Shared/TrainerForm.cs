using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The trainer in generations 1 to 5, from SAV_SimpleTrainer.cs. Later games have editors of their own.</summary>
internal sealed class TrainerForm(SaveFile save) : SaveForm
{
    private delegate Span<byte> GetTrash();

    private static readonly IReadOnlyList<ComboItem> Genders = FormBuilder.Items("Male", "Female");
    private static readonly IReadOnlyList<ComboItem> BattleStyles = FormBuilder.Items("Shift", "Set");
    private static readonly IReadOnlyList<ComboItem> TextSpeeds12 = FormBuilder.Items("0 (Instant)", "1 (Fast)", "2", "3 (Normal)", "4", "5 (Slow)", "6", "7");
    private static readonly IReadOnlyList<ComboItem> TextSpeeds3 = FormBuilder.Items("0 (Slow)", "1 (Mid)", "2 (Fast)", "3");
    private static readonly string[] Kanto = ["Boulder", "Cascade", "Thunder", "Rainbow", "Soul", "Marsh", "Volcano", "Earth"];
    private static readonly string[] Johto = ["Zephyr", "Hive", "Plain", "Fog", "Storm", "Mineral", "Glacier", "Rising"];

    public override IReadOnlyList<PageInfo> Pages { get; } = [new(Main, "Trainer"), new("name", "Special text")];

    public override void Add(FormBuilder form, string page)
    {
        switch (page)
        {
            case Main:
                AddTrainer(form);
                break;
            case "name":
                AddName(form);
                break;
            default:
                throw NoPage();
        }
    }

    private void SetName(string name)
    {
        if (save.OT != name) // setting it again would clear what is behind the text
            save.OT = name;
    }

    private void AddTrainer(FormBuilder form)
    {
        var trainer = form.Section("",
            form.Text("ot", "Name", save.OT, save.MaxStringLengthTrainer, SetName, SpecialText.GetCharacters(save.Context))).Fields;
        if (save.Generation > 2 || save is SAV2 { Version: GameVersion.C })
            trainer.Add(form.Choice("gender", "Gender", save.Gender, Genders, gender => save.Gender = (byte)gender));
        trainer.Add(form.Int("tid", "Trainer ID", save.TID16, 0, ushort.MaxValue, id => save.TID16 = (ushort)id));
        if (save.Generation > 2)
            trainer.Add(form.Int("sid", "Secret ID", save.SID16, 0, ushort.MaxValue, id => save.SID16 = (ushort)id));
        trainer.Add(form.Int("money", "Money", save.Money, 0, save.MaxMoney, money => save.Money = (uint)money));
        if (save is SAV3Colosseum or SAV3XD)
            return;

        AddCoins(form, trainer);
        // The oldest game counts to 255 hours and then stops the clock.
        form.Section("Play time",
            form.Int("hours", "Hours", save.PlayedHours, 0, save is SAV1 ? byte.MaxValue : ushort.MaxValue, hours => save.PlayedHours = (int)hours),
            form.Int("minutes", "Minutes", save.PlayedMinutes, 0, 59, minutes => save.PlayedMinutes = (int)minutes),
            form.Int("seconds", "Seconds", save.PlayedSeconds, 0, 59, seconds => save.PlayedSeconds = (int)seconds));
        AddBadges(form);
        AddOptions(form);
        if (save is SAV4 or SAV5)
        {
            AddPlace(form);
            AddDate(form, "Adventure started", "start", save.SecondsToStart, seconds => save.SecondsToStart = seconds);
            AddDate(form, "Hall of Fame", "fame", save.SecondsToFame, seconds => save.SecondsToFame = seconds);
        }
    }

    private void AddCoins(FormBuilder form, List<FormField> fields)
    {
        switch (save)
        {
            case SAV1 rby:
                fields.Add(form.Int("coins", "Coins", rby.Coin, 0, save.MaxCoins, coins => rby.Coin = (uint)coins));
                break;
            case SAV2 gsc:
                fields.Add(form.Int("coins", "Coins", gsc.Coin, 0, save.MaxCoins, coins => gsc.Coin = (uint)coins));
                break;
            case SAV5 bw:
                fields.Add(form.Int("coins", "Battle Points", bw.BattleSubway.BP, 0, save.MaxCoins, points => bw.BattleSubway.BP = (ushort)points));
                break;
        }
    }

    private void AddBadges(FormBuilder form)
    {
        switch (save)
        {
            case SAV1 rby:
                Add("Badges", Kanto, () => rby.Badges, value => rby.Badges = value);
                break;
            case SAV2 gsc:
                Add("Johto badges", Johto, () => gsc.Badges & 0xFF, value => gsc.Badges = (gsc.Badges & 0xFF00) | value);
                Add("Kanto badges", Kanto, () => gsc.Badges >> 8, value => gsc.Badges = (gsc.Badges & 0xFF) | (value << 8));
                break;
            case SAV3 gba:
                Add("Badges", gba is SAV3FRLG ? Kanto : ["Stone", "Knuckle", "Dynamo", "Heat", "Balance", "Feather", "Mind", "Rain"], () => gba.Badges, value => gba.Badges = value);
                break;
            case SAV4HGSS hgss:
                Add("Johto badges", Johto, () => hgss.Badges, value => hgss.Badges = (byte)value);
                Add("Kanto badges", Kanto, () => hgss.Badges16, value => hgss.Badges16 = value);
                break;
            case SAV4 sinnoh:
                Add("Badges", ["Coal", "Forest", "Cobble", "Fen", "Relic", "Mine", "Icicle", "Beacon"], () => sinnoh.Badges, value => sinnoh.Badges = (byte)value);
                break;
            case SAV5 bw:
                Add("Badges", bw is SAV5B2W2
                    ? ["Basic", "Toxic", "Insect", "Bolt", "Quake", "Jet", "Legend", "Wave"]
                    : ["Trio", "Basic", "Insect", "Bolt", "Quake", "Jet", "Freeze", "Legend"], () => bw.Misc.Badges, value => bw.Misc.Badges = value);
                break;
        }

        void Add(string title, string[] names, Func<int> get, Action<int> set)
        {
            var section = form.Section(title);
            var prefix = title == "Kanto badges" ? "kanto" : "badge";
            for (var i = 0; i < names.Length; i++)
            {
                var bit = 1 << i;
                section.Fields.Add(form.Bool($"{prefix}{i}", names[i], (get() & bit) != 0, on => set(on ? get() | bit : get() & ~bit)));
            }
        }
    }

    private void AddOptions(FormBuilder form)
    {
        switch (save)
        {
            case SAV1 rby:
                var options = form.Section("Options",
                    form.Bool("effects", "Battle effects", rby.BattleEffects, on => rby.BattleEffects = on),
                    form.Choice("style", "Battle style", rby.BattleStyleSwitch ? 0 : 1, BattleStyles, style => rby.BattleStyleSwitch = style == 0),
                    form.Choice("textSpeed", "Text speed", rby.TextSpeed, TextSpeeds12, speed => rby.TextSpeed = speed)).Fields;
                if (!rby.Version.Contains(GameVersion.YW))
                    break;
                options.Add(form.Choice("sound", "Sound", rby.Sound, FormBuilder.Items("Mono", "Stereo", "Left", "Right"), sound => rby.Sound = sound));
                form.Section("Pikachu",
                    form.Int("friendship", "Friendship", rby.PikaFriendship, 0, byte.MaxValue, value => rby.PikaFriendship = (byte)value),
                    form.Int("beach", "Best score at Pikachu's Beach", rby.PikaBeachScore, 0, 9999, value => rby.PikaBeachScore = (ushort)value));
                break;
            case SAV2 gsc:
                form.Section("Options",
                    form.Bool("effects", "Battle effects", gsc.BattleEffects, on => gsc.BattleEffects = on),
                    form.Choice("style", "Battle style", gsc.BattleStyleSwitch ? 0 : 1, BattleStyles, style => gsc.BattleStyleSwitch = style == 0),
                    form.Choice("textSpeed", "Text speed", gsc.TextSpeed, TextSpeeds12, speed => gsc.TextSpeed = speed),
                    form.Choice("sound", "Sound", gsc.Sound > 0 ? 1 : 0, FormBuilder.Items("Mono", "Stereo"), sound => gsc.Sound = sound > 0 ? 2 : 0));
                break;
            case SAV3 gba:
                var small = gba.SmallBlock;
                form.Section("Options",
                    form.Bool("effects", "Battle effects", !small.OptionBattleScene, on => small.OptionBattleScene = !on),
                    form.Choice("style", "Battle style", small.OptionBattleStyle ? 1 : 0, BattleStyles, style => small.OptionBattleStyle = style == 1),
                    form.Choice("textSpeed", "Text speed", small.TextSpeed & 3, TextSpeeds3, speed => small.TextSpeed = speed),
                    form.Choice("sound", "Sound", small.OptionSound ? 1 : 0, FormBuilder.Items("Mono", "Stereo"), sound => small.OptionSound = sound == 1));
                break;
        }
    }

    private void AddPlace(FormBuilder form)
    {
        var origin = form.Section("Geonet");
        if (save is SAV4 dp)
        {
            AddCountry(form, origin.Fields, dp.Country, dp.Region, value => dp.Country = value, value => dp.Region = value);
            var position = form.Section("Position on the map").Fields;
            position.Add(form.Int("m", "Map", dp.M, 0, ushort.MaxValue, value => dp.M = (int)value));
            position.Add(form.Int("x", "X", dp.X, 0, ushort.MaxValue, value => dp.X = (int)value));
            position.Add(form.Int("z", "Z", dp.Z, 0, ushort.MaxValue, value => dp.Z = (int)value));
            position.Add(form.Int("y", "Y", dp.Y, 0, ushort.MaxValue, value => dp.Y = (int)value));
        }
        else if (save is SAV5 bw)
        {
            AddCountry(form, origin.Fields, bw.Country, bw.Region, value => bw.Country = value, value => bw.Region = value);
            var place = bw.PlayerPosition;
            form.Section("Position on the map",
                form.Int("m", "Map", place.M, 0, ushort.MaxValue, value => place.M = (int)value),
                form.Int("x", "X", place.X, 0, ushort.MaxValue, value => place.X = (int)value),
                form.Int("z", "Z", place.Z, 0, ushort.MaxValue, value => place.Z = (int)value),
                form.Int("y", "Y", place.Y, 0, ushort.MaxValue, value => place.Y = (int)value));
        }
    }

    private void AddCountry(FormBuilder form, List<FormField> fields, int country, int region, Action<int> setCountry, Action<int> setRegion)
    {
        fields.Add(form.Choice("country", "Country", country, Lists.OldCountries(save.Generation), value =>
        {
            setCountry(value);
            if (value != country)
                setRegion(0); // regions of another country mean nothing here
        }));
        fields.Add(form.Choice("region", "Region", region, Lists.OldRegions(save.Generation, country), setRegion));
    }

    /// <summary>A moment stored as seconds since the start of 2000.</summary>
    private static void AddDate(FormBuilder form, string title, string id, uint seconds, Action<uint> set)
    {
        var moment = Start.AddSeconds(seconds);
        form.Section(title,
            form.Date($"{id}Date", "Date", DateOnly.FromDateTime(moment), date => Set((date ?? DateOnly.FromDateTime(Start)).ToDateTime(TimeOnly.FromDateTime(moment)))),
            form.Time($"{id}Time", "Time", TimeOnly.FromDateTime(moment), time => Set(DateOnly.FromDateTime(moment).ToDateTime(time))));

        void Set(DateTime value)
        {
            var total = (value - Start).TotalSeconds;
            if (total > uint.MaxValue)
                throw Invalid("The game cannot store a date after 6 February 2136.");
            set((uint)total);
        }
    }

    private static readonly DateTime Start = new(2000, 1, 1);

    private void AddName(FormBuilder form)
    {
        GetTrash trash = save switch
        {
            SAV1 s => () => s.OriginalTrainerTrash,
            SAV2 s => () => s.OriginalTrainerTrash,
            SAV3 s => () => s.SmallBlock.OriginalTrainerTrash,
            SAV3Colosseum s => () => s.OriginalTrainerTrash,
            SAV3XD s => () => s.OriginalTrainerTrash,
            SAV4 s => () => s.OriginalTrainerTrash,
            SAV5 s => () => s.PlayerData.OriginalTrainerTrash,
            _ => throw NoPage(),
        };
        var length = trash().Length;
        var section = form.Section("Name",
            form.Text("ot", "Text", save.OT, save.MaxStringLengthTrainer, SetName, SpecialText.GetCharacters(save.Context)),
            form.Bytes("otBytes", "Stored bytes", Convert.ToHexString(trash()), length * 2, hex => Convert.FromHexString(hex).CopyTo(trash())));
        section.Actions.Add(form.Action("otClear", "Clear what is behind the text", () =>
        {
            Span<byte> text = stackalloc byte[length];
            var written = save.SetString(text, save.OT, save.OT.Length, StringConverterOption.None);
            trash()[Math.Min(written, length)..].Clear();
        }));
    }
}
