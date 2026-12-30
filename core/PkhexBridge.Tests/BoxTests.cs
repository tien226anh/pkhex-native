using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>Sorting and changing whole boxes, and their names, order and wallpapers.</summary>
public class BoxTests
{
    public static TheoryData<SaveFileType> AllTypes => PokemonEditorTests.AllTypes;

    private static SaveFile Data(int save) => Sessions.Get(save).Save;
    private static JsonElement Layout(int save) => Ok(Call("boxes.layout", Json(new { save })));
    private static JsonElement Run(int save, string tool, int? box = null, bool reverse = false) =>
        Call("boxes.run", Json(new { save, tool, box, reverse }));
    private static string[] Species(SaveFile save, int box) => [.. save.GetBoxData(box).Select(pk => $"{pk.Species} {pk.Nickname} {pk.CurrentLevel}")];

    /// <summary>Several Pokémon in the first and in the last box.</summary>
    private static int Fill(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var species = PokemonEditorTests.GetList(save, "species").Where(id => id > 0).Take(6).Reverse().ToArray();
        for (var i = 0; i < species.Length; i++)
        {
            Load(save, i % 3);
            Set(save, "main", "species", species[i]);
            Set(save, "main", "level", 20 + i);
            Store(save);
            if (i == 2 && Data(save) is not SAV7b && Data(save).BoxCount > 1) // there, all boxes are one list
            {
                for (var slot = 0; slot < 3; slot++)
                    MoveTo(save, At(0, Data(save).GetBoxData(0).Select((pk, index) => (pk, index)).First(entry => entry.pk.Species != 0).index), At(Data(save).BoxCount - 1, slot));
            }
        }
        return save;
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Every_tool_works_and_leaves_other_boxes_alone(SaveFileType type)
    {
        var save = Fill(type);
        var last = Data(save).BoxCount - 1;
        var (first, other) = (Species(Data(save), 0), Species(Data(save), last));
        var tools = Layout(save).GetProperty("tools").EnumerateArray()
            .SelectMany(group => group.GetProperty("tools").EnumerateArray().Select(tool => (Group: group.GetProperty("id").GetString(), Id: tool.GetProperty("id").GetString()!, Label: tool.GetProperty("label").GetString())))
            .ToArray();
        Assert.True(tools.Length > 20);
        foreach (var (group, id, label) in tools)
        {
            Assert.NotEqual(id, label);
            foreach (var box in (int?[])[0, null])
            {
                var version = Sessions.Get(save).History.Version;
                var reply = Run(save, id, box);
                Assert.False(reply.TryGetProperty("error", out _), $"{id}: {reply}");
                var count = Ok(reply).GetProperty("count").GetInt32();
                var skipped = Ok(reply).GetProperty("skipped").GetInt32();
                var data = Data(save);
                Assert.Equal(count > 0, Sessions.Get(save).History.Version != version);
                if (box == 0 && last > 0)
                    Assert.True(other.SequenceEqual(Species(data, last)), id);
                if (group == "sort" && box == 0)
                    Assert.Equal(first.Order(), Species(data, 0).Order());
                if (group == "modify" && box == 0)
                    Assert.Equal(first.Count(pk => !pk.StartsWith("0 ")), count + skipped);
                if (group == "sort" && box is null && last > 0 && data is not SAV7b)
                    Assert.Equal(first.Concat(other).Order(), Species(data, 0).Concat(Species(data, 1)).Concat(Species(data, last)).Order().TakeLast(first.Length + other.Length));
                Assert.True(data.BoxData.All(pk => pk.ChecksumValid), $"{id} leaves wrong checksums");
                if (box is null)
                {
                    var exported = Open(Export(save).Data, "main", SaveTypes.Get(type).Id);
                    Assert.Equal(data.BoxData.Select(pk => pk.Species), Data(exported).BoxData.Select(pk => pk.Species));
                    Close(exported);
                }
                if (count > 0)
                    Undo(save);
                Assert.Equal(first, Species(Data(save), 0));
                Assert.Equal(other, Species(Data(save), last));
            }
        }
        Close(save);
    }

    [Fact]
    public void Tools_do_what_they_say()
    {
        var save = Fill(SaveFileType.B2W2);
        int[] Levels() => [.. Data(save).GetBoxData(0).Where(pk => pk.Species != 0).Select(pk => (int)pk.CurrentLevel)];
        int[] Ids() => [.. Data(save).GetBoxData(0).Where(pk => pk.Species != 0).Select(pk => (int)pk.Species)];
        Ok(Run(save, "SortSpecies", 0));
        Assert.Equal(Ids().Order(), Ids());
        Ok(Run(save, "SortSpecies", 0, reverse: true));
        Assert.Equal(Ids().OrderDescending(), Ids());
        Ok(Run(save, "SortLevel", 0));
        Assert.Equal([23, 24, 25], Levels());
        Ok(Run(save, "ModifyMaxLevel", 0));
        Assert.Equal([100, 100, 100], Levels());
        Assert.Equal(3, Ok(Run(save, "SortSpecies", 0)).GetProperty("count").GetInt32());
        Assert.Equal(0, Ok(Run(save, "SortSpecies", 5)).GetProperty("count").GetInt32());
        Ok(Run(save, "DeleteAll", 0, reverse: true)); // reversing would mean deleting nothing
        Assert.Empty(Levels());
        Assert.Equal(0, Ok(Run(save, "DeleteAll", 0)).GetProperty("count").GetInt32());
        Assert.Equal("invalid_tool", ErrorCode(Run(save, "SortParty", 0)));
        Assert.Equal("invalid_box", ErrorCode(Run(save, "SortSpecies", 99)));
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void A_box_takes_its_name_and_wallpaper_along(SaveFileType type)
    {
        var save = Fill(type);
        if (Data(save) is SAV7b || Data(save).BoxCount == 1)
        {
            Close(save); // the order of boxes means nothing
            return;
        }
        var (first, last) = (Species(Data(save), 0), Data(save).BoxCount - 1);
        var end = Species(Data(save), last);
        var layout = Layout(save);
        var named = layout.GetProperty("canRename").GetBoolean() && Data(save) is not SAV3RSBox; // two boxes share a name there
        if (named)
            Ok(Call("boxes.set", Json(new { save, box = 0, name = "PALS" })));
        Assert.Equal(last, Ok(Call("boxes.move", Json(new { save, box = 0, to = last }))).GetProperty("currentBox").GetInt32());
        Assert.Equal(first, Species(Data(save), last));
        Assert.Equal(end, Species(Data(save), last - 1));
        if (named)
        {
            var exported = Open(Export(save).Data, "main", SaveTypes.Get(type).Id);
            Assert.Equal("PALS", Layout(exported).GetProperty("boxes")[last].GetProperty("name").GetString());
            Assert.Equal(first, Species(Data(exported), last));
            Close(exported);
        }
        Undo(save);
        Assert.Equal(first, Species(Data(save), 0));
        Assert.Equal(end, Species(Data(save), last));
        Close(save);
    }

    [Theory, MemberData(nameof(AllTypes))]
    public void Every_wallpaper_and_the_longest_name_can_be_stored(SaveFileType type)
    {
        var save = PokemonEditorTests.OpenBlank(type);
        var layout = Layout(save);
        var box = Data(save).BoxCount - 1;
        Assert.Equal(Data(save).BoxCount, layout.GetProperty("boxes").GetArrayLength());
        Assert.Equal(Data(save) is IBoxDetailWallpaper, layout.GetProperty("wallpapers").GetArrayLength() > 0);
        foreach (var option in layout.GetProperty("wallpapers").EnumerateArray())
        {
            var wallpaper = option.GetProperty("value").GetInt32();
            Ok(Call("boxes.set", Json(new { save, box, wallpaper })));
            Assert.Equal(wallpaper, Layout(save).GetProperty("boxes")[box].GetProperty("wallpaper").GetInt32());
        }
        if (layout.GetProperty("canRename").GetBoolean())
        {
            Ok(Call("boxes.set", Json(new { save, box, name = "ABC" })));
            Assert.EndsWith("ABC", Layout(save).GetProperty("boxes")[box].GetProperty("name").GetString());
            var before = Info(save).ToString();
            Assert.Equal("invalid_value", ErrorCode(Call("boxes.set", Json(new { save, box, name = new string('A', 30) }))));
            Assert.Equal(before, Info(save).ToString());
        }
        else
        {
            Assert.Equal("invalid_value", ErrorCode(Call("boxes.set", Json(new { save, box, name = "ABC" }))));
        }
        if (layout.TryGetProperty("unlocked", out _))
        {
            Ok(Call("boxes.set", Json(new { save, box, unlocked = 5 })));
            Assert.Equal(5, Layout(save).GetProperty("unlocked").GetInt32());
        }
        Close(save);
    }
}
