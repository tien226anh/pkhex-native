using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Changes the mark that Korean games of generation 4 look for, from SAVEditor.cs.</summary>
internal sealed class KoreanForm(SAV4 save) : SaveForm
{
    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var isKorean = save.Magic == SAV4.MAGIC_KOREAN;
        form.Section("", FormBuilder.Info("region", "This save works with", isKorean ? "Korean games" : "Japanese and international games")).Actions.Add(isKorean
            ? form.Action("convert", "Convert for other games", () => save.Magic = SAV4.MAGIC_JAPAN_INTL, "Make this save playable with Japanese and international games, and no longer with Korean ones?")
            : form.Action("convert", "Convert for Korean games", () => save.Magic = SAV4.MAGIC_KOREAN, "Make this save playable with Korean games, and no longer with others?"));
    }
}
