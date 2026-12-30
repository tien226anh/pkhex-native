using PKHeX.Core;

namespace PkhexBridge;

// The Pokétch, Poffins, seals, accessories and backdrops.
internal sealed partial class Misc4Form
{
    private static readonly IReadOnlyList<ComboItem> Apps = FormBuilder.Items(GameInfo.Strings.poketchapps);

    /// <summary>The picture of the Dot Artist.</summary>
    private const int DotColumns = 24, DotLines = 20;

    /// <summary>How bright the four shades of the Dot Artist are.</summary>
    private static ReadOnlySpan<byte> DotShades => [248, 168, 88, 8];

    private static void AddPoketch(FormBuilder form, SAV4Sinnoh save)
    {
        form.Section("", form.Choice("app", "App on screen", save.CurrentPoketchApp, Apps, app => save.CurrentPoketchApp = (sbyte)app));

        var dots = save.GetPoketchDotArtistData();
        var canvas = new Canvas(DotColumns, DotLines, scale: 8);
        for (var i = 0; i < DotColumns * DotLines; i++)
        {
            var shade = DotShades[GetDot(i)];
            canvas.Fill(i % DotColumns, i / DotColumns, 1, 1, shade << 16 | shade << 8 | shade);
        }
        form.Section("Dot Artist", form.Picture("dots", "Picture", canvas, (x, y) =>
        {
            var i = (y * DotColumns) + x;
            SetDot(i, GetDot(i) + 1);
            save.SetPoketchDotArtistData(dots);
        }, "Tap a dot to change its shade.")).Actions.Add(form.PictureAction("dotsImport", "Use a picture", (pixels, width, height) =>
        {
            if (width != DotColumns || height != DotLines)
                throw Invalid($"The picture must be {DotColumns} pixels wide and {DotLines} high.");
            for (var i = 0; i < pixels.Length; i++)
                SetDot(i, FindShade(pixels[i]));
            save.SetPoketchDotArtistData(dots);
        }));

        form.Section("Apps", [.. Apps.Select(app =>
            form.Bool($"app{app.Value}", app.Text, save.GetPoketchAppUnlocked((PoketchApp)app.Value), on => SetApp(app.Value, on)))])
            .Actions.Add(form.Action("appAll", "All apps", () =>
            {
                foreach (var app in Apps)
                    SetApp(app.Value, true);
            }));

        void SetApp(int app, bool on)
        {
            save.SetPoketchAppUnlocked((PoketchApp)app, on);
            save.PoketchUnlockedCount = (byte)Apps.Count(app => save.GetPoketchAppUnlocked((PoketchApp)app.Value));
        }

        int GetDot(int i) => (dots[i / 4] >> (i % 4 * 2)) & 3;

        void SetDot(int i, int shade) => dots[i / 4] = (byte)((dots[i / 4] & ~(3 << (i % 4 * 2))) | ((shade & 3) << (i % 4 * 2)));
    }

    private static int FindShade(byte brightness)
    {
        var best = 0;
        for (var i = 1; i < DotShades.Length; i++)
        {
            if (Math.Abs(DotShades[i] - brightness) < Math.Abs(DotShades[best] - brightness))
                best = i;
        }
        return best;
    }

    private static readonly IReadOnlyList<ComboItem> Flavors = GetFlavors();

    private static IReadOnlyList<ComboItem> GetFlavors()
    {
        var names = Util.GetStringList("poffin4", GameInfo.CurrentLanguage);
        return [.. Enum.GetValues<PoffinFlavor4>().Where(flavor => flavor is not (PoffinFlavor4.FLAVOR_MAX or PoffinFlavor4.None))
            .Select(flavor => new ComboItem((int)flavor < names.Length ? names[(int)flavor] : flavor.ToString().Replace('_', ' '), (int)flavor)), new ComboItem("None", (int)PoffinFlavor4.None)];
    }

    private static string Describe(Poffin4 poffin) => Flavors.FirstOrDefault(flavor => flavor.Value == (int)poffin.Type)?.Text ?? $"#{(int)poffin.Type}";

    private static void AddPoffins(FormBuilder form, SAV4Sinnoh save)
    {
        var all = form.Section("All").Actions;
        all.Add(form.Action("poffinAll", "Fill with the best", () => Change(all => all.FillCase()), "Replace all Poffins with ones that raise everything?"));
        all.Add(form.Action("poffinNone", "Delete all", () => Change(all => all.DeleteAll()), "Delete all Poffins?"));
        form.Section("Poffin Case", [.. new PoffinCase4(save).Poffins.Select((poffin, i) => FormBuilder.Link($"poffin:{i}", $"Poffin {i + 1}",
            poffin.Type == PoffinFlavor4.None ? "Empty" : $"{Describe(poffin)}, level {poffin.Level}"))]);

        void Change(Action<PoffinCase4> change)
        {
            var all = new PoffinCase4(save);
            change(all);
            all.Save();
        }
    }

    private static void AddPoffin(FormBuilder form, SAV4Sinnoh save, int index)
    {
        (form.Title, form.Parent) = ($"Poffin {index + 1}", "poffins");
        var poffin = new PoffinCase4(save).Poffins[index];
        string[] stats = ["Spicy", "Dry", "Sweet", "Bitter", "Sour", "Smoothness"];
        form.Section("",
        [
            form.Choice("flavor", "Kind", (int)poffin.Type, Flavors, flavor => Change(poffin => poffin.Type = (PoffinFlavor4)flavor)),
            .. stats.Select((name, stat) => form.Int($"stat{stat}", name, poffin.GetStat(stat), 0, byte.MaxValue, value => Change(poffin => poffin.SetStat(stat, (byte)value)))),
        ]).Actions.Add(form.Action("delete", "Delete", () => Change(poffin => poffin.Delete())));

        void Change(Action<Poffin4> change)
        {
            var all = new PoffinCase4(save);
            change(all.Poffins[index]);
            all.Save();
        }
    }

    private void AddSeals(FormBuilder form)
    {
        var actions = form.Section().Actions;
        actions.Add(form.Action("sealAll", "All seals", () => SetAll((int)Seal4.MAXLEGAL)));
        actions.Add(form.Action("sealEvery", "Also unreleased ones", () => SetAll((int)Seal4.MAX), "Also add the seals that nobody could get?"));
        actions.Add(form.Action("sealNone", "Delete all", () => _save.GetSealCase().Clear(), "Delete all seals?"));
        AddCounts(form, "seal", GameInfo.Strings.seals.Take((int)Seal4.MAX), i => _save.GetSealCount((Seal4)i), _ => SAV4.SealMaxCount, (i, count) => _save.SetSealCount((Seal4)i, count));

        void SetAll(int count)
        {
            for (var i = 0; i < count; i++)
                _save.SetSealCount((Seal4)i, SAV4.SealMaxCount);
        }
    }

    private void AddAccessories(FormBuilder form)
    {
        var actions = form.Section().Actions;
        actions.Add(form.Action("accessoryAll", "All accessories", () => SetAll(AccessoryInfo.MaxLegal + 1)));
        actions.Add(form.Action("accessoryEvery", "Also unreleased ones", () => SetAll(AccessoryInfo.Count), "Also add the accessories that nobody could get?"));
        actions.Add(form.Action("accessoryNone", "Delete all", () => SetAll(AccessoryInfo.Count, 0), "Delete all accessories?"));
        AddCounts(form, "accessory", GameInfo.Strings.accessories.Take(AccessoryInfo.Count), i => _save.GetAccessoryOwnedCount((Accessory4)i), GetMax, (i, count) => _save.SetAccessoryOwnedCount((Accessory4)i, count));

        void SetAll(int count, byte limit = byte.MaxValue)
        {
            for (var i = 0; i < count; i++)
                _save.SetAccessoryOwnedCount((Accessory4)i, Math.Min(limit, GetMax(i)));
        }

        static byte GetMax(int i) => i <= AccessoryInfo.MaxMulti ? AccessoryInfo.AccessoryMaxCount : (byte)1;
    }

    private static void AddCounts(FormBuilder form, string id, IEnumerable<string> names, Func<int, byte> get, Func<int, byte> getMax, Action<int, byte> set)
    {
        var table = form.Table("", "Count");
        foreach (var (i, name) in form.Find(names.Select((name, i) => (i, name)), entry => entry.name))
            table.Rows.Add(new FormRow(name, [form.Int($"{id}{i}", name, get(i), 0, getMax(i), count => set(i, (byte)count))]));
    }

    private static readonly IReadOnlyList<ComboItem> Backdrops =
        [new ComboItem("None", (int)Backdrop4.Unset), .. GameInfo.Strings.backdrops.Take(BackdropInfo.Count).Select((name, i) => new ComboItem(name, i))];

    private void AddBackdrops(FormBuilder form)
    {
        var actions = form.Section().Actions;
        actions.Add(form.Action("backdropAll", "All backdrops", () => Set([.. Enumerable.Range(0, (int)BackdropInfo.MaxLegal + 1)])));
        actions.Add(form.Action("backdropEvery", "Also unreleased ones", () => Set([.. Enumerable.Range(0, BackdropInfo.Count)]), "Also add the backdrops that nobody could get?"));
        actions.Add(form.Action("backdropNone", "Delete all", () => Set([]), "Delete all backdrops?"));
        var owned = Enumerable.Range(0, BackdropInfo.Count).Where(i => _save.GetBackdropPosition((Backdrop4)i) < BackdropInfo.Count).OrderBy(i => _save.GetBackdropPosition((Backdrop4)i));
        form.AddList(form.Section("Backdrops, in order"), "backdrop", [.. owned], BackdropInfo.Count, (int)Backdrop4.Unset, Backdrops, Set, isUnique: true);

        void Set(int[] chosen)
        {
            for (var i = 0; i < BackdropInfo.Count; i++)
                _save.RemoveBackdrop((Backdrop4)i);
            for (var i = 0; i < chosen.Length; i++)
                _save.SetBackdropPosition((Backdrop4)chosen[i], (byte)i);
        }
    }
}
