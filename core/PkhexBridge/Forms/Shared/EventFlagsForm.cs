using System.Numerics;
using PKHeX.Core;

namespace PkhexBridge;

internal static class EventFlagsForm
{
    public static SaveForm Create(SaveFile save, OpenedSave opened) => save switch
    {
        SAV1 rby => new EventResetForm(rby),
        SAV2 gsc => new EventFlagsForm<SAV2, byte>(save, gsc, opened, other => other as SAV2),
        _ => new EventFlagsForm<IEventFlag37, ushort>(save, GetWork(save)!, opened, GetWork),
    };

    private static IEventFlag37? GetWork(SaveFile save) => save as IEventFlag37 ?? (save as IEventFlagProvider37)?.EventWork;
}

/// <summary>Event flags and constants, from SAV_EventFlags.cs and SAV_EventFlags2.cs.</summary>
/// <param name="getBlock">Gets the events of another save, to compare with. Null if it has none of this kind.</param>
internal sealed class EventFlagsForm<TSave, TWork>(SaveFile save, TSave block, OpenedSave opened, Func<SaveFile, TSave?> getBlock) : SaveForm
    where TSave : class, IEventFlagArray, IEventWorkArray<TWork>
    where TWork : unmanaged, INumber<TWork>, IMinMaxValue<TWork>
{
    private const int AllTypes = -1;

    private readonly EventWorkspace<TSave, TWork> _events = new(block, GetVersion(save));
    private int _flagType = AllTypes;
    private int _valueType = AllTypes;
    private int _flag;
    private int _value;
    private IReadOnlyList<(string Title, IReadOnlyList<string> Lines)>? _differences;

    public override IReadOnlyList<PageInfo> Pages { get; } = [new(Main, "Flags"), new("values", "Values"), new("compare", "Compare")];

    public override void Finish() => _events.Save();

    public override void Continue(SaveForm earlier)
    {
        var form = (EventFlagsForm<TSave, TWork>)earlier;
        (_flagType, _valueType, _flag, _value, _differences) = (form._flagType, form._valueType, form._flag, form._value, form._differences);
    }

    public override void Add(FormBuilder form, string page)
    {
        switch (page)
        {
            case Main:
                AddFlags(form);
                break;
            case "values":
                AddValues(form);
                break;
            case "compare":
                AddComparison(form);
                break;
            default:
                throw NoPage();
        }
    }

    /// <summary>Which names to use. They are the same for all versions of these games.</summary>
    private static GameVersion GetVersion(SaveFile save) => save switch
    {
        SAV6AODemo => GameVersion.ORAS,
        SAV4HGSS => GameVersion.HGSS,
        _ => save.Version,
    };

    private static string GetTitle(NamedEventType type) => type switch
    {
        NamedEventType.HiddenItem => "Hidden items",
        NamedEventType.TrainerToggle => "Trainers",
        NamedEventType.StoryProgress => "Story",
        NamedEventType.FlyToggle => "Places to fly to",
        NamedEventType.Misc => "Miscellaneous",
        NamedEventType.Statistic => "Statistics",
        NamedEventType.Achievement => "Achievements",
        NamedEventType.UsefulFeature => "Useful features",
        NamedEventType.EventEncounter => "Special encounters",
        NamedEventType.GiftAvailable => "Gifts",
        NamedEventType.Rebattle => "Rematches",
        _ => "Other",
    };

    private static void AddTypes(FormBuilder form, IEnumerable<NamedEventValue> labels, int type, Action<int> set)
    {
        var types = labels.Select(label => label.Type).Distinct().Order().ToList();
        if (types.Count < 2)
            return;
        form.Section("", form.Choice("type", "Show", type, [new ComboItem("All", AllTypes), .. types.Select(t => new ComboItem(GetTitle(t), (int)t))], chosen =>
        {
            set(chosen);
            form.OnlyView = true;
        }));
    }

    private void AddFlags(FormBuilder form)
    {
        form.Section("Any flag",
            form.Int("flag", "Number", _flag, 0, _events.Flags.Length - 1, number =>
            {
                _flag = (int)number;
                form.OnlyView = true;
            }),
            form.Bool("custom", $"Flag {_flag} is set", _events.Flags[_flag], on => _events.Flags[_flag] = on));

        var labels = _events.Labels.Flag;
        AddTypes(form, labels, _flagType, type => _flagType = type);
        var known = form.Section(labels.Count == 0 ? "No flag of this game is known yet" : "Known flags");
        foreach (var label in form.Find(labels.Where(label => _flagType == AllTypes || (int)label.Type == _flagType), Describe))
            known.Fields.Add(form.Bool($"flag{label.Index}", Describe(label), _events.Flags[label.Index], on => _events.Flags[label.Index] = on));
    }

    private static string Describe(NamedEventValue label) => $"{label.Index:0000} {label.Name}";

    private void AddValues(FormBuilder form)
    {
        var labels = _events.Labels.Work;
        var values = _events.Values;
        if (values.Length > 0)
        {
            form.Section("Any value",
                form.Int("value", "Number", _value, 0, values.Length - 1, number =>
                {
                    _value = (int)number;
                    form.OnlyView = true;
                }),
                AddValue(form, "custom", $"Value {_value}", _value));
        }
        AddTypes(form, labels, _valueType, type => _valueType = type);
        if (labels.Count == 0)
        {
            form.Lines("", ["No value of this game is known yet."]);
            return;
        }
        var table = form.Table("Known values", "Meaning", "Value");
        foreach (var label in form.Find(labels.Where(label => _valueType == AllTypes || (int)label.Type == _valueType), Describe))
        {
            var number = AddValue(form, $"value{label.Index}", $"{label.Name}, value", label.Index);
            table.Rows.Add(new FormRow(Describe(label), [AddMeaning(form, label), number]));
        }
    }

    private FormField AddValue(FormBuilder form, string id, string label, int index) =>
        form.Int(id, label, long.CreateChecked(_events.Values[index]), 0, long.CreateChecked(TWork.MaxValue), value => _events.Values[index] = TWork.CreateChecked(value));

    /// <summary>The known values by name. The first one stands for every other value.</summary>
    private FormField? AddMeaning(FormBuilder form, NamedEventWork label)
    {
        if (label.PredefinedValues.All(value => value.IsCustom))
            return null;
        var current = int.CreateChecked(_events.Values[label.Index]);
        var meanings = label.PredefinedValues.Where(value => value.IsCustom || long.CreateChecked(TWork.MaxValue) >= value.Value)
            .Select(value => new ComboItem(value.IsCustom ? "Other" : value.Name, value.Value)).ToList();
        var known = meanings.Exists(meaning => meaning.Value == current) ? current : NamedEventConst.CustomMagicValue;
        return form.Choice($"meaning{label.Index}", $"{label.Name}, meaning", known, meanings, chosen =>
            _events.Values[label.Index] = chosen == NamedEventConst.CustomMagicValue ? TWork.Zero : TWork.CreateChecked(chosen));
    }

    private void AddComparison(FormBuilder form)
    {
        var section = form.Section("Differences to another save");
        section.Fields.Add(FormBuilder.Info("about", "What it is for", "Choose a save of the same game from another moment to see which flags and values are different here."));
        section.Actions.Add(form.ImportAction("compare", "Choose a save", (name, data) =>
        {
            Compare(name, data);
            form.OnlyView = true;
        }));
        foreach (var (title, lines) in _differences ?? [])
            form.Lines(title, lines.Count > 0 ? lines : ["None"]);
    }

    private void Compare(string name, byte[] data)
    {
        var other = SaveReader.Open(data, name, opened);
        if (getBlock(other) is not { } before || before.GetType() != block.GetType())
            throw Invalid("This save is from another game.");
        if (other.Version != save.Version)
            throw Invalid($"This save is from another version: {GameInfo.GetVersionName(other.Version)}.");

        var flags = before.GetEventFlags();
        var flagNames = _events.Labels.Flag.ToDictionary(label => label.Index, label => label.Name);
        var values = before.GetAllEventWork();
        var valueNames = _events.Labels.Work.ToDictionary(label => label.Index, label => label.Name);
        _differences =
        [
            ($"Only set here, not in {name}", List(on: true)),
            ($"Only set in {name}, not here", List(on: false)),
            ($"Values in {name} and here", [.. Enumerable.Range(0, values.Length).Where(i => values[i] != _events.Values[i])
                .Select(i => $"{Name(i, valueNames)}: {values[i]} → {_events.Values[i]}")]),
        ];

        List<string> List(bool on) => [.. Enumerable.Range(0, flags.Length).Where(i => flags[i] != _events.Flags[i] && _events.Flags[i] == on).Select(i => Name(i, flagNames))];
        static string Name(int index, Dictionary<int, string> names) => names.TryGetValue(index, out var known) ? $"{index:0000} {known}" : $"{index:0000}";
    }
}
