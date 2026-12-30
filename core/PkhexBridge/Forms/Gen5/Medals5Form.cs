using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The medals and the habitat list of Black 2 and White 2, from SAV_Medals5.cs.</summary>
internal sealed class Medals5Form(SAV5B2W2 save) : SaveForm
{
    private const string HabitatPage = "habitats";

    private readonly string[] _names = Util.GetStringList("medals", GameInfo.CurrentLanguage);
    private readonly string[] _types = Util.GetStringList("medal_types", GameInfo.CurrentLanguage);

    private static readonly ComboItem[] States = [new("Not received", 0), new("Hint ready", 1), new("Hint received", 2), new("Medal ready", 3), new("Received", 4)];
    private static readonly IReadOnlyList<ComboItem> Ranks = FormBuilder.Items("None", "Rookie Medalist", "Elite Medalist", "Master Medalist", "Legend Medalist");
    private static readonly IReadOnlyList<ComboItem> Completions = FormBuilder.Items("Nothing", "All seen", "All caught", "Complete");

    private static readonly DateOnly FirstDate = new(2000, 1, 1), LastDate = new(2099, 12, 31);

    public override IReadOnlyList<PageInfo> Pages { get; } = [new(Main, "Medals"), new(HabitatPage, "Habitat List")];

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddMedals(form);
        else if (page == HabitatPage)
            AddHabitats(form, save.Medals.HabitatList);
        else if (page.StartsWith("medal:"))
            AddMedal(form, GetNumber(page, _names.Length));
        else
            throw NoPage();
    }

    private void AddMedals(FormBuilder form)
    {
        var medals = save.Medals;
        var general = form.Section("",
            FormBuilder.Info("received", "Received", $"{medals.GetCountObtained()} of {_names.Length}"),
            form.Choice("rank", "Rank", (int)medals.Rank, Ranks, rank => medals.Rank = (MedalRank5)rank, medals.Rank == medals.CalculateRank() ? null : "Does not fit the medals"),
            form.Choice("pinned", "Shown on the Trainer Card", medals.PinnedMedal,
                [new("None", MedalList5.PinnedMedalNone), .. _names.Select((name, i) => new ComboItem(name, i))], medal => medals.PinnedMedal = (byte)medal),
            form.Bool("tutorial", "Knows Mr. Medal", medals.IsTutorialComplete, on => medals.IsTutorialComplete = on)).Actions;
        general.Add(form.Action("all", "All medals", () => medals.GiveAll(EncounterDate.GetDateNDS()), "Give every medal that is still missing, with today's date?"));
        general.Add(form.Action("fitRank", "Set the rank by the medals", () => medals.Rank = medals.CalculateRank()));
        general.Add(form.ImportAction("import", "Import", (_, data) =>
        {
            if (data.Length != MedalList5.LengthAllMedals)
                throw Invalid($"The file must have {MedalList5.LengthAllMedals} bytes, not {data.Length}.");
            data.CopyTo(medals.AllMedals);
            form.Message = "The medals were replaced.";
        }));
        general.Add(form.ExportAction("export", "Export", () => new FormFile($"{save.OT} {save.Version}.ml5", medals.AllMedals.ToArray())));

        var table = form.Table("Medals", "State", "More");
        foreach (var i in form.Find(Enumerable.Range(0, _names.Length), i => $"{_names[i]} {GetTypeName(i)}"))
        {
            table.Rows.Add(new FormRow(_names[i],
                [AddState(form, $"state{i}", $"{_names[i]}: state", i), FormBuilder.Link($"medal:{i}", $"More about {_names[i]}")]));
        }
    }

    private string GetTypeName(int medal) => _types[(int)MedalList5.GetMedalType(medal)];

    private FormField AddState(FormBuilder form, string id, string label, int index)
    {
        var medal = save.Medals[index];
        return form.Choice(id, label, (int)medal.State, States, state =>
        {
            medal.State = (MedalState5)state;
            if (medal is { CanHaveDate: true, HasDate: false })
                medal.Date = EncounterDate.GetDateNDS();
        });
    }

    private void AddMedal(FormBuilder form, int index)
    {
        (form.Title, form.Parent) = (_names[index], Main);
        var medal = save.Medals[index];
        var fields = form.Section("",
            FormBuilder.Info("type", "Kind", GetTypeName(index)),
            AddState(form, "state", "State", index),
            form.Bool("unread", "Not looked at yet", medal.IsUnread, on => medal.IsUnread = on)).Fields;
        if (!medal.CanHaveDate)
            return;
        fields.Add(form.Date("date", "Date", GetDate(medal), date =>
        {
            if (date is not { } day || day < FirstDate || day > LastDate)
                throw Invalid("Enter a date from 2000 to 2099.");
            medal.Date = day;
        }));
    }

    /// <summary>A damaged save may have a day that does not exist, which PKHeX cannot show.</summary>
    private static DateOnly? GetDate(Medal5 medal) =>
        medal.Month is >= 1 and <= 12 && medal.Day >= 1 && medal.Day <= DateTime.DaysInMonth(medal.Year, medal.Month) ? medal.Date : null;

    private static void AddHabitats(FormBuilder form, HabitatList5 list)
    {
        var general = form.Section("",
            form.Bool("viewed", "Knows the habitat list", list.IsTutorialViewed, on => list.IsTutorialViewed = on),
            form.Bool("explained", "Knows about complete habitats", list.IsTutorialCompleteCapture, on => list.IsTutorialCompleteCapture = on),
            form.Choice("last", "Shown last", (int)list.LastEncounterType, FormBuilder.Items("Grass", "Surfing", "Fishing"), kind => list.LastEncounterType = (HabitatEncounterType5)kind),
            form.Int("unknown90", "Unknown value 90", list.Unknown90, 0, ushort.MaxValue, value => list.Unknown90 = (ushort)value),
            form.Int("unknown92", "Unknown value 92", list.Unknown92, 0, byte.MaxValue, value => list.Unknown92 = (byte)value)).Actions;
        general.Add(form.Action("complete", "Complete all", list.CompleteAll));
        general.Add(form.Action("clear", "Clear all", () =>
        {
            for (var i = 0; i < HabitatList5.HabitatCount; i++)
                list.GetHabitat(i).Clear();
        }, "Clear the whole habitat list?"));

        // The save does not say which place each number stands for.
        for (var i = 0; i < HabitatList5.HabitatCount; i++)
        {
            var habitat = list.GetHabitat(i);
            form.Section($"Habitat {i}",
                AddCompletion("grass", "Grass", HabitatEncounterType5.Grass), AddCompletion("surf", "Surfing", HabitatEncounterType5.Surf),
                AddCompletion("fish", "Fishing", HabitatEncounterType5.Fish),
                form.Bool($"complete{i}", "Complete", habitat.IsComplete, on => habitat.IsComplete = on));

            FormField AddCompletion(string id, string label, HabitatEncounterType5 kind) =>
                form.Choice($"{id}{i}", label, (int)habitat.GetStatus(kind), Completions, value => habitat.SetStatus(kind, (HabitatCompletion5)value));
        }
    }
}
