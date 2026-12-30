using System.Buffers.Binary;
using PKHeX.Core;

namespace PkhexBridge;

// The Battle Tower and the Battle Frontier.
internal sealed partial class Misc4Form
{
    /// <summary>By <see cref="BattleFrontierFacility4"/>.</summary>
    private static readonly string[] FacilityTitles = ["Battle Tower", "Battle Factory", "Battle Hall", "Battle Castle", "Battle Arcade"];

    private static readonly string[] Modes = ["Singles", "Doubles", "Multi"];
    private static readonly string[] TowerModes = ["Singles", "Doubles", "Multi with a trainer", "Multi with a friend", "Wi-Fi"];

    private static readonly IReadOnlyList<ComboItem> Prints = FormBuilder.Items("None", "Silver, ready to receive", "Silver", "Gold, ready to receive", "Gold");

    /// <summary>Where a facility keeps its results.</summary>
    /// <param name="Size">How many bytes the results of each mode take.</param>
    /// <param name="Flags">Which challenges go on, with one bit for each mode.</param>
    private sealed record Results(int Start, int Size, int Flags);

    private Results GetResults(int facility) => (_save, facility) switch
    {
        (SAV4DP, _) => new(0x5FCA, 4, 0x6601),
        (SAV4Pt, 0) => new(0x68E0, 4, 0x723D),
        (SAV4Pt, 1) => new(0x68F4, 0x10, 0x7EF8),
        (SAV4Pt, 2) => new(0x6924, 0x18, 0x7EFC),
        (SAV4Pt, 3) => new(0x696C, 0x10, 0x7F00),
        (SAV4Pt, _) => new(0x699C, 4, 0x7F04),
        (_, 0) => new(0x5264, 4, 0x5BC1),
        (_, 1) => new(0x5278, 0x10, 0x687C),
        (_, 2) => new(0x52A8, 0x18, 0x6880),
        (_, 3) => new(0x52F0, 0x10, 0x6884),
        _ => new(0x5320, 4, 0x6888),
    };

    /// <summary>The number of the event value for the print of the first facility.</summary>
    private int FirstPrint => _save is SAV4Pt ? 79 : 77;

    private ushort Read(int offset) => BinaryPrimitives.ReadUInt16LittleEndian(_save.General[offset..]);
    private void Write(int offset, long value) => BinaryPrimitives.WriteUInt16LittleEndian(_save.General[offset..], (ushort)value);

    private void AddFrontier(FormBuilder form)
    {
        if (_save is SAV4DP)
        {
            AddTower(form);
            return;
        }
        form.Section("Facilities", [.. FacilityTitles.Select((title, i) =>
        {
            var print = _save.GetWork(FirstPrint + i);
            return FormBuilder.Link($"facility:{i}", title, print == 0 || print >= Prints.Count ? "No print" : $"Print: {Prints[print].Text}");
        })]);
    }

    private void AddFacility(FormBuilder form, int facility)
    {
        (form.Title, form.Parent) = (FacilityTitles[facility], "frontier");
        form.Section("", form.Choice("print", "Print", _save.GetWork(FirstPrint + facility), Prints, print => _save.SetWork(FirstPrint + facility, (ushort)print)));
        switch ((BattleFrontierFacility4)facility)
        {
            case BattleFrontierFacility4.Tower:
                AddTower(form);
                break;
            case BattleFrontierFacility4.Factory:
                AddTable(form, facility, "Level 50", ("Streak", 2), ("Record", 0), ("Trades", 6), ("Record trades", 4));
                AddTable(form, facility, "Open level", ("Streak", 0xA), ("Record", 8), ("Trades", 0xE), ("Record trades", 0xC));
                break;
            case BattleFrontierFacility4.Hall:
                AddTable(form, facility, "", ("Streak", 2), ("Record", 0));
                form.Section("Pokémon", [.. Modes.Select((mode, i) => FormBuilder.Link($"hall:{i}", mode, GetHallSpecies(i) is > 0 and var species && species <= _save.MaxSpeciesID ? GameInfo.Strings.specieslist[species] : "None"))]);
                if (_save.GetHall() is not null)
                    form.Section("", FormBuilder.Link("hallRecords", "Records of each Pokémon"));
                break;
            case BattleFrontierFacility4.Castle:
                AddTable(form, facility, "", ("Streak", 2), ("Record", 0), ("CP", 4), ("Record CP", 8));
                AddCastleRanks(form, facility);
                break;
            default:
                AddTable(form, facility, "", ("Streak", 2), ("Record", 0));
                break;
        }
    }

    /// <param name="columns">Where each number is within the results of a mode.</param>
    private void AddTable(FormBuilder form, int facility, string title, params (string Name, int Offset)[] columns)
    {
        var (start, size, flags) = GetResults(facility);
        var modes = facility == 0 ? TowerModes : Modes;
        var isOpen = title == "Open level"; // the only table whose bits come later
        var table = form.Table(title, [.. columns.Select(column => column.Name), "Goes on"]);
        for (var i = 0; i < modes.Length; i++)
        {
            var (mode, first) = (i, start + (i * size));
            var bit = (byte)(1 << (i + (isOpen ? 4 : 0)));
            table.Rows.Add(new FormRow(modes[i],
            [
                .. columns.Select(column => form.Int($"value{first + column.Offset:X}", $"{column.Name}, {modes[mode]}{(title.Length > 0 ? $", {title}" : "")}", Read(first + column.Offset), 0, MaxCount, value =>
                {
                    Write(first + column.Offset, value);
                    if (facility == 0 && column.Name == "Streak")
                        Write(GetSets(mode), value / 7);
                })),
                form.Bool($"goesOn{i}{(isOpen ? "Open" : "")}", $"Goes on, {modes[i]}{(title.Length > 0 ? $", {title}" : "")}", (_save.General[flags] & bit) != 0, on =>
                {
                    _save.General[flags] = (byte)(on ? _save.General[flags] | bit : _save.General[flags] & ~bit);
                    if (on && facility == (int)BattleFrontierFacility4.Castle)
                        _save.General[flags + 1] |= 1; // PKHeX sets this too, but nobody knows what it means
                }),
            ]));
        }
    }

    /// <summary>Where the tower keeps how many sets of seven battles were won.</summary>
    private int GetSets(int mode) => GetResults(0).Flags + (_save is SAV4DP ? 3 : 1) + (2 * mode);

    private void AddTower(FormBuilder form)
    {
        AddTable(form, 0, "", ("Streak", 2), ("Record", 0));
        form.Section("Sets of seven battles won", [.. TowerModes.Select((title, mode) => form.Int($"sets{mode}", title, Read(GetSets(mode)), 0, ushort.MaxValue, sets =>
        {
            Write(GetSets(mode), sets);
            Write(GetResults(0).Start + (GetResults(0).Size * mode) + 2, Math.Min(MaxCount, sets * 7));
        }))]);
    }

    /// <summary>PKHeX writes four bytes for each rank, which clears the next one and, after the last, a record. They have two.</summary>
    private void AddCastleRanks(FormBuilder form, int facility)
    {
        var (start, size, _) = GetResults(facility);
        (string Name, int Max)[] ranks = [("Recovery", 3), ("Items", 3), ("Information", 2)];
        var table = form.Table("Ranks", [.. ranks.Select(rank => rank.Name)]);
        for (var mode = 0; mode < Modes.Length; mode++)
        {
            var first = start + (mode * size) + 0xA;
            var title = Modes[mode];
            table.Rows.Add(new FormRow(title, [.. ranks.Select((rank, i) =>
                form.Int($"rank{first + (2 * i):X}", $"{rank.Name}, {title}", Math.Clamp(Read(first + (2 * i)), (ushort)1, (ushort)rank.Max), 1, rank.Max, value => Write(first + (2 * i), value)))]));
        }
    }

    private int GetHallStart(int mode) => GetResults((int)BattleFrontierFacility4.Hall).Start + (GetResults((int)BattleFrontierFacility4.Hall).Size * mode);

    private ushort GetHallSpecies(int mode) => Read(GetHallStart(mode) + 4);

    /// <summary>The types in the order of the Battle Hall, as <see cref="MoveType"/>.</summary>
    private static ReadOnlySpan<byte> HallTypes => [0, 9, 10, 12, 11, 14, 1, 3, 4, 2, 13, 6, 5, 7, 15, 16, 8];

    private void AddHallRanks(FormBuilder form, int mode)
    {
        const int maxRank = 10;
        (form.Title, form.Parent) = ($"Battle Hall, {Modes[mode]}", $"facility:{(int)BattleFrontierFacility4.Hall}");
        var start = GetHallStart(mode);
        form.Section("", form.Choice("species", "Pokémon", GetHallSpecies(mode), "species", species => Write(start + 4, species)));
        if (GetHallSpecies(mode) == 0)
            return;
        var section = form.Section("Rank for each type");
        for (var i = 0; i < HallTypes.Length; i++)
        {
            var (at, shift) = (start + 6 + (i / 2 * 2), i % 2 * 4); // two for each pair of bytes, both in the first
            section.Fields.Add(form.Int($"type{i}", GameInfo.Strings.types[HallTypes[i]], Math.Min(maxRank, _save.General[at] >> shift & 0xF), 0, maxRank,
                rank => _save.General[at] = (byte)((_save.General[at] & ~(0xF << shift)) | ((int)rank << shift))));
        }
    }

    private void AddHallRecords(FormBuilder form)
    {
        var hall = _save.GetHall() ?? throw NoPage();
        (form.Title, form.Parent) = ("Records of each Pokémon", $"facility:{(int)BattleFrontierFacility4.Hall}");
        var names = GameInfo.Strings.specieslist;
        var table = form.Table("", Modes);
        foreach (var species in form.Find(Enumerable.Range(1, _save.MaxSpeciesID), species => $"{species:000} {names[species]}"))
        {
            table.Rows.Add(new FormRow($"{species:000} {names[species]}", [.. Modes.Select((mode, i) =>
                form.Int($"hall{species}-{i}", $"{names[species]}, {mode}", hall.GetCount(i, (ushort)species), 0, MaxCount, value =>
                {
                    hall.SetCount(i, (ushort)species, (ushort)value);
                    hall.RefreshChecksum();
                }))], $"pokemon/{species}"));
        }
    }
}
