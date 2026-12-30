using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using PKHeX.Core;
using SampleSaves;
using Xunit;
using static Bridge;

/// <summary>Files that hold several saves, or that do not say what they are.</summary>
public class OpeningTests
{
    private static string[] Options(JsonElement result) =>
        [.. Ok(result).GetProperty("question").GetProperty("options").EnumerateArray().Select(o => o.GetProperty("id").GetString()!)];

    /// <summary>A 512 KB memory card with an empty save for each game code.</summary>
    private static byte[] MemoryCard(params (string Code, SaveFileType Type)[] games)
    {
        const int block = 0x2000;
        var files = games.Select(game => new byte[0x40].Concat(Blanks.Create(game.Type)).ToArray()).ToArray();
        var card = new byte[0x200000];
        BinaryPrimitives.WriteUInt16BigEndian(card.AsSpan(0x22), 16); // megabits
        card.AsSpan(block, 2 * block).Fill(0xFF); // no files
        var next = 5;
        for (var i = 0; i < games.Length; i++)
        {
            var file = files[i];
            Encoding.ASCII.GetBytes(games[i].Code + "01").CopyTo(file, 0);
            var blocks = (file.Length + block - 1) / block;
            var entry = card.AsSpan(block + (i * 0x40), 0x40);
            file.AsSpan(0, 0x40).CopyTo(entry);
            BinaryPrimitives.WriteUInt16BigEndian(entry[0x36..], (ushort)next);
            BinaryPrimitives.WriteUInt16BigEndian(entry[0x38..], (ushort)blocks);
            file.AsSpan(0x40).CopyTo(card.AsSpan(next * block));
            next += blocks;
        }
        card.AsSpan(block, block).CopyTo(card.AsSpan(2 * block));
        foreach (var (start, length, checksum) in ((int, int, int)[])[(0, 0x1FC, 0x1FC), (block, 0x1FFC, 0x1FFC), (2 * block, 0x1FFC, 0x1FFC), (3 * block + 4, 0x1FFC, -4), (4 * block + 4, 0x1FFC, -4)])
            SetChecksum(card, start, length, checksum);
        return card;
    }

    private static void SetChecksum(byte[] card, int start, int length, int checksum)
    {
        ushort sum = 0, inverse = 0;
        for (var i = 0; i < length; i += 2)
        {
            var value = BinaryPrimitives.ReadUInt16BigEndian(card.AsSpan(start + i));
            sum += value;
            inverse += (ushort)~value;
        }
        BinaryPrimitives.WriteUInt16BigEndian(card.AsSpan(start + checksum), sum == 0xFFFF ? (ushort)0 : sum);
        BinaryPrimitives.WriteUInt16BigEndian(card.AsSpan(start + checksum + 2), inverse == 0xFFFF ? (ushort)0 : inverse);
    }

    [Fact]
    public void A_memory_card_with_several_games_asks_which_one()
    {
        var card = MemoryCard(("GPXE", SaveFileType.RSBox), ("GC6E", SaveFileType.Colosseum));
        var options = Options(TryOpen(card, "card.raw"));
        Assert.Equal(2, options.Length);

        var save = Open(card, "card.raw", options.Single(id => id.Contains("RSBox")));
        var exported = Export(save, "card.raw").Data;
        Assert.Equal(card.Length, exported.Length);
        Assert.Equal(2, Options(TryOpen(exported, "card.raw")).Length); // the other game is still there
        Close(save);
    }

    [Fact]
    public void A_memory_card_with_one_game_opens_directly()
    {
        var save = Open(MemoryCard(("GPXE", SaveFileType.RSBox)), "card.raw");
        Assert.Equal(3, Info(save).GetProperty("generation").GetInt32());
        Close(save);
    }

    [Fact]
    public void A_memory_card_without_pokemon_games_is_explained()
    {
        var error = TryOpen(MemoryCard(("GALE", SaveFileType.RSBox))).GetProperty("error");
        Assert.Contains("no Pokémon saves", error.GetProperty("message").GetString());
    }

    [Fact]
    public void FireRed_and_LeafGreen_ask_which_one()
    {
        var data = Blanks.Create(SaveFileType.FRLG);
        Assert.Equal(["FR", "LG"], Options(TryOpen(data)));
        var save = Open(data, choice: "LG");
        Assert.Contains("LeafGreen", Info(save).GetProperty("game").GetString());
        Ok(Delete(save, 0, 0));
        Assert.Contains("LeafGreen", Info(save).GetProperty("game").GetString());
        Close(save);
    }

    [Fact]
    public void Any_type_can_be_chosen_by_hand()
    {
        var data = new byte[0x80000];
        Assert.Equal("unrecognized_save", ErrorCode(TryOpen(data)));
        var options = Options(TryOpen(data, choice: "type"));
        Assert.Equal(options.Length, options.Distinct().Count());
        var save = Open(data, choice: options.Single(id => id.Contains("Pt")));
        Assert.Equal("Platinum", Info(save).GetProperty("game").GetString());
        Close(save);
        Assert.Equal("unrecognized_save", ErrorCode(TryOpen(new byte[10], choice: options[0])));
    }

    [Fact]
    public void Battle_Revolution_holds_four_saves()
    {
        var save = Open(Blanks.Create(SaveFileType.BattleRevolution), choice: "type:BattleRevolution/Any/0");
        JsonElement Slot(int slot) => Call("save.slot", $$"""{"save":{{save}},"slot":{{slot}}}""");
        Assert.Equal(4, Info(save).GetProperty("slots").GetArrayLength());

        Ok(Slot(2));
        Ok(Delete(save, 0, 0));
        Assert.Equal(1, Ok(Slot(1)).GetProperty("currentSlot").GetInt32());
        Assert.Equal(2, Undo(save).GetProperty("currentSlot").GetInt32()); // shows where the change was
        Assert.Equal("invalid_slot", ErrorCode(Slot(4)));
        Close(save);
    }

    [Fact]
    public void A_zip_keeps_its_other_files()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using (var note = zip.CreateEntry("note.txt").Open()) note.Write("hello"u8);
            using (var main = zip.CreateEntry("SaveData.bin").Open()) main.Write(Samples.Create(GameVersion.BD));
        }
        var save = Open(stream.ToArray(), "backup.zip");
        Ok(Delete(save, 0, 1));

        using var exported = new ZipArchive(new MemoryStream(Export(save, "backup.zip").Data));
        Assert.Equal(["note.txt", "SaveData.bin"], exported.Entries.Select(entry => entry.FullName));
        var again = Open(Export(save, "backup.zip").Data, "backup.zip");
        Assert.Equal(1, Ok(Box(again, 0)).GetProperty("pokemon").GetArrayLength());

        var plain = Export(save, "SaveData.bin").Data; // another extension gives the save by itself
        Assert.Equal(Samples.Create(GameVersion.BD).Length, plain.Length);
        Close(save);
        Close(again);
    }

    [Fact]
    public void An_emulator_footer_follows_the_extension()
    {
        var plain = Samples.Create(GameVersion.B2);
        byte[] footer = [.. new byte[0x7A - 16], .. "|-DESMUME SAVE-|"u8];
        var save = Open([.. plain, .. footer], "black2.dsv");
        Assert.Equal(plain.Length + footer.Length, Export(save, "black2.dsv").Data.Length);
        Assert.Equal(plain.Length + footer.Length, Export(save, "black2.dsv (1)").Data.Length); // how Android names a second copy
        Assert.Equal(plain.Length, Export(save, "black2.sav").Data.Length);
        Close(save);
    }

    [Fact]
    public void Bad_checksums_are_reported_and_repaired_by_exporting()
    {
        var data = Samples.Create(GameVersion.B2);
        Assert.False(Info(Open(data.ToArray())).TryGetProperty("checksumProblems", out _));
        data[0x400] ^= 1; // box data
        var save = Open(data);
        Assert.NotEqual("", Info(save).GetProperty("checksumProblems").GetString());
        Assert.False(Info(Open(Export(save).Data)).TryGetProperty("checksumProblems", out _));
    }

    [Theory]
    [InlineData(0x00, "zeros")]
    [InlineData(0xFF, "FF")]
    public void Blank_files_are_explained(byte value, string expected)
    {
        var data = new byte[0x20000];
        data.AsSpan().Fill(value);
        Assert.Contains(expected, TryOpen(data).GetProperty("error").GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("main", 0x80000, true)]
    [InlineData("main", 12345, false)]
    [InlineData("main.bak", 0x80000, false)]
    public void Likely_saves_are_found_by_size(string name, long size, bool expected) =>
        Assert.Equal(expected, Ok(Call("save.candidate", JsonSerializer.Serialize(new { name, size }))).GetProperty("possible").GetBoolean());

    [Fact]
    public void A_preview_does_not_open_the_save()
    {
        var preview = Ok(Call("save.preview", """{"name":"main"}""", Samples.Create(GameVersion.B2)));
        Assert.Equal("Ash", preview.GetProperty("trainerName").GetString());
        Assert.Contains("Black 2", preview.GetProperty("game").GetString());
    }
}
