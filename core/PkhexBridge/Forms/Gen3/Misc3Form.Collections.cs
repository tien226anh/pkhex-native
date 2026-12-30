using PKHeX.Core;

namespace PkhexBridge;

// Pokéblocks, decorations and paintings of Ruby, Sapphire and Emerald.
internal sealed partial class Misc3Form
{
    private static readonly IReadOnlyList<ComboItem> BlockColors = FormBuilder.Items(Util.GetStringList("pokeblock3", GameInfo.CurrentLanguage));

    private static readonly string[] DecorationTitles = ["Desks", "Chairs", "Plants", "Ornaments", "Mats", "Posters", "Dolls", "Cushions"];
    private static readonly IReadOnlyList<ComboItem>[] DecorationNames = GetDecorationNames();

    private static readonly string[] PaintingTitles = ["Cool", "Beauty", "Cute", "Smart", "Tough"];

    private static string Name(PokeBlock3Color color) => (int)color < BlockColors.Count ? BlockColors[(int)color].Text : $"#{(int)color}";

    private static void AddPokeblocks(FormBuilder form, ISaveBlock3LargeHoenn hoenn)
    {
        var blocks = hoenn.PokeBlocks.Blocks;
        var all = form.Section("All").Actions;
        all.Add(form.Action("allBlocks", "Fill with the best", () => Change(blocks => blocks.MaximizeAll(createMissing: true)), "Replace all Pokéblocks with golden ones that raise everything?"));
        all.Add(form.Action("noBlocks", "Delete all", () => Change(blocks => blocks.DeleteAll()), "Delete all Pokéblocks?"));
        form.Section("Pokéblock Case", [.. blocks.Select((block, index) => FormBuilder.Link($"pokeblock:{index}", $"Pokéblock {index + 1}",
            block.Color == PokeBlock3Color.NoBlock ? "Empty" : $"{Name(block.Color)}, level {block.Level}"))]);

        void Change(Action<PokeBlock3Case> change)
        {
            var changed = hoenn.PokeBlocks; // a copy
            change(changed);
            hoenn.PokeBlocks = changed;
        }
    }

    private static void AddPokeblock(FormBuilder form, ISaveBlock3LargeHoenn hoenn, string page)
    {
        var blocks = hoenn.PokeBlocks; // a copy
        var index = GetNumber(page, blocks.Blocks.Length);
        var block = blocks.Blocks[index];
        (form.Title, form.Parent) = ($"Pokéblock {index + 1}", "pokeblocks");
        form.Section("", form.Choice("color", "Color", (int)block.Color, BlockColors, color => Set(() =>
        {
            if (color == 0)
                block.Delete();
            block.Color = (PokeBlock3Color)color;
        })));
        if (block.Color == PokeBlock3Color.NoBlock)
            return;
        form.Section("Taste",
            Taste("spicy", "Spicy (Cool)", block.Spicy, value => block.Spicy = value),
            Taste("dry", "Dry (Beauty)", block.Dry, value => block.Dry = value),
            Taste("sweet", "Sweet (Cute)", block.Sweet, value => block.Sweet = value),
            Taste("bitter", "Bitter (Smart)", block.Bitter, value => block.Bitter = value),
            Taste("sour", "Sour (Tough)", block.Sour, value => block.Sour = value),
            Taste("feel", "Feel (Sheen)", block.Feel, value => block.Feel = value));

        FormField Taste(string id, string label, byte value, Action<byte> set) => form.Int(id, label, value, 0, byte.MaxValue, changed => Set(() => set((byte)changed)));

        void Set(Action change)
        {
            change();
            hoenn.PokeBlocks = blocks;
        }
    }

    private static IReadOnlyList<ComboItem>[] GetDecorationNames()
    {
        var names = Util.GetStringList("decoration3", GameInfo.CurrentLanguage);
        return [.. Enum.GetValues<DecorationCategory3>().Select(category => (IReadOnlyList<ComboItem>)
        [
            new ComboItem("None", (int)Decoration3.NONE),
            .. names.Select((name, index) => new ComboItem(name, index)).Skip(1).Where(item => ((Decoration3)item.Value).GetCategory() == category),
        ])];
    }

    private static Span<Decoration3> GetDecorations(ISaveBlock3LargeHoenn hoenn, int category)
    {
        var all = hoenn.Decorations;
        return (DecorationCategory3)category switch
        {
            DecorationCategory3.Desk => all.Desk,
            DecorationCategory3.Chair => all.Chair,
            DecorationCategory3.Plant => all.Plant,
            DecorationCategory3.Ornament => all.Ornament,
            DecorationCategory3.Mat => all.Mat,
            DecorationCategory3.Poster => all.Poster,
            DecorationCategory3.Doll => all.Doll,
            _ => all.Cushion,
        };
    }

    private static void AddDecorations(FormBuilder form, ISaveBlock3LargeHoenn hoenn)
    {
        var section = form.Section();
        for (var i = 0; i < DecorationTitles.Length; i++)
        {
            var places = GetDecorations(hoenn, i);
            section.Fields.Add(FormBuilder.Link($"decoration:{i}", DecorationTitles[i], $"{places.Length - places.Count(Decoration3.NONE)} of {places.Length}"));
        }
    }

    private static void AddDecorations(FormBuilder form, ISaveBlock3LargeHoenn hoenn, int category)
    {
        (form.Title, form.Parent) = (DecorationTitles[category], "decorations");
        var places = GetDecorations(hoenn, category);
        var section = form.Section();
        for (var i = 0; i < places.Length; i++)
        {
            var index = i;
            if (places[i] != Decoration3.NONE)
                section.Fields.Add(form.Choice($"place{i}", $"{i + 1}", (int)places[i], DecorationNames[category], chosen => Set(index, chosen)));
        }
        var free = places.IndexOf(Decoration3.NONE);
        if (free >= 0)
            section.Fields.Add(form.Choice("add", "Add", (int)Decoration3.NONE, DecorationNames[category], chosen => Set(free, chosen)));

        void Set(int index, int decoration)
        {
            var places = GetDecorations(hoenn, category);
            places[index] = (Decoration3)decoration;
            // The game expects no gaps.
            var kept = places.ToArray().Where(place => place != Decoration3.NONE).ToArray();
            places.Clear();
            kept.CopyTo(places);
        }
    }

    private void AddPaintings(FormBuilder form, ISaveBlock3LargeHoenn hoenn)
    {
        var section = form.Section("Winners of Master Rank contests");
        for (var i = 0; i < PaintingTitles.Length; i++)
        {
            var painting = GetPainting(hoenn, i);
            var isShown = _save.GetEventFlag(Paintings3.GetFlagIndexContestStat(i));
            section.Fields.Add(FormBuilder.Link($"painting:{i}", PaintingTitles[i], !isShown ? "None" : painting.Species == 0 ? "Empty" : $"{painting.Nickname} ({GameInfo.Strings.specieslist[painting.Species]})",
                isShown && painting.Species != 0 ? SpriteName.Get(painting.Species, 0, painting.IsShiny) : null));
        }
    }

    /// <summary>
    /// A copy of a painting. PKHeX's own also has what comes after it in the save, and clears that too when a painting
    /// is switched off: the other paintings and a part of the Daycare.
    /// </summary>
    private Paintings3 GetPainting(ISaveBlock3LargeHoenn hoenn, int index) =>
        new(hoenn.GetPainting(index, _save.Japanese).Data[..Paintings3.SIZE].ToArray(), _save.Japanese);

    private void AddPainting(FormBuilder form, ISaveBlock3LargeHoenn hoenn, int index)
    {
        (form.Title, form.Parent) = (PaintingTitles[index], "paintings");
        var flag = Paintings3.GetFlagIndexContestStat(index);
        var isShown = _save.GetEventFlag(flag);
        var painting = GetPainting(hoenn, index);
        form.Section("", form.Bool("shown", "In the museum", isShown, on => Set(() =>
        {
            _save.SetEventFlag(flag, on);
            painting.Clear();
            painting.SetCaptionRelative(index, 0);
        })));
        if (!isShown)
            return;
        form.Section("Details",
            form.Choice("species", "Species", painting.Species, "species", species => Set(() => painting.Species = (ushort)species)),
            form.Text("nickname", "Nickname", painting.Nickname, _save.Japanese ? 5 : 10, name => Set(() =>
            {
                if (painting.Nickname != name) // setting it again would clear what is behind the text
                    painting.Nickname = name;
            })),
            form.Int("caption", "Caption", painting.GetCaptionRelative(index), 0, Paintings3.CountCaption - 1, caption => Set(() => painting.SetCaptionRelative(index, (int)caption))),
            form.Hex("pid", "PID", painting.PID, 8, pid => Set(() => painting.PID = (uint)pid), painting.IsShiny ? "Shiny" : null),
            form.Text("ot", "Trainer", painting.OT, _save.Japanese ? 5 : 7, name => Set(() =>
            {
                if (painting.OT != name)
                    painting.OT = name;
            })),
            form.Int("tid", "Trainer ID", painting.TID, 0, ushort.MaxValue, id => Set(() => painting.TID = (ushort)id)),
            form.Int("sid", "Secret ID", painting.SID, 0, ushort.MaxValue, id => Set(() => painting.SID = (ushort)id)));

        void Set(Action change)
        {
            change();
            hoenn.SetPainting(index, painting);
        }
    }
}
