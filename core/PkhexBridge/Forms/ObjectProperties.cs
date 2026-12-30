using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace PkhexBridge;

/// <summary>Shows the properties of any PKHeX object as fields, like the property grid that PKHeX.WinForms uses for data without an editor.</summary>
[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = Kept)]
[UnconditionalSuppressMessage("Trimming", "IL2070", Justification = Kept)]
[UnconditionalSuppressMessage("Trimming", "IL2075", Justification = Kept)]
internal static class ObjectProperties
{
    private const string Kept = "The project keeps all of PKHeX.Core.";

    /// <summary>Separates the names in the page of an object that is part of another one, as in "block:Trainer/Position".</summary>
    private const char Separator = '/';

    private static IEnumerable<PropertyInfo> GetAll(object target) => target.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(property => property.CanRead && property.GetMethod!.IsPublic && property.GetIndexParameters().Length == 0
            && property.GetCustomAttribute<BrowsableAttribute>() is not { Browsable: false })
        .GroupBy(property => property.Name).Select(same => same.First()) // the first one is from the most specific class
        .OrderBy(property => property.Name, StringComparer.Ordinal);

    public static bool CanEdit(object target) => GetAll(target).Any(property => CanWrite(property) && IsSimple(property.PropertyType));

    private static bool CanWrite(PropertyInfo property) => property.SetMethod is { IsPublic: true };

    private static bool IsSimple(Type type) => type.IsEnum || type == typeof(string) || type == typeof(bool) || IsNumber(type);

    private static bool IsNumber(Type type) => Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Double && !type.IsEnum;

    /// <summary>Parts that have properties of their own.</summary>
    private static bool IsObject(Type type) =>
        type.IsClass && type.GetCustomAttribute<TypeConverterAttribute>(inherit: true)?.ConverterTypeName.StartsWith(typeof(ExpandableObjectConverter).FullName!, StringComparison.Ordinal) == true;

    /// <summary>Finds the object of a page and sets the title of the page.</summary>
    /// <param name="path">The part of the page after <paramref name="rootPage"/>, for example "Trainer/Position" in the page above.</param>
    /// <param name="getRoot">Gets the object with the first name.</param>
    public static object Find(FormBuilder form, string rootPage, string path, Func<string, object> getRoot)
    {
        var names = path.Split(Separator);
        var found = getRoot(names[0]);
        foreach (var name in names.Skip(1))
            found = GetPart(found, name);
        form.Title = names[^1];
        form.Parent = names.Length == 1 ? SaveForm.Main : rootPage + string.Join(Separator, names[..^1]);
        return found;
    }

    public static object GetPart(object target, string name) =>
        GetAll(target).FirstOrDefault(property => property.Name == name && IsObject(property.PropertyType))?.GetValue(target)
        ?? throw new BridgeException("invalid_page", "This editor does not have that page.");

    /// <param name="page">The page that shows <paramref name="target"/>. Its parts get pages below it.</param>
    public static void Add(FormBuilder form, object target, string page)
    {
        var shown = GetAll(target).Where(property => IsSimple(property.PropertyType) || IsObject(property.PropertyType)).ToList();
        if (shown.Count == 0)
            return;
        var fields = form.Section("Properties").Fields;
        foreach (var property in form.Find(shown, property => property.Name))
            fields.Add(Describe(form, target, property, page));
    }

    private static FormField Describe(FormBuilder form, object target, PropertyInfo property, string page)
    {
        var (name, type) = (property.Name, property.PropertyType);
        object? value;
        try
        {
            value = property.GetValue(target);
        }
        catch (TargetInvocationException)
        {
            return FormBuilder.Info(name, name, "Not available"); // some values only make sense at certain times
        }
        if (value is not null && IsObject(type))
            return FormBuilder.Link($"{page}{(page.EndsWith(':') ? "" : Separator)}{name}", name);
        if (value is null || !CanWrite(property))
            return FormBuilder.Info(name, name, Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
        if (type.IsEnum)
            return DescribeEnum(form, property, value, Set);
        return DescribeSimple(form, name, name, value, Set);

        void Set(object changed)
        {
            try
            {
                property.SetValue(target, changed);
            }
            catch (TargetInvocationException e)
            {
                throw new BridgeException("invalid_value", $"The save does not accept this value. {e.InnerException?.Message}");
            }
        }
    }

    private static FormField DescribeEnum(FormBuilder form, PropertyInfo property, object value, Action<object> set)
    {
        var (name, type) = (property.Name, property.PropertyType);
        var number = Convert.ToDecimal(Convert.ChangeType(value, Enum.GetUnderlyingType(type), CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        var values = Enum.GetValuesAsUnderlyingType(type).Cast<object>().Select(option => Convert.ToDecimal(option, CultureInfo.InvariantCulture)).Distinct().ToList();
        if (number > int.MaxValue || number < int.MinValue || values.Exists(option => option > int.MaxValue || option < int.MinValue))
            return FormBuilder.Info(name, name, value.ToString() ?? "");
        return type.IsDefined(typeof(FlagsAttribute))
            ? form.Int(name, name, (long)number, int.MinValue, int.MaxValue, chosen => set(Enum.ToObject(type, chosen)), value.ToString())
            : form.Choice(name, name, (int)number, [.. values.Select(option => new PKHeX.Core.ComboItem(Enum.ToObject(type, (long)option).ToString()!, (int)option))], chosen => set(Enum.ToObject(type, chosen)));
    }

    /// <summary>A field for a text, a number or a switch. <paramref name="set"/> gets the same type as <paramref name="value"/>.</summary>
    public static FormField DescribeSimple(FormBuilder form, string id, string label, object value, Action<object> set)
    {
        const int longest = 100;
        return value switch
        {
            string text => form.Text(id, label, text, Math.Max(longest, text.Length), set),
            bool on => form.Bool(id, label, on, value => set(value)),
            ulong number => form.Hex(id, label, number, 16, value => set(value), number.ToString()),
            float number => form.Text(id, label, number.ToString("R", CultureInfo.InvariantCulture), longest, text => set(float.Parse(text, CultureInfo.InvariantCulture))),
            double number => form.Text(id, label, number.ToString("R", CultureInfo.InvariantCulture), longest, text => set(double.Parse(text, CultureInfo.InvariantCulture))),
            byte => Number(byte.MinValue, byte.MaxValue),
            sbyte => Number(sbyte.MinValue, sbyte.MaxValue),
            ushort => Number(ushort.MinValue, ushort.MaxValue),
            short => Number(short.MinValue, short.MaxValue),
            uint => Number(uint.MinValue, uint.MaxValue),
            int => Number(int.MinValue, int.MaxValue),
            long => Number(long.MinValue, long.MaxValue),
            _ => FormBuilder.Info(id, label, Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""),
        };

        FormField Number(long min, long max) => form.Int(id, label, Convert.ToInt64(value, CultureInfo.InvariantCulture), min, max,
            changed => set(Convert.ChangeType(changed, value.GetType(), CultureInfo.InvariantCulture)));
    }
}
