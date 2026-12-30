using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Join Avenue of Black 2 and White 2 with its shops and visitors, from SAV_JoinAvenue.cs.</summary>
internal sealed partial class JoinAvenueForm(SAV5B2W2 save) : SaveForm
{
    private const string VisitorPage = "visitors", FanPage = "fans", ShopPage = "shops", AssistantPage = "assistants", SelfPage = "self", MemoryPage = "memory";

    private JoinAvenue5 Avenue => save.JoinAvenue;

    public override IReadOnlyList<PageInfo> Pages { get; } =
    [
        new(Main, "Avenue"), new(ShopPage, "Shops"), new(VisitorPage, "Visitors"), new(FanPage, "Fans"), new(AssistantPage, "Assistants"),
        new(SelfPage, "You"), new(MemoryPage, "Met Today"),
    ];

    public override void Add(FormBuilder form, string page)
    {
        switch (page.Split(':')[0])
        {
            case Main:
                AddAvenue(form);
                break;
            case ShopPage:
                AddPeople(form, "shop", JoinAvenue5.OccupantCount, Avenue.GetOccupant, person => DescribeShop(person.ShopType, person.ShopRank));
                break;
            case VisitorPage:
                AddPeople(form, "visitor", JoinAvenue5.VisitorCount, Avenue.GetVisitor, person => person.Origin == 0 ? "From the game" : "Player");
                break;
            case FanPage:
                AddPeople(form, "fan", JoinAvenue5.FanCount, Avenue.GetFan, fan => fan.Species < GameInfo.Strings.specieslist.Length ? GameInfo.Strings.specieslist[fan.Species] : "");
                break;
            case AssistantPage:
                AddPeople(form, "assistant", JoinAvenue5.AssistantCount, Avenue.GetAssistant, _ => "");
                break;
            case SelfPage:
                AddPerson(form, Avenue.Self, "you");
                break;
            case MemoryPage:
                AddMemory(form, Avenue.Settings);
                break;
            case "shop":
                AddOne(form, page, ShopPage, "Shop", JoinAvenue5.OccupantCount, Avenue.GetOccupant);
                break;
            case "visitor":
                AddOne(form, page, VisitorPage, "Visitor", JoinAvenue5.VisitorCount, Avenue.GetVisitor);
                break;
            case "fan":
                AddOne(form, page, FanPage, "Fan", JoinAvenue5.FanCount, Avenue.GetFan);
                break;
            case "assistant":
                AddOne(form, page, AssistantPage, "Assistant", JoinAvenue5.AssistantCount, Avenue.GetAssistant);
                break;
            default:
                throw NoPage();
        }
    }

    // The avenue

    private void AddAvenue(FormBuilder form)
    {
        const int maxName = 20;
        var settings = Avenue.Settings;
        form.Section("",
            AddText(form, "name", "Name", settings.Name, maxName, name => settings.Name = name),
            AddText(form, "title", "What people call you", settings.PlayerTitle, maxName, title => settings.PlayerTitle = title),
            form.Int("rank", "Rank", settings.Rank, 0, JoinAvenueSettings5.MaxAvenueRank, rank => settings.Rank = (ushort)rank),
            form.Int("experience", "Points", settings.Experience, 0, uint.MaxValue, points => settings.Experience = (uint)points),
            form.Choice("ceiling", "Colour of the roof", (int)settings.CeilingColor, FormBuilder.Items("Orange", "Purple", "Blue", "Green"),
                color => settings.CeilingColor = (JoinAvenueCeilingColor5)color));
        form.Section("Promotion",
            form.Bool("promotion", "Is running", settings.IsPromotionActive, on => settings.IsPromotionActive = on),
            form.Int("promotionDays", "Days since it began", settings.PromotionDaysElapsed, 0, ushort.MaxValue, days => settings.PromotionDaysElapsed = (ushort)days,
                $"It lasts {JoinAvenueSettings5.PromotionDaysMax} days"));
        form.Section("Other",
            form.Bool("script", "Script flag", Avenue.ScriptFlag, on => Avenue.ScriptFlag = on),
            form.Int("visitorCount", "Places for visitors", Avenue.CountVisitor, 0, JoinAvenue5.VisitorCount, count => Avenue.CountVisitor = (uint)count),
            form.Int("fanCount", "Places for fans", Avenue.CountFan, 0, JoinAvenue5.FanCount, count => Avenue.CountFan = (uint)count),
            form.Hex("flags", "Flags", settings.Flags, 8, value => settings.Flags = (uint)value),
            form.Hex("seed", "Seed", settings.Seed, 8, value => settings.Seed = (uint)value));
    }

    private static void AddMemory(FormBuilder form, JoinAvenueSettings5 settings)
    {
        const int max = JoinAvenueSettings5.CountVisitingPlayersRemembered;
        form.Section("",
            form.Int("playerCount", "Players met today", settings.VisitingPlayerDatabaseCount, 0, max, count => settings.VisitingPlayerDatabaseCount = (ushort)count),
            form.Int("playerNext", "Place for the next one", settings.VistiingPlayerDatabaseInsertIndex, 0, max - 1, index => settings.VistiingPlayerDatabaseInsertIndex = (ushort)index))
            .Actions.Add(form.Action("forget", "Forget all", settings.ResetPlayerVisitList, "Forget who visited today?"));
        var table = form.Table("Players", "Trainer ID", "Secret ID");
        for (var i = 0; i < max; i++)
        {
            var index = i;
            var id = settings.GetVisitingPlayerTrainerID(i);
            table.Rows.Add(new FormRow($"{i + 1}",
            [
                form.Int($"tid{i}", $"Trainer ID {i + 1}", id & ushort.MaxValue, 0, ushort.MaxValue, value => settings.SetVisitingPlayerTrainerID(index, (id & ~(uint)ushort.MaxValue) | (uint)value)),
                form.Int($"sid{i}", $"Secret ID {i + 1}", id >> 16, 0, ushort.MaxValue, value => settings.SetVisitingPlayerTrainerID(index, (id & ushort.MaxValue) | ((uint)value << 16))),
            ]));
        }
    }

    // People

    private static void AddPeople<T>(FormBuilder form, string page, int count, Func<int, T> get, Func<T, string> describe) where T : IJoinAvenueEntity5 =>
        form.Section("", [.. Enumerable.Range(0, count).Select(i =>
        {
            var person = get(i);
            var name = person.Name.Trim();
            return FormBuilder.Link($"{page}:{i}", $"{i + 1}. {(name.Length == 0 ? "Nobody" : name)}", name.Length == 0 ? null : describe(person));
        })]);

    private void AddOne<T>(FormBuilder form, string page, string parent, string title, int count, Func<int, T> get) where T : IJoinAvenueEntity5
    {
        var index = GetNumber(page, count);
        (form.Title, form.Parent) = ($"{title} {index + 1}", parent);
        AddPerson(form, get(index), $"{index + 1:00}_{get(index).Name}");
    }

    private void AddPerson(FormBuilder form, IJoinAvenueEntity5 person, string fileName)
    {
        const int maxName = 7, maxPhrase = 8;
        var general = form.Section("",
            AddText(form, "name", "Name", person.Name, maxName, name => person.Name = name),
            form.Choice("gender", "Gender", person.Gender, FormBuilder.Items("Male", "Female"), gender => person.Gender = (byte)gender),
            form.Int("tid", "Trainer ID", person.TID16, 0, ushort.MaxValue, id => person.TID16 = (ushort)id),
            form.Choice("version", "Game", person.Version, "battleGames", version => person.Version = (byte)version),
            form.Choice("language", "Language", person.Language, GameInfo.LanguageDataSource(5, EntityContext.Gen5), language => person.Language = (byte)language),
            form.Choice("country", "Country", person.Country, Lists.OldCountries(5), country =>
            {
                if (country != person.Country)
                    (person.Country, person.Subregion) = ((byte)country, 0);
            }),
            form.Choice("region", "Region", person.Subregion, Lists.OldRegions(5, person.Country), region => person.Subregion = (byte)region),
            form.Int("hours", "Hours played", person.PlayedHours, 0, 999, hours => person.PlayedHours = (ushort)hours),
            form.Int("minutes", "Minutes played", person.PlayedMinutes, 0, 59, minutes => person.PlayedMinutes = (byte)minutes),
            form.Int("sprite", "Look", person.Sprite, 0, ushort.MaxValue, sprite => person.Sprite = (ushort)sprite)).Actions;
        general.Add(form.ImportAction("import", "Import", (_, data) =>
        {
            if (data.Length != person.Write().Length)
            {
                throw Invalid(data.Length is JoinAvenueVisitor5.SIZE or JoinAvenueFan5.SIZE or JoinAvenueAssistant5.SIZE
                    ? "This file is for another kind of person." : "This is not a file with somebody from Join Avenue.");
            }
            person.CopyFrom(person switch
            {
                JoinAvenueVisitor5 => new JoinAvenueVisitor5(data),
                JoinAvenueFan5 => new JoinAvenueFan5(data),
                _ => new JoinAvenueAssistant5(data),
            });
        }));
        general.Add(form.ExportAction("export", "Export", () => new FormFile($"{fileName}.{person.FileExtension}", person.Write().ToArray())));

        form.Section("Phrases",
            AddText(form, "shout", "Shout", person.Shout, maxPhrase, text => person.Shout = text),
            AddText(form, "greeting", "Greeting", person.Greeting, maxPhrase, text => person.Greeting = text),
            AddText(form, "farewell", "Farewell", person.Farewell, maxPhrase, text => person.Farewell = text));

        var met = form.Section("Meeting",
            form.Date("met", "Met", GetDate(2000 + person.MetYear, person.MetMonth, person.MetDay), date =>
            {
                CheckYear(date);
                (person.MetYear, person.MetMonth, person.MetDay) = date is { } day ? ((byte)(day.Year - 2000), (byte)day.Month, (byte)day.Day) : ((byte)0, (byte)0, (byte)0);
            }),
            form.Bool("spoke", "Talked today", person.IsInteractedToday, on => person.IsInteractedToday = on)).Fields;
        switch (person)
        {
            case JoinAvenueVisitor5 visitor:
                met.Add(form.Int("metHour", "Hour", visitor.MetHour, 0, 23, hour => visitor.MetHour = (byte)hour));
                met.Add(form.Int("metMinute", "Minute", visitor.MetMinute, 0, 59, minute => visitor.MetMinute = (byte)minute));
                AddVisitor(form, visitor);
                break;
            case JoinAvenueFan5 fan:
                AddFan(form, fan);
                break;
            case JoinAvenueAssistant5 assistant:
                form.Section("Position",
                    AddByte("position0", "First value", assistant.Position0, value => assistant.Position0 = value),
                    AddByte("position1", "Second value", assistant.Position1, value => assistant.Position1 = value),
                    AddByte("position2", "Third value", assistant.Position2, value => assistant.Position2 = value),
                    AddByte("position3", "Unused value", assistant.PositionUnused, value => assistant.PositionUnused = value));
                break;
        }
        form.Section("Unknown values",
            form.Int("unknown22", "0x22", person.Unknown22, 0, 15, value => person.Unknown22 = (byte)value),
            AddByte("unknown23", "0x23", person.Unused23, value => person.Unused23 = value),
            AddByte("unknown26", "0x26", person.Unknown26, value => person.Unknown26 = value),
            AddByte("unknown27", "0x27", person.Unknown27, value => person.Unknown27 = value),
            form.Hex("personSeed", "Seed", person.Seed, 8, value => person.Seed = (uint)value));

        FormField AddByte(string id, string label, byte value, Action<byte> set) => form.Int(id, label, value, 0, byte.MaxValue, number => set((byte)number));
    }

    /// <summary>Setting a text also clears what is behind its end, so it only happens for a change.</summary>
    private static FormField AddText(FormBuilder form, string id, string label, string text, int maxLength, Action<string> set) =>
        form.Text(id, label, text, maxLength, changed =>
        {
            if (changed != text)
                set(changed);
        });

    private static DateOnly? GetDate(int year, int month, int day) =>
        month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month) ? new DateOnly(year, month, day) : null;

    private static void CheckYear(DateOnly? date)
    {
        if (date is { Year: < 2000 or > 2099 })
            throw Invalid("Enter a date from 2000 to 2099.");
    }
}
