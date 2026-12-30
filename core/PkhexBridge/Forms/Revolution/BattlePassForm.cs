using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Battle Passes of Battle Revolution, from SAV_BattlePass.cs.</summary>
internal sealed partial class BattlePassForm(SAV4BR save) : SaveForm
{
    private readonly List<ComboItem> _titles = RevolutionNames.GetTitles();

    private BattlePassAccessor Passes => save.BattlePasses;

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
        {
            AddPasses(form);
            return;
        }
        var index = GetNumber(page, BattlePassAccessor.PASS_COUNT);
        var pass = Passes[index];
        var kind = page.Split(':')[0];
        if (kind == "pass")
        {
            (form.Title, form.Parent) = (GetTitle(index), Main);
            AddPass(form, index, pass);
            return;
        }
        form.Parent = $"pass:{index}";
        switch (kind)
        {
            case "team":
                form.Title = $"Pokémon of {GetTitle(index)}";
                AddTeam(form, index, pass);
                break;
            case "phrases":
                form.Title = $"Phrases of {GetTitle(index)}";
                AddPhrases(form, pass);
                break;
            case "creator":
                form.Title = $"Creator of {GetTitle(index)}";
                AddCreator(form, pass);
                break;
            default:
                throw NoPage();
        }
    }

    private static string GetTypeName(BattlePassType type) => type switch
    {
        BattlePassType.Custom => "Custom",
        BattlePassType.Rental => "Rental",
        BattlePassType.Friend => "Friend",
        BattlePassType.Download => "Download",
        _ => "Other",
    };

    private string GetTitle(int index)
    {
        var pass = Passes[index];
        var name = pass is { Rental: false, Issued: false } ? "" : pass.Name.Trim();
        return $"{index + 1}. {(name.Length == 0 ? "Empty" : name)}";
    }

    private void AddPasses(FormBuilder form)
    {
        var actions = form.Section().Actions;
        actions.Add(form.Action("customAll", "Open all Custom Passes", Passes.UnlockAllCustomPasses));
        actions.Add(form.Action("rentalAll", "Open all Rental Passes", Passes.UnlockAllRentalPasses));
        form.Section("Battle Passes", [.. form.Find(Enumerable.Range(0, BattlePassAccessor.PASS_COUNT), index => $"{GetTitle(index)} {GetTypeName(Passes.GetPassType(index))}")
            .Select(index => FormBuilder.Link($"pass:{index}", GetTitle(index), GetTypeName(Passes.GetPassType(index))))]);
    }

    private void AddPass(FormBuilder form, int index, BattlePass pass)
    {
        const int maxName = 11;
        var type = Passes.GetPassType(index);
        var general = form.Section("",
            FormBuilder.Info("type", "Kind", GetTypeName(type)),
            RevolutionNames.AddText(form, "name", "Name", pass.Name, maxName, name => pass.Name = name),
            form.Choice("title", "Title", pass.TrainerTitle, _titles, title => pass.TrainerTitle = (short)title),
            form.Int("tid", "Trainer ID", pass.TID, 0, ushort.MaxValue, id => pass.TID = (ushort)id),
            form.Int("sid", "Secret ID", pass.SID, 0, ushort.MaxValue, id => pass.SID = (ushort)id),
            form.Choice("design", "Design", pass.PassDesign, FormBuilder.Items(RevolutionNames.Designs), design => pass.PassDesign = design),
            form.Choice("picture", "Picture", pass.PictureType, FormBuilder.Items("Whole body", "Head"), picture => pass.PictureType = picture),
            form.Bool("available", "Open", pass.Available, on => pass.Available = on),
            form.Bool("issued", "In use", pass.Issued, on => pass.Issued = on),
            form.Bool("rental", "Rental Pass", pass.Rental, on => pass.Rental = on),
            form.Bool("friend", "Friend Pass", pass.Friend, on => pass.Friend = on)).Actions;

        form.Section("More",
            FormBuilder.Link($"team:{index}", "Pokémon", $"{Enumerable.Range(0, BattlePass.Count).Count(pass.GetPartySlotPresent)} of {BattlePass.Count}"),
            FormBuilder.Link($"phrases:{index}", "Phrases"),
            FormBuilder.Link($"creator:{index}", "Creator and records", pass.CreatorName));

        general.Add(form.ImportAction("import", "Import", (_, data) =>
        {
            if (data.Length != BattlePass.Size)
                throw Invalid($"The file must have {BattlePass.Size} bytes, not {data.Length}.");
            data.CopyTo(pass.Data);
            form.Message = "The Battle Pass was replaced.";
        }));
        general.Add(form.ExportAction("export", "Export", () => new FormFile($"{(pass.Name.Trim().Length == 0 ? "Trainer" : pass.Name)}.bin", pass.Data.ToArray())));
        general.Add(index > 0 ? form.Action("up", "Move up", () => Passes.Swap(index, index - 1)) : FormBuilder.NoAction("up", "Move up"));
        general.Add(index < BattlePassAccessor.PASS_COUNT - 1 ? form.Action("down", "Move down", () => Passes.Swap(index, index + 1)) : FormBuilder.NoAction("down", "Move down"));
        if (type != BattlePassType.Rental)
            general.Add(form.Action("delete", "Delete", () => Passes.Delete(index), "Delete this Battle Pass? The ones after it move up."));

        AddLook(form, pass);
    }

    private static void AddLook(FormBuilder form, BattlePass pass)
    {
        var look = form.Section("Look",
            form.Choice("model", "Trainer", pass.Model, FormBuilder.Items(RevolutionNames.Models), model => SetModel(pass, model)),
            form.Choice("skin", "Skin", pass.Skin, FormBuilder.Items("Light", "Tan", "Dark"), skin => pass.Skin = skin)).Fields;
        var model = (ModelBR)pass.Model;
        if (!RevolutionNames.IsPlayer(model))
            return;
        var names = RevolutionNames.Gear;
        for (var category = GearCategory.Head; category <= GearCategory.Badges; category++)
        {
            var slot = category;
            // Everyone shares the badges of the first model.
            var (first, count) = GearUnlock.GetOffsetCount(category == GearCategory.Badges ? ModelBR.YoungBoy : model, category);
            look.Add(form.Choice($"gear{(int)category}", RevolutionNames.Categories[(int)category], GetGear(pass, category),
                FormBuilder.Items(names.AsSpan(first, count).ToArray()), gear => SetGear(pass, slot, gear)));
        }
    }

    /// <summary>Each model has clothes of its own, so the numbers of the old one make no sense for the new one.</summary>
    private static void SetModel(BattlePass pass, int model)
    {
        if (model == pass.Model)
            return;
        pass.Model = model;
        for (var category = GearCategory.Head; category <= GearCategory.Badges; category++)
            SetGear(pass, category, RevolutionNames.IsPlayer((ModelBR)model) ? GearUnlock.GetDefault((ModelBR)model, category) : 0);
        pass.ResetPresetIndexes();
    }

    private static int GetGear(BattlePass pass, GearCategory category) => category switch
    {
        GearCategory.Head => pass.Head,
        GearCategory.Hair => pass.Hair,
        GearCategory.Face => pass.Face,
        GearCategory.Top => pass.Top,
        GearCategory.Bottom => pass.Bottom,
        GearCategory.Shoes => pass.Shoes,
        GearCategory.Hands => pass.Hands,
        GearCategory.Bags => pass.Bag,
        GearCategory.Glasses => pass.Glasses,
        _ => pass.Badge,
    };

    private static void SetGear(BattlePass pass, GearCategory category, int gear) => _ = category switch
    {
        GearCategory.Head => pass.Head = gear,
        GearCategory.Hair => pass.Hair = gear,
        GearCategory.Face => pass.Face = gear,
        GearCategory.Top => pass.Top = gear,
        GearCategory.Bottom => pass.Bottom = gear,
        GearCategory.Shoes => pass.Shoes = gear,
        GearCategory.Hands => pass.Hands = gear,
        GearCategory.Bags => pass.Bag = gear,
        GearCategory.Glasses => pass.Glasses = gear,
        _ => pass.Badge = gear,
    };

    private static void AddPhrases(FormBuilder form, BattlePass pass)
    {
        const int shortText = 25, sentOutText = 27, longText = 51;
        Add("greeting", "Greeting", pass.Greeting, shortText, text => pass.Greeting = text,
            pass.PresetGreeting, on => pass.PresetGreeting = on, pass.PresetGreetingIndex, index => pass.PresetGreetingIndex = index);
        Add("sentOut", "Sending out a Pokémon", pass.SentOut, sentOutText, text => pass.SentOut = text,
            pass.PresetSentOut, on => pass.PresetSentOut = on, pass.PresetSentOutIndex, index => pass.PresetSentOutIndex = index);
        Add("shift1", "Calling back a Pokémon", pass.Shift1, shortText, text => pass.Shift1 = text,
            pass.PresetShift1, on => pass.PresetShift1 = on, pass.PresetShift1Index, index => pass.PresetShift1Index = index);
        Add("shift2", "Sending out the next one", pass.Shift2, shortText, text => pass.Shift2 = text,
            pass.PresetShift2, on => pass.PresetShift2 = on, pass.PresetShift2Index, index => pass.PresetShift2Index = index);
        Add("win", "Winning", pass.Win, longText, text => pass.Win = text,
            pass.PresetWin, on => pass.PresetWin = on, pass.PresetWinIndex, index => pass.PresetWinIndex = index);
        Add("lose", "Losing", pass.Lose, longText, text => pass.Lose = text,
            pass.PresetLose, on => pass.PresetLose = on, pass.PresetLoseIndex, index => pass.PresetLoseIndex = index);

        void Add(string id, string title, string text, int maxLength, Action<string> setText, bool isPreset, Action<bool> setPreset, ushort index, Action<ushort> setIndex) =>
            form.Section(title,
                RevolutionNames.AddText(form, id, "Text", text, maxLength, setText, true),
                form.Bool($"{id}Preset", "Use the phrase of the game", isPreset, setPreset),
                form.Int($"{id}Index", "Number of that phrase", index, 0, ushort.MaxValue, value => setIndex((ushort)value)));
    }

    private static void AddCreator(FormBuilder form, BattlePass pass)
    {
        const int maxName = 11, maxBirth = 3, codeLength = 4;
        form.Section("",
            RevolutionNames.AddText(form, "creator", "Name", pass.CreatorName, maxName, name => pass.CreatorName = name),
            RevolutionNames.AddText(form, "birthMonth", "Month of birth", pass.BirthMonth, maxBirth, text => pass.BirthMonth = text),
            RevolutionNames.AddText(form, "birthDay", "Day of birth", pass.BirthDay, maxBirth, text => pass.BirthDay = text),
            form.Choice("language", "Language", (int)pass.Language.ToLanguageID(), GameInfo.LanguageDataSource(3, EntityContext.Gen3),
                language => pass.Language = ((LanguageID)language).ToBattlePassLanguage()),
            form.Choice("country", "Country", pass.Country, Lists.OldCountries(4), country =>
            {
                if (country != pass.Country)
                    (pass.Country, pass.Region) = (country, 0);
            }),
            form.Choice("region", "Region", pass.Region, Lists.OldRegions(4, pass.Country & byte.MaxValue), region => pass.Region = region),
            RevolutionNames.AddIntroduction(form, pass.SelfIntroduction, pass.Language == BattlePassLanguage.Japanese, text => pass.SelfIntroduction = text),
            form.Text("regionCode", "Code of the game", pass.RegionCode.TrimEnd('\0'), codeLength, code =>
            {
                if (!code.All(char.IsAscii))
                    throw Invalid("The code can only have letters and digits.");
                pass.RegionCode = code;
            }),
            form.Hex("playerId", "Player ID", pass.PlayerID, 16, id => pass.PlayerID = id));

        form.Section("Battles",
            form.Int("battles", "All", pass.Battles, 0, int.MaxValue, value => pass.Battles = (int)value),
            form.Int("colosseumBattles", "Colosseum Battles", pass.RecordColosseumBattles, 0, int.MaxValue, value => pass.RecordColosseumBattles = (int)value),
            form.Int("freeBattles", "Free Battles", pass.RecordFreeBattles, 0, int.MaxValue, value => pass.RecordFreeBattles = (int)value),
            form.Int("wifiBattles", "Wi-Fi Battles", pass.RecordWiFiBattles, 0, int.MaxValue, value => pass.RecordWiFiBattles = (int)value));

        (int Clears, Action<int> Set)[] colosseums =
        [
            (pass.RecordGatewayColosseumClears, value => pass.RecordGatewayColosseumClears = value),
            (pass.RecordMainStreetColosseumClears, value => pass.RecordMainStreetColosseumClears = value),
            (pass.RecordWaterfallColosseumClears, value => pass.RecordWaterfallColosseumClears = value),
            (pass.RecordNeonColosseumClears, value => pass.RecordNeonColosseumClears = value),
            (pass.RecordCrystalColosseumClears, value => pass.RecordCrystalColosseumClears = value),
            (pass.RecordSunnyParkColosseumClears, value => pass.RecordSunnyParkColosseumClears = value),
            (pass.RecordMagmaColosseumClears, value => pass.RecordMagmaColosseumClears = value),
            (pass.RecordCourtyardColosseumClears, value => pass.RecordCourtyardColosseumClears = value),
            (pass.RecordSunsetColosseumClears, value => pass.RecordSunsetColosseumClears = value),
            (pass.RecordStargazerColosseumClears, value => pass.RecordStargazerColosseumClears = value),
        ];
        form.Section("Colosseums cleared", [.. colosseums.Select((colosseum, i) =>
            form.Int($"clears{i}", RevolutionNames.Colosseums[i], colosseum.Clears, 0, byte.MaxValue, value => colosseum.Set((int)value)))]);
    }
}
