using PKHeX.Core;

namespace PkhexBridge;

/// <summary>What only some of the people in Join Avenue have.</summary>
internal sealed partial class JoinAvenueForm
{
    private static readonly string[] Shops = ["Raffle Shop", "Beauty Salon", "Market", "Flower Shop", "Dojo", "Nursery", "Antique Shop", "Café"];
    private static readonly IReadOnlyList<ComboItem> ShopKinds = [new("None", -1), .. Shops.Select((name, i) => new ComboItem(name, i))];

    private static readonly string[] Records =
        ["Link trades", "Nicknames given", "Customers", "Money spent", "People passed by", "Link battles", "Pokémon caught", "Eggs hatched"];

    /// <summary>A shop is one number in the save, and 0 means none.</summary>
    /// <remarks>PKHeX reads it like this too, but multiplies with other numbers when it writes one.</remarks>
    private readonly record struct Shop(int Version, int Kind, int Level)
    {
        public const int Versions = JoinAvenueVisitor5.ShopVersionCount, Levels = JoinAvenueVisitor5.ShopMaxRank;

        public static readonly Shop None = new(0, -1, 0);

        public static Shop Read(ushort value) => value == 0 ? None
            : new Shop((value - 1) / (Levels * Shops.Length) % Versions, (value - 1) / Levels % Shops.Length, (value - 1) % Levels);

        public ushort Write() => (ushort)(Kind < 0 ? 0 : (((Version * Shops.Length) + Kind) * Levels) + Level + 1);
    }

    private static string DescribeShop(ushort value, byte rank) =>
        Shop.Read(value) is { Kind: >= 0 } shop ? $"{Shops[shop.Kind]}, rank {rank}" : "No shop";

    private static void AddFan(FormBuilder form, JoinAvenueFan5 fan) => form.Section("Fan",
        form.Choice("species", "Pokémon", fan.Species, "species", species => fan.Species = (ushort)species),
        form.Int("bubble", "Who the text is for", fan.BubbleTarget, 0, byte.MaxValue, value => fan.BubbleTarget = (byte)value),
        form.Int("unknown4C", "0x4C", fan.Unknown4C, 0, byte.MaxValue, value => fan.Unknown4C = (byte)value),
        form.Int("unknown4D", "0x4D", fan.Unknown4D, 0, byte.MaxValue, value => fan.Unknown4D = (byte)value),
        form.Int("unknown4E", "0x4E", fan.Unknown4F, 0, byte.MaxValue, value => fan.Unknown4F = (byte)value),
        form.Int("unknown52", "0x52", fan.Unknown52, 0, ushort.MaxValue, value => fan.Unknown52 = (ushort)value),
        form.Int("unknown54", "0x54", fan.Unknown54, 0, byte.MaxValue, value => fan.Unknown54 = (byte)value),
        form.Int("unknown56", "0x56", fan.Unknown56, 0, byte.MaxValue, value => fan.Unknown56 = (byte)value),
        form.Int("unknown5A", "0x5A", fan.Unknown5A, 0, ushort.MaxValue, value => fan.Unknown5A = (ushort)value));

    private static void AddVisitor(FormBuilder form, JoinAvenueVisitor5 visitor)
    {
        AddShop("shop", "Shop", visitor.ShopType, value => visitor.ShopType = value,
            form.Int("shopRank", "Rank", visitor.ShopRank, 0, JoinAvenueVisitor5.ShopMaxRank, rank => visitor.ShopRank = (byte)rank),
            form.Int("shopPoints", "Points", visitor.ShopExperience, 0, ushort.MaxValue, points => visitor.ShopExperience = (ushort)points),
            form.Bool("shopChange", "Can change the shop", visitor.IsShopChangeAllowed, on => visitor.IsShopChangeAllowed = on),
            form.Hex("inventory", "Has goods", visitor.IsInventory, 8, value => visitor.IsInventory = (uint)value, "1 for yes, 0 for no"),
            form.Int("shopWork", "State of the shop", visitor.ShopWork, 0, ushort.MaxValue, value => visitor.ShopWork = (ushort)value));
        AddShop("wish", "Shop that this person looks for", visitor.DesiredShopType, value => visitor.DesiredShopType = value);

        form.Section("Player",
            form.Choice("origin", "Comes from", visitor.Origin, FormBuilder.Items("The game", "Another player"), origin => visitor.Origin = (ushort)origin),
            form.Int("avenueLevel", "Rank of the avenue", visitor.JoinAvenueLevel, 0, 127, value => visitor.JoinAvenueLevel = (byte)value),
            form.Int("avenueRank", "Rank of the avenue when met", visitor.JoinAvenueRank, 0, byte.MaxValue, value => visitor.JoinAvenueRank = (byte)value),
            form.Int("dexSeen", "Pokémon seen", visitor.DexSeen, 0, 1023, value => visitor.DexSeen = (ushort)value),
            form.Choice("favorite", "First Pokémon", visitor.FavoriteSpecies, "species", species => visitor.FavoriteSpecies = (ushort)species),
            form.Int("medals", "Medals", visitor.MedalCount, 0, byte.MaxValue, value => visitor.MedalCount = (byte)value),
            form.Int("medalHints", "Medal hints", visitor.MedalHint, 0, byte.MaxValue, value => visitor.MedalHint = (byte)value),
            form.Int("medalRank", "Medal rank", visitor.MedalRank, 0, byte.MaxValue, value => visitor.MedalRank = (byte)value),
            AddDate("started", "Began the adventure", visitor.DateAdventureStart, date => visitor.DateAdventureStart = date),
            AddDate("hallOfFame", "Entered the Hall of Fame", visitor.DateHallOfFame, date => visitor.DateHallOfFame = date),
            AddDate("date1", "Unknown date", visitor.Date1, date => visitor.Date1 = date));

        ReadOnlySpan<byte> counts =
        [
            visitor.ShopCountRaffle, visitor.ShopCountSalon, visitor.ShopCountMarket, visitor.ShopCountFlorist,
            visitor.ShopCountDojo, visitor.ShopCountNurse, visitor.ShopCountAntique, visitor.ShopCountCafe,
        ];
        Action<byte>[] setCounts =
        [
            value => visitor.ShopCountRaffle = value, value => visitor.ShopCountSalon = value, value => visitor.ShopCountMarket = value, value => visitor.ShopCountFlorist = value,
            value => visitor.ShopCountDojo = value, value => visitor.ShopCountNurse = value, value => visitor.ShopCountAntique = value, value => visitor.ShopCountCafe = value,
        ];
        var shops = form.Section("Shops in the avenue of this person").Fields;
        for (var i = 0; i < Shops.Length; i++)
        {
            var setCount = setCounts[i];
            shops.Add(form.Int($"shops{i}", Shops[i], counts[i], 0, 15, value => setCount((byte)value)));
        }

        var records = form.Section("Records").Fields;
        for (var i = 0; i < Records.Length; i++)
        {
            var record = (JoinAvenueRecordIndex5)i;
            records.Add(form.Int($"record{i}", Records[i], visitor.GetRecord(record), 0, uint.MaxValue, value => visitor.SetRecord(record, (uint)value)));
        }

        var activities = form.Section("Last activities").Fields;
        for (var i = 0; i < JoinAvenueVisitor5.ActivityCount; i++)
        {
            var index = i;
            activities.Add(form.Int($"activity{i}", $"Activity {i + 1}", visitor.GetActivity(i), 0, byte.MaxValue, value => visitor.SetActivity(index, (byte)value)));
            activities.Add(AddDate($"activityDate{i}", $"Date of activity {i + 1}", visitor.GetActivityDate(i), date => visitor.SetActivityDate(index, date)));
        }

        var answers = form.Section("Answers to questions").Fields;
        for (var i = 0; i < JoinAvenueVisitor5.TriviaCount; i++)
        {
            var index = i;
            answers.Add(form.Int($"answer{i}", $"Question {i + 1}", visitor.GetTrivia(i), 0, byte.MaxValue, value => visitor.SetTrivia(index, (byte)value),
                $"The game has answers up to {JoinAvenue5.TriviaMax[i]}"));
        }

        form.Section("More unknown values",
            form.Bool("flag2C", "0x2C", visitor.IsFlag2C, on => visitor.IsFlag2C = on),
            form.Int("unknown2D", "0x2D", visitor.Unused2D, 0, byte.MaxValue, value => visitor.Unused2D = (byte)value),
            form.Int("unknownA8", "0xA8", visitor.UnknownA8, 0, byte.MaxValue, value => visitor.UnknownA8 = (byte)value),
            form.Bool("flagA91", "0xA9, bit 1", visitor.IsFlagA9_1, on => visitor.IsFlagA9_1 = on),
            form.Bool("flagA92", "0xA9, bit 2", visitor.IsFlagA9_2, on => visitor.IsFlagA9_2 = on),
            form.Bool("flagAA", "0xAA", visitor.IsFlagAA, on => visitor.IsFlagAA = on),
            form.Int("unknownAC", "0xAC", visitor.UnknownAC, 0, byte.MaxValue, value => visitor.UnknownAC = (byte)value),
            form.Hex("unknownB8", "0xB8", visitor.UnusedB8, 8, value => visitor.UnusedB8 = (uint)value),
            form.Int("bits0", "0xBC, bits 0 to 8", visitor.UnknownBits0_8, 0, 511, value => visitor.UnknownBits0_8 = (ushort)value),
            form.Bool("bit9", "0xBC, bit 9", visitor.IsUnknownBits9, on => visitor.IsUnknownBits9 = on),
            form.Int("bits10", "0xBC, bits 10 to 12", visitor.UnknownBits10, 0, 7, value => visitor.UnknownBits10 = (byte)value),
            form.Int("bits13", "0xBC, bits 13 to 20", visitor.UnknownBits13_20, 0, byte.MaxValue, value => visitor.UnknownBits13_20 = (byte)value),
            form.Int("bits21", "0xBC, bits 21 to 27", visitor.UnknownBits21_27, 0, 127, value => visitor.UnknownBits21_27 = (byte)value),
            form.Int("bits28", "0xBC, bits 28 to 31", visitor.UnknownBits28_31, 0, 15, value => visitor.UnknownBits28_31 = (byte)value));

        void AddShop(string id, string title, ushort value, Action<ushort> set, params ReadOnlySpan<FormField> more)
        {
            var shop = Shop.Read(value);
            List<FormField> fields = [form.Choice($"{id}Kind", "Kind", shop.Kind, ShopKinds, kind => set((shop with { Kind = kind }).Write()))];
            if (shop.Kind >= 0)
            {
                fields.Add(form.Int($"{id}Level", "Goods for level", shop.Level + 1, 1, Shop.Levels, level => set((shop with { Level = (int)level - 1 }).Write())));
                fields.Add(form.Int($"{id}Version", "Variant", shop.Version + 1, 1, Shop.Versions, version => set((shop with { Version = (int)version - 1 }).Write())));
            }
            form.Section(title, [.. fields, .. more]);
        }

        FormField AddDate(string id, string label, JoinAvenueDate5 value, Action<JoinAvenueDate5> set) => form.Date(id, label, value.Date, date =>
        {
            CheckYear(date);
            set(new JoinAvenueDate5(0) { Date = date });
        });
    }
}
