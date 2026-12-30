using System.Buffers.Binary;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The trainer of Pokémon Battle Revolution, from SAV_Trainer4BR.cs.</summary>
internal sealed class RevolutionTrainerForm(SAV4BR save) : SaveForm
{
    private const string RecordPage = "records";
    private const int MaxRecord = 0xFF_FFFF; // has three bytes

    public override IReadOnlyList<PageInfo> Pages { get; } = [new(Main, "Trainer"), new(RecordPage, "Records")];

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            AddTrainer(form);
        else if (page == RecordPage)
            AddRecords(form);
        else
            throw NoPage();
    }

    private void AddTrainer(FormBuilder form)
    {
        form.Section("",
            RevolutionNames.AddText(form, "name", "Name", save.CurrentOT, save.MaxStringLengthTrainer, name => save.CurrentOT = name),
            form.Int("tid", "Trainer ID", save.TID16, 0, ushort.MaxValue, id => save.TID16 = (ushort)id),
            form.Int("sid", "Secret ID", save.SID16, 0, ushort.MaxValue, id => save.SID16 = (ushort)id),
            form.Int("money", "Poké Coupons", save.Money, 0, save.MaxMoney, money => save.Money = (uint)money),
            form.Choice("language", "Language", save.Language, GameInfo.LanguageDataSource(3, EntityContext.Gen4), language => save.Language = language));

        form.Section("Time played",
            form.Int("hours", "Hours", save.PlayedHours, 0, ushort.MaxValue, hours => SetTime((int)hours, save.PlayedMinutes, save.PlayedSeconds)),
            form.Int("minutes", "Minutes", save.PlayedMinutes, 0, 59, minutes => SetTime(save.PlayedHours, (int)minutes, save.PlayedSeconds)),
            form.Int("seconds", "Seconds", save.PlayedSeconds, 0, 59, seconds => SetTime(save.PlayedHours, save.PlayedMinutes, (int)seconds)));

        const int maxBirth = 3; // digits, although PKHeX lets the user enter four
        form.Section("About you",
            RevolutionNames.AddText(form, "birthMonth", "Month of birth", save.BirthMonth, maxBirth, text => save.BirthMonth = text),
            RevolutionNames.AddText(form, "birthDay", "Day of birth", save.BirthDay, maxBirth, text => save.BirthDay = text),
            form.Choice("country", "Country", save.Country, Lists.OldCountries(4), country =>
            {
                if (country != save.Country)
                    SetCountry(country, 0);
            }),
            form.Choice("region", "Region", save.Region, Lists.OldRegions(4, save.Country & byte.MaxValue), region => SetCountry(save.Country, region)),
            RevolutionNames.AddIntroduction(form, save.SelfIntroduction, save.Japanese, text => save.SelfIntroduction = text),
            form.Hex("playerId", "Player ID", save.PlayerID, 16, id => save.PlayerID = id));
    }

    /// <summary>Setting only the hours in PKHeX.Core clears the rest.</summary>
    private void SetTime(int hours, int minutes, int seconds) => (save.PlayedHours, save.PlayedMinutes, save.PlayedSeconds) = (hours, minutes, seconds);

    /// <summary>PKHeX.Core reads these from here, but writes them into the Pokémon of the party.</summary>
    private void SetCountry(int country, int region)
    {
        BinaryPrimitives.WriteUInt16BigEndian(save.Data[0x3C0..], (ushort)country);
        BinaryPrimitives.WriteUInt16BigEndian(save.Data[0x3C2..], (ushort)region);
    }

    private void AddRecords(FormBuilder form)
    {
        form.Section("Battles",
            form.Int("battles", "All", save.RecordTotalBattles, 0, MaxRecord, value => save.RecordTotalBattles = (uint)value),
            form.Int("colosseumBattles", "Colosseum Battles", save.RecordColosseumBattles, 0, MaxRecord, value => save.RecordColosseumBattles = (uint)value),
            form.Int("freeBattles", "Free Battles", save.RecordFreeBattles, 0, MaxRecord, value => save.RecordFreeBattles = (uint)value),
            form.Int("wifiBattles", "Wi-Fi Battles", save.RecordWiFiBattles, 0, MaxRecord, value => save.RecordWiFiBattles = (uint)value));

        // In the order of the names.
        (byte Clears, Action<byte> SetClears, bool IsOpen, Action<bool> SetOpen)[] colosseums =
        [
            (save.RecordGatewayColosseumClears, value => save.RecordGatewayColosseumClears = value, save.UnlockedGatewayColosseum, on => save.UnlockedGatewayColosseum = on),
            (save.RecordMainStreetColosseumClears, value => save.RecordMainStreetColosseumClears = value, save.UnlockedMainStreetColosseum, on => save.UnlockedMainStreetColosseum = on),
            (save.RecordWaterfallColosseumClears, value => save.RecordWaterfallColosseumClears = value, save.UnlockedWaterfallColosseum, on => save.UnlockedWaterfallColosseum = on),
            (save.RecordNeonColosseumClears, value => save.RecordNeonColosseumClears = value, save.UnlockedNeonColosseum, on => save.UnlockedNeonColosseum = on),
            (save.RecordCrystalColosseumClears, value => save.RecordCrystalColosseumClears = value, save.UnlockedCrystalColosseum, on => save.UnlockedCrystalColosseum = on),
            (save.RecordSunnyParkColosseumClears, value => save.RecordSunnyParkColosseumClears = value, save.UnlockedSunnyParkColosseum, on => save.UnlockedSunnyParkColosseum = on),
            (save.RecordMagmaColosseumClears, value => save.RecordMagmaColosseumClears = value, save.UnlockedMagmaColosseum, on => save.UnlockedMagmaColosseum = on),
            (save.RecordCourtyardColosseumClears, value => save.RecordCourtyardColosseumClears = value, save.UnlockedCourtyardColosseum, on => save.UnlockedCourtyardColosseum = on),
            (save.RecordSunsetColosseumClears, value => save.RecordSunsetColosseumClears = value, save.UnlockedSunsetColosseum, on => save.UnlockedSunsetColosseum = on),
            (save.RecordStargazerColosseumClears, value => save.RecordStargazerColosseumClears = value, save.UnlockedStargazerColosseum, on => save.UnlockedStargazerColosseum = on),
        ];
        var table = form.Table("Colosseums", "Open", "Cleared");
        for (var i = 0; i < colosseums.Length; i++)
        {
            var (name, (clears, setClears, isOpen, setOpen)) = (RevolutionNames.Colosseums[i], colosseums[i]);
            table.Rows.Add(new FormRow(name,
                [form.Bool($"open{i}", $"{name} open", isOpen, setOpen), form.Int($"clears{i}", $"{name} cleared", clears, 0, byte.MaxValue, value => setClears((byte)value))]));
        }
        form.Section("", form.Bool("postGame", "Finished the story", save.UnlockedPostGame, on => save.UnlockedPostGame = on))
            .Actions.Add(form.Action("openAll", "Open all Colosseums", () =>
            {
                foreach (var (_, _, _, setOpen) in colosseums)
                    setOpen(true);
            }));
    }
}
