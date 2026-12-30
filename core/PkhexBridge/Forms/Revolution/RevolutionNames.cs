using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Names and texts of Pokémon Battle Revolution.</summary>
internal static class RevolutionNames
{
    /// <summary>In the order of <see cref="ModelBR"/>. The last six belong to characters of the game.</summary>
    public static readonly string[] Models =
        ["None", "Young Boy", "Cool Boy", "Muscle Man", "Young Girl", "Cool Girl", "Little Girl", "Lucas", "Dawn", "Joe", "Sashay", "Kruger", "Mysterial"];

    /// <summary>How many of the models the player can dress.</summary>
    public const int PlayerModels = (int)ModelBR.LittleGirl;

    public static bool IsPlayer(ModelBR model) => model is >= ModelBR.YoungBoy and <= ModelBR.LittleGirl;

    /// <summary>In the order of <see cref="GearCategory"/>.</summary>
    public static readonly string[] Categories = ["Head", "Hair", "Face", "Top", "Bottom", "Shoes", "Hands", "Bags", "Glasses", "Badges"];

    public static readonly string[] Colosseums =
        ["Gateway", "Main Street", "Waterfall", "Neon", "Crystal", "Sunny Park", "Magma", "Courtyard", "Sunset", "Stargazer"];

    public static string[] Gear => Get("gear");
    public static string[] Designs => Get("pass_design");

    private static string[] Get(string list) => GameLanguage.GetStrings(list, GameInfo.CurrentLanguage);

    /// <summary>The titles of trainers. Those that several have get the model or a number added.</summary>
    public static List<ComboItem> GetTitles()
    {
        const int firstPlayer = 11057, firstCharacter = 18015;
        var (player, characters) = (Get("trainer_title"), Get("trainer_title_npc"));
        var perModel = player.Length / PlayerModels;
        List<(string Name, string Owner, int Value)> titles =
        [
            .. player.Select((name, i) => (name, Models[Math.Min(i / perModel, PlayerModels - 1) + 1], firstPlayer + i)),
            .. characters.Select((name, i) => (name, "in the game", firstCharacter + i)),
        ];
        var shared = titles.GroupBy(title => title.Name).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        Dictionary<string, int> used = [];
        List<ComboItem> items = [new("None", 0)];
        foreach (var (name, owner, value) in titles)
        {
            var text = shared.Contains(name) ? $"{name} ({owner})" : name;
            var count = used[text] = used.GetValueOrDefault(text) + 1;
            items.Add(new ComboItem(count == 1 ? text : $"{text} {count}", value));
        }
        return items;
    }

    // Texts

    private static readonly FormOption[] Symbols = [new(StringConverter4GC.LineBreak, "Line break"), new(StringConverter4GC.PokemonName, "Name of the Pokémon")];

    /// <summary>A text with line breaks and the place for a name, which take the room of two letters.</summary>
    /// <param name="maxLength">What PKHeX.Core can write. It leaves the rest out without a word.</param>
    public static FormField AddText(FormBuilder form, string id, string label, string text, int maxLength, Action<string> set, bool hasSymbols = false) =>
        form.Text(id, label, text, maxLength, changed =>
        {
            if (changed == text)
                return;
            var length = changed.Sum(c => c is StringConverter4GC.LineBreak or StringConverter4GC.PokemonName or StringConverter4GC.Proportional ? 2 : 1);
            if (length > maxLength)
                throw new BridgeException("invalid_value", $"{label} can have at most {maxLength} letters. Symbols count as two.");
            set(changed);
        }, hasSymbols ? Symbols : null);

    /// <summary>The text about a trainer. Outside Japan it begins with a sign for the width of the letters.</summary>
    public static FormField AddIntroduction(FormBuilder form, string text, bool isJapanese, Action<string> set)
    {
        const int max = 53;
        return AddText(form, "introduction", "Introduction", text.TrimStart(StringConverter4GC.Proportional), isJapanese ? max : max - 2,
            changed => set(isJapanese ? changed : StringConverter4GC.Proportional + changed), true);
    }
}
