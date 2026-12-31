using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO.Compression;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The data of a save as PKHeX divides it, for what has no editor of its own. From GetAccessorForm in SAVEditor.cs.</summary>
internal abstract class BlocksForm : SaveForm
{
    protected const string Block = "block:";
    protected const string Kept = "The project keeps all of PKHeX.Core.";

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = Kept)]
    public static SaveForm Create(SaveFile save, OpenedSave opened) => save switch
    {
        SAV5BW s => NamedBlocksForm.Create(s.Blocks),
        SAV5B2W2 s => NamedBlocksForm.Create(s.Blocks),
        SAV6XY s => NamedBlocksForm.Create(s.Blocks),
        SAV6AO s => NamedBlocksForm.Create(s.Blocks),
        SAV6AODemo s => NamedBlocksForm.Create(s.Blocks),
        SAV7SM s => NamedBlocksForm.Create(s.Blocks),
        SAV7USUM s => NamedBlocksForm.Create(s.Blocks),
        SAV7b s => NamedBlocksForm.Create(s.Blocks),
        ISCBlockArray s => new KeyBlocksForm(s, opened),
        _ => new WholeSaveForm(save),
    };

    protected static void CopyFile(byte[] file, Span<byte> data)
    {
        if (file.Length != data.Length)
            throw Invalid($"This block is {data.Length} bytes long, but the file has {file.Length}.");
        file.CopyTo(data);
    }
}

/// <summary>Saves without blocks: the properties of the save itself.</summary>
internal sealed class WholeSaveForm(SaveFile save) : BlocksForm
{
    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
            ObjectProperties.Add(form, save, Block);
        else if (page.StartsWith(Block))
            ObjectProperties.Add(form, ObjectProperties.Find(form, Block, page[Block.Length..], name => ObjectProperties.GetPart(save, name)), page);
        else
            throw NoPage();
    }
}

/// <summary>Generations 5 to 7: a fixed number of blocks, from SAV_Accessor.cs.</summary>
internal sealed class NamedBlocksForm : BlocksForm
{
    private readonly SortedDictionary<string, IDataIndirect> _blocks = new(StringComparer.Ordinal);

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = Kept)]
    public static NamedBlocksForm Create<T>(ISaveBlockAccessor<T> accessor)
    {
        var form = new NamedBlocksForm();
        var blocks = new SaveBlockMetadata<T>(accessor);
        foreach (var name in blocks.GetSortedBlockList())
            form._blocks.Add(name, blocks.GetBlock(name));
        return form;
    }

    public override void Add(FormBuilder form, string page)
    {
        if (page == Main)
        {
            var section = form.Section();
            foreach (var name in form.Find(_blocks.Keys, name => name))
                section.Fields.Add(FormBuilder.Link(Block + name, name, $"{_blocks[name].Data.Length:N0} bytes"));
            return;
        }
        if (!page.StartsWith(Block))
            throw NoPage();
        var target = ObjectProperties.Find(form, Block, page[Block.Length..], name => _blocks.TryGetValue(name, out var found) ? found : throw NoPage());
        if (_blocks.TryGetValue(page[Block.Length..], out var block))
        {
            var file = form.Section("", FormBuilder.Info("length", "Length", $"{block.Data.Length:N0} bytes")).Actions;
            file.Add(form.ExportAction("export", "Export", () => new FormFile($"{form.Title}.bin", block.Data.ToArray())));
            file.Add(form.ImportAction("import", "Import", (_, data) => CopyFile(data, block.Data)));
        }
        ObjectProperties.Add(form, target, page);
    }
}

/// <summary>The Switch games: thousands of blocks that are found by a number, from SAV_BlockDump8.cs.</summary>
internal sealed class KeyBlocksForm : BlocksForm
{
    private const string Types = "Kind of value";
    private readonly ISCBlockArray _save;
    private readonly SCBlockMetadata _names;
    private readonly OpenedSave _opened;
    private SCBlockExportOption _options = SCBlockExportOption.All;
    private IReadOnlyList<string>? _differences;

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = Kept)]
    public KeyBlocksForm(ISCBlockArray save, OpenedSave opened)
    {
        (_save, _opened) = (save, opened);
        _names = new SCBlockMetadata(save.Accessor, []);
    }

    public override IReadOnlyList<PageInfo> Pages { get; } = [new(Main, "Blocks"), new("files", "Files"), new("compare", "Compare")];

    public override void Continue(SaveForm earlier)
    {
        var form = (KeyBlocksForm)earlier;
        (_options, _differences) = (form._options, form._differences);
    }

    public override void Add(FormBuilder form, string page)
    {
        switch (page)
        {
            case Main:
                AddList(form);
                break;
            case "files":
                AddFiles(form);
                break;
            case "compare":
                AddComparison(form);
                break;
            default:
                if (!page.StartsWith(Block))
                    throw NoPage();
                AddBlock(form, page);
                break;
        }
    }

    private void AddList(FormBuilder form)
    {
        var section = form.Section();
        foreach (var block in form.Find(_names.GetSortedBlockKeyList(), block => $"{block.Text} {(uint)block.Value:X8}"))
            section.Fields.Add(FormBuilder.Link($"{Block}{(uint)block.Value:X8}", block.Text.TrimStart('*')));
    }

    private SCBlock GetBlock(string key) =>
        uint.TryParse(key, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var number) && _save.Accessor.TryGetBlock(number, out var block) ? block : throw NoPage();

    private void AddBlock(FormBuilder form, string page)
    {
        var path = page[Block.Length..];
        var key = path.Split('/')[0];
        var block = GetBlock(key);
        var name = _names.GetBlockName(block, out var content);
        if (path != key)
        {
            ObjectProperties.Add(form, ObjectProperties.Find(form, Block, path, _ => content ?? throw NoPage()), page);
            return;
        }

        (form.Title, form.Parent) = (name ?? key, Main);
        var type = block.Type == SCTypeCode.Array ? $"Array of {block.SubType}" : block.Type.ToString();
        var about = form.Section("", FormBuilder.Info("key", "Key", $"{block.Key:X8}"), FormBuilder.Info("type", Types, type));
        if (block.Type is SCTypeCode.Bool1 or SCTypeCode.Bool2)
        {
            about.Fields.Add(form.Bool("on", "Value", block.Type == SCTypeCode.Bool2, on => block.ChangeBooleanType(on ? SCTypeCode.Bool2 : SCTypeCode.Bool1)));
            return;
        }
        if (block.HasValue())
            about.Fields.Add(ObjectProperties.DescribeSimple(form, "value", "Value", block.GetValue(), block.SetValue));
        about.Fields.Add(FormBuilder.Info("length", "Length", $"{block.Data.Length:N0} bytes"));
        about.Actions.Add(form.ExportAction("export", "Export", () => new FormFile($"{SCBlockUtil.GetBlockFileNameWithoutExtension(block)}.bin", block.Data.ToArray())));
        about.Actions.Add(form.ImportAction("import", "Import", (_, data) => CopyFile(data, block.Data)));
        if (content is not null && ObjectProperties.CanEdit(content))
            ObjectProperties.Add(form, content, page);
        if (!block.HasValue())
            form.Lines("Data", GetHex(block.Data));
    }

    /// <summary>The start of the data, 8 bytes in a line so that it fits on a phone.</summary>
    private static List<string> GetHex(ReadOnlySpan<byte> data)
    {
        const int width = 8;
        const int longest = 512;
        List<string> lines = [];
        for (var i = 0; i < Math.Min(data.Length, longest); i += width)
            lines.Add($"{i:X4}  {Convert.ToHexString(data.Slice(i, Math.Min(width, data.Length - i))).Chunk(2).Aggregate("", (line, digits) => $"{line}{new string(digits)} ")}".TrimEnd());
        if (data.Length > longest)
            lines.Add($"… {data.Length - longest:N0} more bytes");
        return lines;
    }

    private void AddFiles(FormBuilder form)
    {
        var all = form.Section("Every block as a file").Actions;
        all.Add(form.ExportAction("exportZip", "Export as .zip", ExportZip));
        all.Add(form.ImportAction("importZip", "Import a .zip", (_, data) => ImportZip(form, data)));

        var one = form.Section("All blocks in one file",
            Option("dataOnly", "Leave out blocks without data", SCBlockExportOption.DataOnly),
            Option("withKey", "With keys", SCBlockExportOption.Key),
            Option("withType", "With types", SCBlockExportOption.TypeInfo),
            Option("withHeader", "With a header for each block", SCBlockExportOption.FakeHeader));
        one.Actions.Add(form.ExportAction("exportRaw", "Export", () => new FormFile("raw.bin", SCBlockUtil.ExportAllBlocks(_save.Accessor.BlockInfo, _options))));

        FormField Option(string id, string label, SCBlockExportOption option) => form.Bool(id, label, _options.HasFlag(option), on =>
        {
            _options = on ? _options | option : _options & ~option;
            form.OnlyView = true;
        });
    }

    private FormFile ExportZip()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var block in _save.AllBlocks.Where(block => block.Data.Length != 0))
            {
                using var entry = zip.CreateEntry($"{PathUtil.CleanFileName(SCBlockUtil.GetBlockFileNameWithoutExtension(block))}.bin").Open();
                entry.Write(block.Data);
            }
        }
        return new FormFile("blocks.zip", stream.ToArray());
    }

    private void ImportZip(FormBuilder form, byte[] file)
    {
        List<(SCBlock Block, byte[] Data)> blocks = [];
        List<string> failed = [];
        try
        {
            using var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);
            foreach (var entry in zip.Entries.Where(entry => entry.Name.Length > 0))
            {
                // The name starts with the key, and a value can follow.
                var key = Path.GetFileNameWithoutExtension(entry.Name).Split(' ')[0];
                if (!uint.TryParse(key, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var number)
                    || !_save.Accessor.TryGetBlock(number, out var block) || block.Data.Length != entry.Length)
                {
                    failed.Add(entry.Name);
                    continue;
                }
                var data = new byte[entry.Length];
                using var content = entry.Open();
                content.ReadExactly(data);
                blocks.Add((block, data));
            }
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            throw Invalid("This file is not a .zip file, or it is damaged.");
        }
        if (blocks.Count == 0)
            throw Invalid("No file in this .zip belongs to a block of this save.");
        foreach (var (block, data) in blocks)
            block.ChangeData(data);
        form.Message = failed.Count == 0
            ? $"{blocks.Count} blocks were imported."
            : $"{blocks.Count} blocks were imported. These files do not fit a block: {string.Join(", ", failed.Take(10))}{(failed.Count > 10 ? " …" : "")}";
    }

    private void AddComparison(FormBuilder form)
    {
        var section = form.Section("Differences to another save");
        section.Fields.Add(FormBuilder.Info("about", "What it is for", "Choose a save of the same game from another moment to see which blocks are different here."));
        section.Actions.Add(form.ImportAction("compare", "Choose a save", (name, data) =>
        {
            Compare(name, data);
            form.OnlyView = true;
        }));
        if (_differences is not null)
            form.Lines("", _differences.Count > 0 ? _differences : ["There is no difference."]);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = Kept)]
    private void Compare(string name, byte[] data)
    {
        if (SaveReader.Open(data, name, _opened) is not ISCBlockArray other || other.GetType() != _save.GetType())
            throw Invalid("This save is from another game.");
        _differences = new SCBlockCompare(other.Accessor, _save.Accessor, []).Summary();
    }
}
