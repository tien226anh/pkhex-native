using System.Runtime.CompilerServices;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>Compares the editor with what PKHeX's own test files say. `mise run test-data` downloads them.</summary>
public class LegalityFilesTests(ITestOutputHelper output)
{
    /// <summary>What the download tasks put in core/out.</summary>
    internal static string Download(string name, [CallerFilePath] string path = "") => Path.Combine(Path.GetDirectoryName(path)!, "../out", name);

    internal static string Folder() => Download("pkhex/Tests/PKHeX.Core.Tests/Legality");

    /// <summary>A save for each format.</summary>
    internal static readonly Dictionary<Type, SaveFileType> Types = new()
    {
        [typeof(PK1)] = SaveFileType.RBY, [typeof(PK2)] = SaveFileType.GSC, [typeof(PK3)] = SaveFileType.Emerald, [typeof(CK3)] = SaveFileType.Colosseum,
        [typeof(XK3)] = SaveFileType.XD, [typeof(PK4)] = SaveFileType.HGSS, [typeof(PK5)] = SaveFileType.B2W2, [typeof(PK6)] = SaveFileType.AO,
        [typeof(PK7)] = SaveFileType.USUM, [typeof(PB7)] = SaveFileType.LGPE, [typeof(PK8)] = SaveFileType.SWSH, [typeof(PB8)] = SaveFileType.BDSP,
        [typeof(PA8)] = SaveFileType.LA, [typeof(PK9)] = SaveFileType.SV, [typeof(PA9)] = SaveFileType.ZA,
    };

    [Theory, InlineData("Legal", true), InlineData("Illegal", false)]
    public void The_editor_agrees_with_PKHeX(string folder, bool legal)
    {
        var path = Path.Combine(Folder(), folder);
        if (!Directory.Exists(path))
            Assert.Skip("Run `mise run test-data` first.");

        var problems = new List<string>();
        var count = 0;
        foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Order())
        {
            var data = File.ReadAllBytes(file);
            var context = EntityFileExtension.GetContextFromExtension(Path.GetExtension(file));
            var pk = EntityFormat.GetFromBytes(data, context);
            if (pk is null || !Types.TryGetValue(pk.GetType(), out var type))
            {
                problems.Add($"{Path.GetFileName(file)}: not readable as {pk?.GetType().Name ?? "a Pokémon"}");
                continue;
            }
            if (pk is GBPKML { Japanese: true })
                continue; // these do not fit in the save, which is not Japanese
            count++;
            // The name of a Virtual Console save, because PKHeX's tests expect the rules for those.
            var save = Open(Blanks.Create(type), pk is GBPKM ? "sav.dat" : "main", SaveTypes.Get(type).Id);
            var target = Sessions.Get(save).Save;
            target.SetBoxSlotAtIndex(pk, 0, 0, EntityImportSettings.Verbatim);
            var state = Load(save, 0, "legality");
            var report = state.GetProperty("page").GetProperty("sections")[0].GetProperty("text").EnumerateArray().Select(line => line.GetString()!).ToList();
            // The Pokémon in these files were in saves of other trainers, and some of them in the party, where PP can be lower.
            if (legal)
                report.RemoveAll(line => line.StartsWith("Invalid: Handling trainer does not match") || line.StartsWith("Invalid: Invalid Current handler value") || line.Contains("PP is below the amount expected"));
            if (report.Exists(line => line.StartsWith("Invalid")) == legal)
                problems.Add($"{Path.GetRelativePath(path, file)}: {string.Join(' ', report)}");
            Close(save);
        }
        output.WriteLine($"{count} files");
        Assert.True(count > 50);
        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }
}
