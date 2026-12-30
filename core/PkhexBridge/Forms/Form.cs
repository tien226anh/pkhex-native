using System.Text.Json;
using System.Text.Json.Nodes;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>One page of fields. The app draws it without knowing what the fields mean.</summary>
internal sealed record FormPage(string Id, IReadOnlyList<FormSection> Sections);

/// <param name="Text">Read-only lines.</param>
internal sealed record FormSection(
    string Title, List<FormField> Fields, List<FormAction> Actions, FormTable? Table = null, IReadOnlyList<string>? Text = null);

internal sealed record FormTable(IReadOnlyList<string> Columns, List<FormRow> Rows);

/// <param name="Cells">One per column. Null leaves a gap.</param>
internal sealed record FormRow(string Label, IReadOnlyList<FormField?> Cells);

/// <param name="Kind">info, int, text, hex, bool, choice or date.</param>
/// <param name="Display">The name of the value, for choices, or an explanation of it.</param>
/// <param name="List">Where to get the options, for long lists. Short ones are in <paramref name="Options"/>.</param>
/// <param name="Characters">Special characters of the game, by code point. Some have no picture outside the game, only a name.</param>
/// <param name="Mark">A short remark such as "Illegal".</param>
internal sealed record FormField(
    string Id, string Label, string Kind, JsonNode? Value = null, string? Display = null,
    long? Min = null, long? Max = null, int? MaxLength = null,
    string? List = null, IReadOnlyList<FormOption>? Options = null, IReadOnlyList<FormOption>? Characters = null, string? Mark = null, bool Disabled = false);

internal sealed record FormOption(int Value, string Text);

/// <param name="Confirm">What the action will do, for the user to agree to first.</param>
internal sealed record FormAction(string Id, string Label, string? Confirm = null, bool Disabled = false);

/// <summary>Creates fields together with the code that applies a new value.</summary>
internal sealed class FormBuilder(Func<string, IReadOnlyList<ComboItem>> getList)
{
    private readonly Dictionary<string, Action<JsonElement>> _setters = [];
    private readonly Dictionary<string, Action> _actions = [];
    private readonly List<FormSection> _sections = [];

    public FormPage Build(string id) => new(id, _sections);

    public void Set(string id, JsonElement value)
    {
        if (!_setters.TryGetValue(id, out var set))
            throw new BridgeException("invalid_field", "This field cannot be changed here.");
        try
        {
            set(value);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            throw Invalid("This value does not fit the field.");
        }
    }

    public void Run(string id)
    {
        if (!_actions.TryGetValue(id, out var run))
            throw new BridgeException("invalid_action", "This is not possible at the moment.");
        run();
    }

    private static BridgeException Invalid(string message) => new("invalid_value", message);

    public FormSection Section(string title = "", params ReadOnlySpan<FormField> fields)
    {
        var section = new FormSection(title, [.. fields], []);
        _sections.Add(section);
        return section;
    }

    public void Lines(string title, IReadOnlyList<string> text) => _sections.Add(new FormSection(title, [], [], null, text));

    public FormTable Table(string title, params string[] columns)
    {
        var table = new FormTable(columns, []);
        _sections.Add(new FormSection(title, [], [], table));
        return table;
    }

    public static FormField Info(string id, string label, string text) => new(id, label, "info", text);

    /// <summary>A number. Numbers outside the limits become the nearest limit, as in PKHeX.</summary>
    public FormField Int(string id, string label, long value, long min, long max, Action<long> set, string? display = null, string? mark = null, bool disabled = false)
    {
        _setters.Add(id, json => set(Math.Clamp(json.GetInt64(), min, max)));
        return new FormField(id, label, "int", value, display, min, max, Mark: mark, Disabled: disabled);
    }

    public FormField Text(string id, string label, string value, int maxLength, Action<string> set, IReadOnlyList<FormOption>? characters = null, string? mark = null)
    {
        _setters.Add(id, json =>
        {
            var text = json.GetString() ?? "";
            if (text.Length > maxLength)
                throw Invalid($"{label} can have at most {maxLength} characters.");
            set(text);
        });
        return new FormField(id, label, "text", value, MaxLength: maxLength, Characters: characters, Mark: mark);
    }

    /// <summary>A number shown with a fixed number of hexadecimal digits.</summary>
    public FormField Hex(string id, string label, ulong value, int digits, Action<ulong> set, string? display = null) =>
        Bytes(id, label, value.ToString($"X{digits}"), digits, text => set(Convert.ToUInt64(text, 16)), display);

    /// <summary>Raw data as hexadecimal digits, always of the same length.</summary>
    public FormField Bytes(string id, string label, string value, int digits, Action<string> set, string? display = null)
    {
        _setters.Add(id, json =>
        {
            var text = json.GetString() ?? "";
            if (text.Length > digits || !text.All(char.IsAsciiHexDigit))
                throw Invalid($"{label} needs {digits} digits from 0 to 9 and A to F.");
            set(text.PadLeft(digits, '0'));
        });
        return new FormField(id, label, "hex", value, display, MaxLength: digits);
    }

    public FormField Bool(string id, string label, bool value, Action<bool> set, string? mark = null, bool disabled = false)
    {
        if (!disabled)
            _setters.Add(id, json => set(json.GetBoolean()));
        return new FormField(id, label, "bool", value, Mark: mark, Disabled: disabled);
    }

    /// <summary>A date, or null when there is none.</summary>
    public FormField Date(string id, string label, DateOnly? value, Action<DateOnly?> set)
    {
        _setters.Add(id, json =>
        {
            if (json.ValueKind == JsonValueKind.Null)
                set(null);
            else if (DateOnly.TryParseExact(json.GetString(), "yyyy-MM-dd", out var date) && date.Year is >= 2000 and <= 2255)
                set(date);
            else
                throw Invalid("Enter a date from 2000 on, like 2024-02-27.");
        });
        return new FormField(id, label, "date", value?.ToString("yyyy-MM-dd"));
    }

    /// <summary>A choice from a short list that is sent along.</summary>
    public FormField Choice(string id, string label, int value, IReadOnlyList<ComboItem> items, Action<int> set, string? mark = null)
    {
        AddChoice(id, value, items, set);
        return new FormField(id, label, "choice", value, Name(items, value), Options: [.. items.Select(i => new FormOption(i.Value, i.Text))], Mark: mark);
    }

    /// <summary>A choice from a long list, which the app fetches by name when it is needed.</summary>
    public FormField Choice(string id, string label, int value, string list, Action<int> set, string? mark = null)
    {
        var items = getList(list);
        AddChoice(id, value, items, set);
        return new FormField(id, label, "choice", value, Name(items, value), List: list, Mark: mark);
    }

    private void AddChoice(string id, int value, IReadOnlyList<ComboItem> items, Action<int> set) =>
        _setters.Add(id, json =>
        {
            var chosen = json.GetInt32();
            if (chosen != value && items.All(item => item.Value != chosen))
                throw Invalid("This is not one of the options.");
            set(chosen);
        });

    /// <summary>Values without a name are shown as their number and stay unchanged.</summary>
    private static string Name(IReadOnlyList<ComboItem> items, int value)
    {
        foreach (var item in items)
        {
            if (item.Value == value)
                return item.Text;
        }
        return $"#{value}";
    }

    public FormAction Action(string id, string label, Action run, string? confirm = null)
    {
        _actions.Add(id, run);
        return new FormAction(id, label, confirm);
    }

    /// <summary>An action that has nothing to do at the moment.</summary>
    public static FormAction NoAction(string id, string label) => new(id, label, Disabled: true);

    public static IReadOnlyList<ComboItem> Items(params IEnumerable<string> names) => [.. names.Select((name, index) => new ComboItem(name, index))];
}
