using System.IO.Compression;
using PKHeX.Core;

namespace PkhexBridge;

/// <param name="At">The slot, or null for the Pokémon in the editor.</param>
internal sealed record ExportPokemonArgs(int Save, SlotRef? At = null);

/// <param name="Box">Null for all boxes.</param>
internal sealed record ExportBoxDataArgs(int Save, int? Box = null);

/// <param name="Box">Null for all boxes.</param>
/// <param name="Folders">Whether each box gets a folder, and how that is named.</param>
/// <param name="Numbers">The number in front of each file name.</param>
/// <param name="EmptySlots">Also write files for empty slots.</param>
internal sealed record ExportBoxesArgs(int Save, int? Box = null, string? Folders = null, string? Numbers = null, bool EmptySlots = false);

/// <param name="What">"party", "box" or "boxes".</param>
internal sealed record ExportTextArgs(int Save, string What, int Box = 0);

/// <param name="Name">The suggested file name.</param>
/// <param name="Count">How many Pokémon it holds.</param>
internal sealed record ExportedFile(int Blob, int Length, string Name, int Count = 1);

/// <param name="Lines">What PKHeX prints under the code.</param>
internal sealed record ExportedQr(int Blob, int Length, string Name, IReadOnlyList<string> Lines);

internal sealed record ExportedText(string Text, int Count);

/// <summary>Writes Pokémon to files, text and QR codes. The save itself does not change.</summary>
internal static class ExportMethods
{
    public static void Register(MethodTable methods)
    {
        var json = BridgeJson.Default;
        methods.Add("export.pokemon", json.ExportPokemonArgs, json.ResultExportedFile, (args, _) =>
        {
            var pk = Get(args);
            return File(GetFile(pk), PathUtil.CleanFileName(pk.FileName), 1);
        });
        methods.Add("export.showdown", json.ExportPokemonArgs, json.ResultExportedText, (args, _) => new ExportedText(ShowdownText.Write(Get(args)), 1));
        methods.Add("export.qr", json.ExportPokemonArgs, json.ResultExportedQr, (args, _) =>
        {
            var pk = Get(args);
            var file = File(QrCodes.Create(pk), PathUtil.CleanFileName(pk.FileNameWithoutExtension) + ".png", 1);
            return new ExportedQr(file.Blob, file.Length, file.Name, [.. pk.GetQRLines().Select(line => line.Trim()).Where(line => line.Length > 0)]);
        });
        methods.Add("export.text", json.ExportTextArgs, json.ResultExportedText, (args, _) => Text(args));
        methods.Add("export.boxData", json.ExportBoxDataArgs, json.ResultExportedFile, (args, _) => ExportData(args));
        methods.Add("export.boxes", json.ExportBoxesArgs, json.ResultExportedFile, (args, _) => ExportBoxes(args));
    }

    private static ExportedFile File(byte[] data, string name, int count)
    {
        var blob = Blobs.Add(data);
        return new ExportedFile(blob.Blob, blob.Length, name, count);
    }

    private static PKM Get(ExportPokemonArgs args)
    {
        var session = Sessions.Get(args.Save);
        session.Activate();
        if (args.At is null)
            return session.Editor?.Finish() ?? throw new BridgeException("no_pokemon", "No Pokémon is open.");
        var pk = SlotAccess.Read(session.Save, args.At);
        return pk.Species != 0 ? pk.Clone() : throw new BridgeException("empty_slot", "There is no Pokémon in this slot.");
    }

    /// <summary>With the stats it would have in the party, because boxes often lack them.</summary>
    private static byte[] GetFile(PKM pk)
    {
        if (!pk.PartyStatsPresent)
            pk.ForcePartyData();
        var data = new byte[pk.SIZE_PARTY];
        pk.WriteDecryptedDataParty(data);
        return data;
    }

    private static ExportedText Text(ExportTextArgs args)
    {
        var session = Sessions.Get(args.Save);
        session.Activate();
        var save = session.Save;
        if (args.What == "box")
            SlotAccess.CheckBox(save, args.Box);
        IEnumerable<PKM> all = args.What switch
        {
            "party" when save.HasParty => save.PartyData,
            "box" => save.GetBoxData(args.Box),
            "boxes" => save.BoxData,
            _ => throw new BridgeException("bad_request", $"This save has no {args.What}."),
        };
        PKM[] present = [.. all.Where(pk => pk.Species != 0)];
        return new ExportedText(ShowdownText.Write(present), present.Length);
    }

    private static ExportedFile ExportData(ExportBoxDataArgs args)
    {
        var save = Sessions.Get(args.Save).Save;
        if (args.Box is { } box)
            SlotAccess.CheckBox(save, box);
        var count = Enumerable.Range(args.Box ?? 0, args.Box is null ? save.BoxCount : 1).Sum(index => save.GetBoxData(index).Count(pk => pk.Species != 0));
        return File(BoxData.Write(save, args.Box), args.Box is { } one ? $"{PathUtil.CleanFileName(BoxMethods.GetName(save, one))}.bin" : "Boxes.bin", count);
    }

    /// <summary>One archive with a file for each Pokémon, named like PKHeX's box exporter (BoxExport.cs) does.</summary>
    private static ExportedFile ExportBoxes(ExportBoxesArgs args)
    {
        var folders = Parse<BoxExportFolderNaming>(args.Folders);
        var numbers = Parse<BoxExportIndexPrefix>(args.Numbers) ?? BoxExportIndexPrefix.None;
        var save = Sessions.Get(args.Save).Save;
        if (args.Box is { } box)
            SlotAccess.CheckBox(save, box);

        var count = 0;
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var index = args.Box ?? 0; index < (args.Box + 1 ?? save.BoxCount); index++)
            {
                var folder = folders is { } naming ? GetFolder(save, index, naming) : "";
                for (var slot = 0; slot < save.BoxSlotCount; slot++)
                {
                    var pk = save.GetBoxSlotAtIndex(index, slot);
                    if (pk.Species == 0 && !args.EmptySlots)
                        continue;
                    var name = $"{folder}{GetNumber(numbers, index, slot, save.BoxSlotCount)}{PathUtil.CleanFileName(pk.FileNameWithoutExtension)}";
                    // PKHeX overwrites the first of two files with the same name.
                    var unique = name;
                    for (var copy = 2; !names.Add(unique); copy++)
                        unique = $"{name} ({copy})";
                    using var entry = archive.CreateEntry($"{unique}.{pk.Extension}").Open();
                    entry.Write(GetFile(pk));
                    if (pk.Species != 0)
                        count++;
                }
            }
        }
        if (count == 0)
            throw new BridgeException("empty_box", args.Box is null ? "The boxes are empty." : "This box is empty.");
        return File(stream.ToArray(), $"{(args.Box is { } one ? PathUtil.CleanFileName(BoxMethods.GetName(save, one)) : "Boxes")}.zip", count);
    }

    private static T? Parse<T>(string? name) where T : struct, Enum =>
        name is null ? null : Enum.TryParse<T>(name, out var value) && Enum.IsDefined(value) ? value : throw new BridgeException("bad_request", $"{name} is unknown.");

    private static string GetFolder(SaveFile save, int box, BoxExportFolderNaming naming)
    {
        var name = PathUtil.CleanFileName(BoxMethods.GetName(save, box)).Trim();
        return naming switch
        {
            BoxExportFolderNaming.BoxName => $"{name}/",
            BoxExportFolderNaming.Index => $"{box + 1:00}/",
            _ => $"{box + 1:00} {name}/",
        };
    }

    private static string GetNumber(BoxExportIndexPrefix numbers, int box, int slot, int slotsPerBox) => numbers switch
    {
        BoxExportIndexPrefix.InAll => $"{(box * slotsPerBox) + slot:0000} - ",
        BoxExportIndexPrefix.InBox => $"{slot:00} - ",
        BoxExportIndexPrefix.InBoxAndSlot => $"{box + 1:00}-{slot:00} - ",
        _ => "",
    };
}
