using System.Text.Json;
using System.Text.Json.Nodes;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>One page of fields. The app draws it without knowing what the fields mean.</summary>
/// <param name="Title">For pages that are reached from another one, named in <paramref name="Parent"/>.</param>
/// <param name="Found">For pages with a search: how many entries match, which can be more than the page shows.</param>
/// <param name="Lists">Options that several fields of the page share, by the name in <see cref="FormField.List"/>.</param>
internal sealed record FormPage(
    string Id, IReadOnlyList<FormSection> Sections, string? Title = null, string? Parent = null, int? Found = null,
    IReadOnlyDictionary<string, IReadOnlyList<FormOption>>? Lists = null)
{
    /// <summary>
    /// Whether a field shows this value. After setting it, some do not: a choice such as "Add an item" does something
    /// each time instead.
    /// </summary>
    public bool Shows(string field, JsonElement value) => Sections
        .SelectMany(section => section.Fields.Concat(section.Table?.Rows.SelectMany(row => row.Cells).OfType<FormField>() ?? []))
        .FirstOrDefault(shown => shown.Id == field)?.Value?.ToString() == value.ToString();
}

/// <summary>Which part of a long page to show.</summary>
internal sealed record FormView(string Search = "", int Limit = FormView.DefaultLimit)
{
    public const int DefaultLimit = 100;
}

/// <param name="Text">Read-only lines.</param>
internal sealed record FormSection(
    string Title, List<FormField> Fields, List<FormAction> Actions, FormTable? Table = null, IReadOnlyList<string>? Text = null);

internal sealed record FormTable(IReadOnlyList<string> Columns, List<FormRow> Rows);

/// <param name="Cells">One per column. Null leaves a gap.</param>
/// <param name="Picture">Folder and name of a picture, for example "item/4".</param>
/// <param name="Trend">"up" or "down" if something raises or lowers this row, for example a nature.</param>
internal sealed record FormRow(string Label, IReadOnlyList<FormField?> Cells, string? Picture = null, string? Trend = null);

/// <param name="Kind">
/// info, int, text, hex, bool, choice, date, time, page for a link to the page in <paramref name="Value"/>, or picture
/// for a PNG file as base 64. The user can tap a picture unless it is disabled: that sets the number of the pixel,
/// counted from the left of the first line.
/// </param>
/// <param name="Max">The highest number allowed. For info: the value is a number, and this is the end of its scale.</param>
/// <param name="Display">The name of the value, for choices, or an explanation of it.</param>
/// <param name="List">The name of a list with the options: one of the page, or one to fetch. Short ones are in <paramref name="Options"/>.</param>
/// <param name="Characters">Special characters of the game, by code point. Some have no picture outside the game, only a name.</param>
/// <param name="Mark">A short remark such as "Illegal".</param>
/// <param name="Picture">Folder and name of a picture, for example "item/4".</param>
internal sealed record FormField(
    string Id, string Label, string Kind, JsonNode? Value = null, string? Display = null,
    long? Min = null, long? Max = null, int? MaxLength = null,
    string? List = null, IReadOnlyList<FormOption>? Options = null, IReadOnlyList<FormOption>? Characters = null, string? Mark = null, bool Disabled = false,
    string? Picture = null);

internal sealed record FormOption(int Value, string Text);

/// <param name="Confirm">What the action will do, for the user to agree to first.</param>
/// <param name="File">
/// What the action does with a file: "import" needs one from the user, "picture" needs a picture in shades of grey,
/// "colorPicture" one in colour, "export" makes a file, "play" makes a sound to play.
/// </param>
internal sealed record FormAction(string Id, string Label, string? Confirm = null, bool Disabled = false, string? File = null);

/// <summary>A file made by an action.</summary>
internal sealed record FormFile(string Name, byte[] Data);

/// <summary>Creates fields together with the code that applies a new value.</summary>
internal sealed class FormBuilder(Func<string, IReadOnlyList<ComboItem>> getList, FormView? view = null)
{
    private readonly FormView _view = view ?? new FormView();
    private readonly Dictionary<string, Action<JsonElement>> _setters = [];
    private readonly Dictionary<string, Action> _actions = [];
    private readonly Dictionary<string, Action<string, byte[]>> _imports = [];
    private readonly Dictionary<string, (int BytesPerPixel, Action<byte[], int, int> Run)> _pictures = [];
    private readonly Dictionary<string, Func<FormFile>> _exports = [];
    private readonly List<FormSection> _sections = [];
    private readonly Dictionary<string, IReadOnlyList<FormOption>> _lists = [];
    private readonly Dictionary<IReadOnlyList<ComboItem>, string> _listNames = new(ReferenceEqualityComparer.Instance);
    private int? _found;

    /// <summary>The title of a page that is reached from <see cref="Parent"/>.</summary>
    public string? Title { get; set; }
    public string? Parent { get; set; }

    /// <summary>What to tell the user after a change.</summary>
    public string? Message { get; set; }

    /// <summary>Set by a setter or an action that only changes what is shown.</summary>
    public bool OnlyView { get; set; }

    public FormPage Build(string id) => new(id, _sections, Title, Parent, _found, _lists.Count > 0 ? _lists : null);

    /// <summary>The entries that match what the user searches for, as many as fit on the page. Can be used once per page.</summary>
    public IReadOnlyList<T> Find<T>(IEnumerable<T> entries, Func<T, string> getText)
    {
        var search = _view.Search.Trim();
        var found = entries.Where(entry => search.Length == 0 || getText(entry).Contains(search, StringComparison.CurrentCultureIgnoreCase)).ToList();
        _found = found.Count;
        return found.Count <= _view.Limit ? found : found[..Math.Max(_view.Limit, 0)];
    }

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

    public void Import(string id, string name, byte[] data)
    {
        if (!_imports.TryGetValue(id, out var import))
            throw new BridgeException("invalid_action", "This is not possible at the moment.");
        import(name, data);
    }

    /// <param name="pixels">For each pixel one byte of brightness, or blue, green, red and opacity, depending on the action.</param>
    public void ImportPicture(string id, byte[] pixels, int width, int height)
    {
        if (!_pictures.TryGetValue(id, out var import))
            throw new BridgeException("invalid_action", "This is not possible at the moment.");
        if (width <= 0 || height <= 0 || (long)width * height * import.BytesPerPixel != pixels.Length)
            throw new BridgeException("bad_request", "The size of the picture is wrong.");
        import.Run(pixels, width, height);
    }

    public FormFile Export(string id) =>
        _exports.TryGetValue(id, out var export) ? export() : throw new BridgeException("invalid_action", "This is not possible at the moment.");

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

    /// <summary>A number on a scale from 0 to <paramref name="max"/>.</summary>
    public static FormField Meter(string id, string label, int value, int max) => Info(id, label, $"{value}") with { Max = max };

    /// <summary>A link to another page.</summary>
    public static FormField Link(string page, string label, string? display = null, string? picture = null, string? mark = null) =>
        new(page, label, "page", page, display, Mark: mark, Picture: picture);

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

    /// <param name="tap">Gets the column and the line of the square that the user taps.</param>
    /// <param name="help">What tapping does.</param>
    public FormField Picture(string id, string label, Canvas canvas, Action<int, int>? tap = null, string? help = null)
    {
        if (tap is not null)
        {
            _setters.Add(id, json =>
            {
                var pixel = json.GetInt32();
                if (pixel < 0 || pixel >= canvas.PixelWidth * canvas.PixelHeight)
                    throw Invalid("This is outside the picture.");
                tap(pixel % canvas.PixelWidth / canvas.Scale, pixel / canvas.PixelWidth / canvas.Scale);
            });
        }
        return new FormField(id, label, "picture", Convert.ToBase64String(canvas.ToPng()), help, Disabled: tap is null);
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

    /// <summary>A time of day, as hours, minutes and seconds.</summary>
    public FormField Time(string id, string label, TimeOnly value, Action<TimeOnly> set)
    {
        _setters.Add(id, json =>
        {
            if (!TimeOnly.TryParseExact(json.GetString(), ["H:mm:ss", "H:mm"], out var time))
                throw Invalid("Enter a time like 18:05:00.");
            set(time);
        });
        return new FormField(id, label, "time", value.ToString("HH:mm:ss"), MaxLength: 8);
    }

    /// <summary>A choice from a list that is sent along. Fields that share a longer one should pass the same object.</summary>
    public FormField Choice(string id, string label, int value, IReadOnlyList<ComboItem> items, Action<int> set, string? mark = null)
    {
        const int shortest = 20;
        AddChoice(id, value, items, set);
        var field = new FormField(id, label, "choice", value, Name(items, value), Mark: mark);
        if (items.Count < shortest)
            return field with { Options = GetOptions(items) };
        if (!_listNames.TryGetValue(items, out var list))
        {
            _listNames[items] = list = $"page:{_lists.Count}";
            _lists.Add(list, GetOptions(items));
        }
        return field with { List = list };
    }

    private static IReadOnlyList<FormOption> GetOptions(IReadOnlyList<ComboItem> items) => [.. items.Select(item => new FormOption(item.Value, item.Text))];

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

    /// <summary>
    /// A list without gaps, with a field for each entry and one to add another. Choosing none removes an entry.
    /// </summary>
    /// <param name="none">The value of the option for no entry.</param>
    /// <param name="max">How many entries fit.</param>
    /// <param name="isUnique">Each value fits once: choosing one that is there already swaps the two.</param>
    public void AddList(FormSection section, string id, IReadOnlyList<int> values, int max, int none, IReadOnlyList<ComboItem> items,
        Action<int[]> set, bool isUnique = false)
    {
        for (var i = 0; i < values.Count; i++)
        {
            var index = i;
            section.Fields.Add(Choice($"{id}{i}", $"{i + 1}", values[i], items, chosen =>
            {
                var changed = values.ToList();
                var other = isUnique ? changed.IndexOf(chosen) : -1;
                if (other >= 0)
                    changed[other] = changed[index];
                if (chosen == none)
                    changed.RemoveAt(index);
                else
                    changed[index] = chosen;
                set([.. changed]);
            }));
        }
        if (values.Count >= max)
            return;
        var options = isUnique ? [.. items.Where(item => !values.Contains(item.Value))] : items;
        section.Fields.Add(Choice("add", "Add", none, options, chosen =>
        {
            if (chosen != none)
                set([.. values, chosen]);
        }));
    }

    public FormAction Action(string id, string label, Action run, string? confirm = null)
    {
        _actions.Add(id, run);
        return new FormAction(id, label, confirm);
    }

    /// <summary>An action that has nothing to do at the moment.</summary>
    public static FormAction NoAction(string id, string label) => new(id, label, Disabled: true);

    /// <summary>An action that the user chooses a file for. It gets the name and the content.</summary>
    public FormAction ImportAction(string id, string label, Action<string, byte[]> run)
    {
        _imports.Add(id, run);
        return new FormAction(id, label, File: "import");
    }

    /// <summary>An action that the user chooses a picture for. It gets one byte for each pixel, the width and the height.</summary>
    public FormAction PictureAction(string id, string label, Action<byte[], int, int> run)
    {
        _pictures.Add(id, (1, run));
        return new FormAction(id, label, File: "picture");
    }

    /// <summary>Like <see cref="PictureAction"/>, but it gets blue, green, red and opacity of each pixel.</summary>
    public FormAction ColorPictureAction(string id, string label, Action<byte[], int, int> run)
    {
        _pictures.Add(id, (4, run));
        return new FormAction(id, label, File: "colorPicture");
    }

    /// <summary>An action that makes a file. It must not change anything.</summary>
    public FormAction ExportAction(string id, string label, Func<FormFile> run)
    {
        _exports.Add(id, run);
        return new FormAction(id, label, File: "export");
    }

    /// <summary>An action that plays a sound, which it gets as a WAV file.</summary>
    public FormAction PlayAction(string id, string label, Func<FormFile> run) => ExportAction(id, label, run) with { File = "play" };

    public static IReadOnlyList<ComboItem> Items(params IEnumerable<string> names) => [.. names.Select((name, index) => new ComboItem(name, index))];
}
