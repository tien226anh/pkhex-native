using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The Safari Zone of HeartGold and SoulSilver, from SAV_Safari4.cs, SafariArea4Editor.cs and SafariArea4View.cs.</summary>
internal sealed class SafariForm(SAV4HGSS save) : SaveForm
{
    private const int AreaCount = SafariZoneAreaSet4.MapCountConfiguration;
    private const int MaxObjects = SafariZoneArea4.BlockCount;
    private const int World = SafariZoneMap4.WorldSize;
    private const int Removed = -1;

    private static readonly string[] MapNames =
        [.. Enum.GetValues<SafariZoneType4>().Select(map => map == SafariZoneType4.RockyBeach ? "Rocky Beach" : map.ToString())];

    private static readonly IReadOnlyList<ComboItem> Maps = FormBuilder.Items(MapNames);
    private static readonly IReadOnlyList<ComboItem> Kinds = FormBuilder.Items(GameInfo.Strings.safariblocks);
    private static readonly IReadOnlyList<ComboItem> KindsOrNone = [new ComboItem("Remove", Removed), .. Kinds];

    /// <summary>What tapping the map adds.</summary>
    private int _kind;

    public override void Continue(SaveForm earlier) => _kind = ((SafariForm)earlier)._kind;

    public override IReadOnlyList<PageInfo> Pages { get; } =
        [new(Main, "General"), new("self", "Your areas"), new("link", "Areas of a friend"), new("leader", "Friend")];

    public override void Add(FormBuilder form, string page)
    {
        switch (page.Split(':')[0])
        {
            case Main:
                AddGeneral(form);
                break;
            case "self" when page == "self":
                AddSet(form, page, () => save.Safari.Self);
                break;
            case "link" when page == "link":
                AddSet(form, page, () => save.Safari.Link);
                break;
            case "leader":
                AddLeader(form);
                break;
            case "self":
                AddArea(form, page, () => save.Safari.Self);
                break;
            case "link":
                AddArea(form, page, () => save.Safari.Link);
                break;
            default:
                throw NoPage();
        }
    }

    private void AddGeneral(FormBuilder form)
    {
        var safari = save.Safari;
        form.Section("",
            form.Bool("switcher", "Areas can be changed", safari.AreaSwitcherState == 1, on => safari.AreaSwitcherState = (byte)(on ? 1 : 0)),
            form.Int("objects", "Objects unlocked", safari.ObjectUnlockLevel, 0, 63, level => safari.ObjectUnlockLevel = (byte)level,
                "1 for the waterside, 2 also for plains, 3 also for forests, 4 for all"),
            form.Int("delay", "Days until the next change", safari.DayDelay, 0, byte.MaxValue, days => safari.DayDelay = (byte)days),
            form.Int("minutes", "Minutes played", safari.ElapsedPlayMinutes, 0, ushort.MaxValue, minutes => safari.ElapsedPlayMinutes = (ushort)minutes));
    }

    private static void AddSet(FormBuilder form, string page, Func<SafariZoneAreaSet4> get)
    {
        var set = get();
        form.Section("Areas", [.. set.Configurations.Select((area, i) => FormBuilder.Link($"{page}:{i}", $"Area {i + 1}", $"{Name(area.Map)}, objects: {Math.Min(area.Count, (byte)MaxObjects)}"))]);
        form.Section("How long the areas were used", [.. MapNames.Select((name, i) => form.Int($"age{i}", name, set.GetMapAge((SafariZoneType4)i), 0, byte.MaxValue, age =>
        {
            set.SetMapAge((SafariZoneType4)i, (byte)age);
            set.FlushMapAges();
        }))]).Actions.Add(form.Action("ages", "Highest for all", () =>
        {
            for (var i = 0; i < MapNames.Length; i++)
                set.SetMapAge((SafariZoneType4)i, byte.MaxValue);
            set.FlushMapAges();
        }));
    }

    private static string Name(SafariZoneType4 map) => (int)map < MapNames.Length ? MapNames[(int)map] : $"#{(int)map}";

    private void AddLeader(FormBuilder form)
    {
        var leader = save.Safari.LinkLeader;
        form.Section("Whose areas these are",
            form.Bool("linked", "Has areas of a friend", leader.IsLinked, on => leader.IsLinked = on),
            form.Text("name", "Name", leader.OriginalTrainerName, 7, name =>
            {
                if (name != leader.OriginalTrainerName) // setting it again would clear what is behind the text
                    leader.OriginalTrainerName = name;
            }),
            form.Choice("gender", "Gender", leader.Gender, FormBuilder.Items("Male", "Female"), gender => leader.Gender = (byte)gender),
            form.Int("tid", "Trainer ID", leader.ID32 & 0xFFFF, 0, ushort.MaxValue, id => leader.ID32 = (leader.ID32 & 0xFFFF0000) | (uint)id),
            form.Int("sid", "Secret ID", leader.ID32 >> 16, 0, ushort.MaxValue, id => leader.ID32 = (leader.ID32 & 0xFFFF) | ((uint)id << 16)),
            form.Choice("language", "Language", leader.Language, Languages, language => leader.Language = (byte)language),
            form.Choice("version", "Game", (int)leader.Version, Versions, version => leader.Version = (GameVersion)version),
            form.Hex("time", "Time", (ulong)leader.Timestamp, 16, time => leader.Timestamp = (long)time),
            form.Hex("offset", "Time difference", (ulong)leader.Offset, 16, offset => leader.Offset = (long)offset));
    }

    private static readonly IReadOnlyList<ComboItem> Languages = [new ComboItem("None", 0), .. GameInfo.LanguageDataSource(4, EntityContext.Gen4)];

    private static readonly IReadOnlyList<ComboItem> Versions =
        [new ComboItem("None", 0), .. ((GameVersion[])[GameVersion.HG, GameVersion.SS]).Select(version => new ComboItem(GameInfo.GetVersionName(version), (int)version))];

    private void AddArea(FormBuilder form, string page, Func<SafariZoneAreaSet4> get)
    {
        var index = GetNumber(page, AreaCount);
        (form.Title, form.Parent) = ($"Area {index + 1}", page.Split(':')[0]);
        var set = get();
        var area = set.Configurations[index];
        // The count says how many places are in use.
        var objects = area.Objects.Take(Math.Min(area.Count, (byte)MaxObjects)).ToList();
        var placements = new SafariZonePlacement4[objects.Count];
        SafariZoneMap4.Evaluate(area.Map, objects.ToArray(), placements);

        form.Section("", form.Choice("map", "Area", (int)area.Map, Maps, map =>
        {
            area.Map = (SafariZoneType4)map;
            Store();
        }));
        form.Section("Map",
            form.Choice("add", "Object to place", _kind, Kinds, kind =>
            {
                _kind = kind;
                form.OnlyView = true;
            }),
            form.Picture("picture", "Map", Draw(area.Map, objects, placements), Tap, "Tap a free place to put the object there. Numbers are those in the list."));

        var table = form.Table(objects.Count > 0 ? "Objects" : "", "Object", "X", "Z", "Y");
        for (var i = 0; i < objects.Count; i++)
        {
            var number = i;
            var name = $"Object {i + 1}";
            table.Rows.Add(new FormRow($"{i + 1}",
            [
                form.Choice($"kind{i}", name, (int)objects[i].Type, KindsOrNone, kind =>
                {
                    if (kind == Removed)
                        objects.RemoveAt(number);
                    else
                        objects[number] = objects[number] with { Type = (SafariZoneObjectType4)kind };
                    Store();
                }, Describe(placements[i])),
                form.Int($"x{i}", $"{name}, X", objects[i].X, 0, World - 1, x => Move(number, objects[number] with { X = (byte)x })),
                form.Int($"z{i}", $"{name}, Z", objects[i].Z, 0, World - 1, z => Move(number, objects[number] with { Z = (byte)z })),
                form.Int($"y{i}", $"{name}, height", objects[i].Y, 0, byte.MaxValue, y =>
                {
                    objects[number] = objects[number] with { Y = (byte)y };
                    Store();
                }),
            ]));
        }

        var actions = form.Section().Actions;
        actions.Add(form.ImportAction("import", "Import", (_, data) =>
        {
            if (data.Length != SafariZoneArea4.SIZE || data[0] >= MapNames.Length || data[1] > MaxObjects)
                throw Invalid("This file does not have an area of the Safari Zone.");
            area.Read(data);
            set.FlushConfiguration(index);
        }));
        actions.Add(form.ExportAction("export", "Export", () =>
        {
            var data = new byte[SafariZoneArea4.SIZE];
            area.Write(data, autoCount: false);
            return new FormFile($"{Name(area.Map)}.bin", data);
        }));
        actions.Add(form.Action("clear", "Remove all objects", () =>
        {
            objects.Clear();
            Store();
        }, "Remove all objects from this area?"));

        void Tap(int x, int z)
        {
            var found = objects.FindLastIndex(placed => IsAt(placed, x, z));
            if (found >= 0)
            {
                form.OnlyView = true;
                form.Message = $"{found + 1}: {Kinds[Math.Min((int)objects[found].Type, Kinds.Count - 1)].Text}. Change it in the list.";
                return;
            }
            if (objects.Count == MaxObjects)
                throw Invalid($"An area has at most {MaxObjects} objects.");
            objects.Add(new SafariZoneObject4 { Type = (SafariZoneObjectType4)_kind, X = (byte)x, Z = (byte)z, Y = GetHeight(x, z) });
            Store();
        }

        // An object stands on the ground of its new place. The height can still be changed afterwards.
        void Move(int number, SafariZoneObject4 moved)
        {
            objects[number] = SafariZoneMap4.IsPlaceable(area.Map, moved.X, moved.Z) ? moved with { Y = GetHeight(moved.X, moved.Z) } : moved;
            Store();
        }

        byte GetHeight(int x, int z) => (byte)Math.Max(0, SafariZoneMap4.GetHeight(area.Map, x, z));

        void Store()
        {
            area.ClearObjects();
            objects.CopyTo(area.Objects);
            area.Count = (byte)objects.Count;
            set.FlushConfiguration(index);
        }
    }

    private static string? Describe(SafariZonePlacement4 placement) => placement switch
    {
        SafariZonePlacement4.None => null,
        SafariZonePlacement4.Overlap => "Overlaps",
        _ => "Not possible here",
    };

    private static bool IsAt(SafariZoneObject4 placed, int x, int z)
    {
        var (width, depth) = SafariZoneMap4.GetSize(placed.Type);
        return x >= placed.X && x < placed.X + width && z >= placed.Z && z < placed.Z + depth;
    }

    private static Canvas Draw(SafariZoneType4 map, List<SafariZoneObject4> objects, SafariZonePlacement4[] placements)
    {
        const int land = 0xBEDCA0, water = 0x96BEEB, nothing = 0x3C3C3C, fine = 0x7A4A1E, wrong = 0xC62828;
        const int scale = 16;
        var canvas = new Canvas(World, World, scale);
        for (var z = 0; z < World; z++)
        {
            for (var x = 0; x < World; x++)
            {
                canvas.Fill(x, z, 1, 1, SafariZoneMap4.IsWater(map, x, z) ? water : SafariZoneMap4.IsLand(map, x, z) ? land : nothing);
                canvas.FillPixels((x * scale) + scale - 1, z * scale, 1, scale, 0x808080);
                canvas.FillPixels(x * scale, (z * scale) + scale - 1, scale, 1, 0x808080);
            }
        }
        for (var i = 0; i < objects.Count; i++)
        {
            var (x, z) = (objects[i].X, objects[i].Z);
            var (width, depth) = SafariZoneMap4.GetSize(objects[i].Type);
            canvas.Fill(x, z, width, depth, placements[i] == SafariZonePlacement4.None ? fine : wrong);
            canvas.Frame(x, z, width, depth, 0);
            canvas.Number(i + 1, (x * scale) + (i < 9 ? 6 : 2), (z * scale) + 5, 0xFFFFFF);
        }
        return canvas;
    }
}
