using System.Buffers.Binary;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>Everything in generation 3 without an editor of its own, from SAV_Misc3.cs.</summary>
internal sealed partial class Misc3Form : SaveForm
{
    /// <summary>The first of the numbers that hold the Pokémon on the Trainer Card of FireRed and LeafGreen.</summary>
    private const int TrainerCardWork = 0x43;
    private const int MirageIslandWork = 0x24;
    private const int FameTimeRecord = 1;
    private const int MaxCount = 9999;

    private readonly SAV3 _save;
    private readonly ISaveBlock3LargeHoenn? _hoenn;
    private readonly IReadOnlyList<ComboItem> _records;

    public Misc3Form(SAV3 save)
    {
        _save = save;
        _hoenn = save.LargeBlock as ISaveBlock3LargeHoenn;
        _records = save switch
        {
            SAV3RS => GetRecords(RecID3RuSa.NUM_GAME_STATS),
            SAV3E => GetRecords(RecID3Emerald.NUM_GAME_STATS),
            _ => GetRecords(RecID3FRLG.NUM_GAME_STATS),
        };
        List<PageInfo> pages = [new(Main, "Main"), new("records", "Records")];
        if (_hoenn is not null)
            pages.AddRange([new("pokeblocks", "Pokéblocks"), new("decorations", "Decorations"), new("paintings", "Paintings")]);
        if (save.SmallBlock is ISaveBlock3SmallExpansion)
            pages.Add(new("minigames", "Minigames"));
        if (save is SAV3E)
            pages.AddRange([new("ferry", "Ferry"), new("frontier", "Battle Frontier")]);
        Pages = pages;
    }

    public override IReadOnlyList<PageInfo> Pages { get; }

    public override void Add(FormBuilder form, string page)
    {
        var name = page.Split(':')[0];
        switch (name, _hoenn)
        {
            case (Main, _):
                AddMain(form);
                break;
            case ("records", _):
                AddRecords(form);
                break;
            case ("pokeblocks", not null):
                AddPokeblocks(form, _hoenn);
                break;
            case ("pokeblock", not null):
                AddPokeblock(form, _hoenn, page);
                break;
            case ("decorations", not null):
                AddDecorations(form, _hoenn);
                break;
            case ("decoration", not null):
                AddDecorations(form, _hoenn, GetNumber(page, DecorationTitles.Length));
                break;
            case ("paintings", not null):
                AddPaintings(form, _hoenn);
                break;
            case ("painting", not null):
                AddPainting(form, _hoenn, GetNumber(page, PaintingTitles.Length));
                break;
            case ("minigames", _) when _save.SmallBlock is ISaveBlock3SmallExpansion small:
                AddMinigames(form, small);
                break;
            case ("ferry", _) when _save is SAV3E:
                AddFerry(form);
                break;
            case ("frontier", _) when _save is SAV3E:
                AddFrontier(form);
                break;
            case ("facility", _) when _save is SAV3E emerald:
                AddFacility(form, emerald, (BattleFrontierFacility3)GetNumber(page, FacilityTitles.Length));
                break;
            default:
                throw NoPage();
        }
    }

    private void AddMain(FormBuilder form)
    {
        var fields = form.Section("", form.Int("coins", "Coins", _save.Coin, 0, MaxCount, coins => _save.Coin = (uint)coins)).Fields;
        switch (_save)
        {
            case SAV3E emerald:
                var small = emerald.SmallBlock;
                fields.Add(form.Int("bp", "Battle Points", small.BP, 0, MaxCount, points => small.BP = (ushort)points));
                fields.Add(form.Int("bpEarned", "Battle Points earned in total", small.BPEarned, 0, ushort.MaxValue, points => small.BPEarned = (ushort)points));
                break;
            case SAV3FRLG kanto:
                fields.Add(form.Text("rival", "Rival's name", kanto.RivalName, 7, name =>
                {
                    if (kanto.RivalName != name) // setting it again would clear what is behind the text
                        kanto.RivalName = name;
                }));
                var length = kanto.LargeBlock.RivalNameTrash.Length;
                fields.Add(form.Bytes("rivalBytes", "Rival's name, stored bytes", Convert.ToHexString(kanto.LargeBlock.RivalNameTrash), length * 2,
                    hex => Convert.FromHexString(hex).CopyTo(kanto.LargeBlock.RivalNameTrash)));
                var card = form.Section("Pokémon on the Trainer Card").Fields;
                for (var i = 0; i < 6; i++)
                {
                    var index = TrainerCardWork + i;
                    card.Add(form.Choice($"card{i}", $"Pokémon {i + 1}", SpeciesConverter.GetNational3(_save.GetWork(index)), "species",
                        species => _save.SetWork(index, SpeciesConverter.GetInternal3((ushort)species))));
                }
                break;
        }
        if (_hoenn is not null)
            AddMirageIsland(form);
    }

    /// <summary>The island is there while the game's random number equals half of the PID of a Pokémon in the party.</summary>
    private void AddMirageIsland(FormBuilder form)
    {
        const string label = "Match the first Pokémon in the party";
        var isThere = Enumerable.Range(0, _save.PartyCount).Any(i => GetNumber(i) == _save.GetWork(MirageIslandWork));
        var canAppear = _save.PartyCount > 0 && !isThere;
        form.Section("Mirage Island", FormBuilder.Info("mirage", "Today", isThere ? "It is there" : "It is not there")).Actions.Add(canAppear
            ? form.Action("mirageIsland", label, () => _save.SetWork(MirageIslandWork, GetNumber(0)))
            : FormBuilder.NoAction("mirageIsland", label));

        ushort GetNumber(int index) => (ushort)_save.GetPartySlotAtIndex(index).PID;
    }

    /// <summary>PKHeX's own list of these needs reflection that ahead-of-time compilation does not have.</summary>
    /// <param name="end">The number of records, which PKHeX has as the last value.</param>
    private static IReadOnlyList<ComboItem> GetRecords<T>(T end) where T : struct, Enum =>
        [.. Enum.GetValues<T>().Where(record => !record.Equals(end)).Select(record => new ComboItem(Util.ToTitleCase(record.ToString().Replace('_', ' ')), Convert.ToInt32(record)))];

    private void AddRecords(FormBuilder form)
    {
        var fame = _save.GetRecord(FameTimeRecord);
        form.Section("Play time at the first victory over the Pokémon League",
            form.Int("fameHours", "Hours", fame >> 16, 0, MaxCount, hours => _save.SetRecord(FameTimeRecord, (fame & 0xFFFF) | ((uint)hours << 16))),
            form.Int("fameMinutes", "Minutes", (fame >> 8) & 0xFF, 0, 59, minutes => _save.SetRecord(FameTimeRecord, (fame & 0xFFFF00FF) | ((uint)minutes << 8))),
            form.Int("fameSeconds", "Seconds", fame & 0xFF, 0, 59, seconds => _save.SetRecord(FameTimeRecord, (fame & 0xFFFFFF00) | (uint)seconds)));
        var records = form.Section("Records").Fields;
        foreach (var record in form.Find(_records.Where(record => record.Value != FameTimeRecord), record => record.Text))
            records.Add(form.Int($"record{record.Value}", record.Text, _save.GetRecord(record.Value), 0, uint.MaxValue, value => _save.SetRecord(record.Value, (uint)value)));
    }

    private void AddMinigames(FormBuilder form, ISaveBlock3SmallExpansion small)
    {
        var (jump, berries) = _save is SAV3E ? (0x208, 0x20C) : (0xB0C, 0xB10);
        form.Section("Pokémon Jump",
            form.Int("jumpRow", "Jumps in a row", small.JoyfulJumpInRow, 0, MaxCount, value => small.JoyfulJumpInRow = (ushort)value),
            Score("jumpScore", jump),
            form.Int("jumpFive", "Excellent in a row", small.JoyfulJump5InRow, 0, MaxCount, value => small.JoyfulJump5InRow = (ushort)value),
            form.Int("jumpPlayers", "Games with 5 players", small.JoyfulJumpGamesMaxPlayers, 0, MaxCount, value => small.JoyfulJumpGamesMaxPlayers = (ushort)value));
        form.Section("Dodrio Berry-Picking",
            form.Int("berriesRow", "Berries picked", small.JoyfulBerriesInRow, 0, MaxCount, value => small.JoyfulBerriesInRow = (ushort)value),
            Score("berriesScore", berries),
            form.Int("berriesFive", "With 5 players in a row", small.JoyfulBerries5InRow, 0, MaxCount, value => small.JoyfulBerries5InRow = (ushort)value));
        form.Section("Berry Crush", form.Int("powder", "Berry Powder", small.BerryPowder, 0, 99999, value => small.BerryPowder = (uint)value));

        // PKHeX reads and writes only half of this number, so it cannot show scores above 65535.
        FormField Score(string id, int offset) => form.Int(id, "High score", BinaryPrimitives.ReadUInt32LittleEndian(small.Data[offset..]), 0, 99990,
            value => BinaryPrimitives.WriteUInt32LittleEndian(small.Data[offset..], (uint)value));
    }

    private const ushort OldSeaMap = 0x178;
    private static ReadOnlySpan<ushort> Tickets => [0x109, 0x113, 0x172, 0x173];

    private void AddFerry(FormBuilder form)
    {
        form.Section("Ferry", Flag("ride", "The ferry can be used", 0x864));
        form.Section("Places it can go to",
            Flag("reachSouthern", "Southern Island", 0x8B3),
            Flag("reachBirth", "Birth Island", 0x8D5),
            Flag("reachFaraway", "Faraway Island", 0x8D6),
            Flag("reachNavel", "Navel Rock", 0x8E0),
            Flag("reachFrontier", "Battle Frontier", 0x1D0));
        form.Section("Initial event",
            Flag("initialSouthern", "Southern Island", 0x1AE),
            Flag("initialBirth", "Birth Island", 0x1AF),
            Flag("initialFaraway", "Faraway Island", 0x1B0),
            Flag("initialNavel", "Navel Rock", 0x1DB));
        var actions = form.Section("Tickets").Actions;
        actions.Add(GiveAction("tickets", "Get all tickets", _save.Japanese ? [.. Tickets, OldSeaMap] : [.. Tickets], null));
        if (!_save.Japanese)
            actions.Add(GiveAction("oldSeaMap", "Get the Old Sea Map", [OldSeaMap], "The Old Sea Map was only given out in Japan. Add it to this save from another region?"));

        FormField Flag(string id, string label, int flag) => form.Bool(id, label, _save.GetEventFlag(flag), on => _save.SetEventFlag(flag, on));

        FormAction GiveAction(string id, string label, ushort[] items, string? confirm)
        {
            var pocket = _save.Inventory.GetPouch(InventoryType.KeyItems);
            return items.All(pocket.HasItem) ? FormBuilder.NoAction(id, label) : form.Action(id, label, () => form.Message = Give(items), confirm);
        }
    }

    private string Give(ushort[] items)
    {
        var bag = _save.Inventory;
        var pocket = bag.GetPouch(InventoryType.KeyItems);
        var missing = items.Where(item => !pocket.HasItem(item)).ToList();
        var free = pocket.Items.Where(place => place.Index == 0).ToList();
        if (free.Count < missing.Count)
            throw Invalid("There is not enough space for key items. Remove some in the Items editor first.");
        foreach (var (place, item) in free.Zip(missing))
            (place.Index, place.Count) = (item, 1);
        bag.CopyTo(_save);
        var names = GameInfo.Strings.GetItemStrings(_save.Context, _save.Version);
        return $"Added to the key items: {string.Join(", ", missing.Select(item => names[item]))}";
    }
}
