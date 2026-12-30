using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Apricorn Box of HeartGold and SoulSilver, from SAV_Apricorn.cs.</summary>
internal sealed class ApricornForm(SAV4HGSS save) : SaveForm
{
    private const int MaxCount = 99;

    /// <summary>The items in the order of the save.</summary>
    private static ReadOnlySpan<ushort> Items => [485, 487, 486, 488, 489, 490, 491];

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var section = form.Section();
        for (var i = 0; i < Items.Length; i++)
        {
            var index = i;
            section.Fields.Add(form.Int($"count{i}", GameInfo.Strings.itemlist[Items[i]], save.GetApricornCount(i), 0, MaxCount, count => save.SetApricornCount(index, (int)count)));
        }
        section.Actions.Add(form.Action("all", "Fill", () => SetAll(MaxCount)));
        section.Actions.Add(form.Action("none", "Empty", () => SetAll(0)));
    }

    private void SetAll(int count)
    {
        for (var i = 0; i < Items.Length; i++)
            save.SetApricornCount(i, count);
    }
}
