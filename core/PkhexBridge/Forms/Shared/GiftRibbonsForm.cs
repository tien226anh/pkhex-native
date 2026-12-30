using PKHeX.Core;
using static PKHeX.Core.RibbonIndex;

namespace PkhexBridge;

/// <summary>Which texts special Ribbons have in this save, from SAV_GiftRibbons.cs.</summary>
internal sealed class GiftRibbonsForm(SaveFile save) : SaveForm
{
    private IGiftRibbons Block => (IGiftRibbons)save;

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var section = form.Section("Number of the text for each Ribbon");
        for (var i = 0; i < Block.GiftRibbons.Length; i++)
        {
            var index = i;
            var name = GameInfo.Strings.Ribbons.GetName(IGiftRibbons.Index[i].PropertyName);
            section.Fields.Add(form.Int($"ribbon{i}", name, Block.GiftRibbons[i], 0, byte.MaxValue, value => Block.GiftRibbons[index] = (byte)value));
        }
        if (save.Generation is 3 or 4)
            section.Actions.Add(form.Action("legal", "Use the texts of real events", SetLegal));
        section.Actions.Add(form.Action("clear", "Clear all", Block.GiftRibbonsClear));
    }

    private void SetLegal()
    {
        Block.GiftRibbonsClear();
        ReadOnlySpan<(RibbonIndex Ribbon, byte Text)> texts = save.Generation == 3
            ? [(Country, 32), (National, 44), (Earth, 45), (World, 32)]
            : [(Classic, 64), (Premier, 59)];
        foreach (var (ribbon, text) in texts)
            Block.GiftRibbonSet(ribbon, text);
    }
}
