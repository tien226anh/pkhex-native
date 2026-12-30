using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The forms of a species as options to choose from.</summary>
internal static class FormNames
{
    public static IReadOnlyList<ComboItem> GetItems(ushort species, EntityContext context)
    {
        var strings = GameInfo.Strings;
        var names = FormConverter.GetFormList(species, strings.types, strings.forms, GameInfo.GenderSymbolUnicode, context);
        return [.. names.Select((name, form) => new ComboItem(name.Length == 0 ? "Normal" : name, form))];
    }

    public static bool HasForms(ushort species, EntityContext context) => species != 0 && GetItems(species, context).Count > 1;
}
