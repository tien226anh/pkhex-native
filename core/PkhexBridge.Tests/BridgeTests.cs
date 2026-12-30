using System.Text;
using System.Text.Json;
using PKHeX.Core;
using PkhexBridge;
using SampleSaves;
using Xunit;

public class BridgeTests
{
    private static JsonElement Call(string method, string json = "{}", byte[]? data = null) =>
        JsonDocument.Parse(Dispatcher.Call(method, json, data)).RootElement;

    private static JsonElement Ok(JsonElement result) =>
        result.TryGetProperty("ok", out var ok) ? ok : throw new Exception(result.ToString());

    private static string? ErrorCode(JsonElement result) => result.GetProperty("error").GetProperty("code").GetString();

    private static int Open(byte[] data) => Ok(Call("save.open", data: data)).GetProperty("save").GetInt32();
    private static JsonElement Box(int save, int index) => Call("slots.box", $$"""{"save":{{save}},"index":{{index}}}""");
    private static JsonElement Close(int save) => Call("save.close", $$"""{"save":{{save}}}""");

    [Theory]
    [InlineData(GameVersion.B2, 5, 24)]
    [InlineData(GameVersion.BD, 8, 40)]
    public void Open_describes_the_save(GameVersion version, int generation, int boxes)
    {
        var save = Ok(Call("save.open", data: Samples.Create(version)));
        Assert.Equal(generation, save.GetProperty("generation").GetInt32());
        Assert.Equal("Ash", save.GetProperty("trainerName").GetString());
        Assert.Equal(boxes, save.GetProperty("boxCount").GetInt32());
        Assert.NotEqual("", save.GetProperty("game").GetString());
        Close(save.GetProperty("save").GetInt32());
    }

    [Theory]
    [InlineData(GameVersion.B2)]
    [InlineData(GameVersion.BD)]
    public void Box_lists_pokemon_with_legality(GameVersion version)
    {
        var save = Open(Samples.Create(version));
        var box = Ok(Box(save, 0));
        Assert.NotEqual("", box.GetProperty("name").GetString());
        Assert.Equal(30, box.GetProperty("slotCount").GetInt32());

        var pokemon = box.GetProperty("pokemon").EnumerateArray().ToArray();
        Assert.Equal(2, pokemon.Length);
        Assert.True(pokemon[0].GetProperty("legal").GetBoolean());

        var pikachu = pokemon[1];
        Assert.Equal(1, pikachu.GetProperty("slot").GetInt32());
        Assert.Equal("Pikachu", pikachu.GetProperty("species").GetString());
        Assert.Equal("Sparky", pikachu.GetProperty("nickname").GetString());
        Assert.Equal(50, pikachu.GetProperty("level").GetInt32());
        Assert.True(pikachu.GetProperty("shiny").GetBoolean());
        Assert.False(pikachu.GetProperty("legal").GetBoolean());
        Assert.NotEqual("", pikachu.GetProperty("legalityReport").GetString());
        Close(save);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(1000)]
    [InlineData(0x80000)]
    public void Unrecognised_data_is_an_error(int size) =>
        Assert.Equal("unrecognized_save", ErrorCode(Call("save.open", data: new byte[size])));

    [Fact]
    public void Truncated_save_is_an_error()
    {
        var data = Samples.Create(GameVersion.B2);
        Assert.Equal("unrecognized_save", ErrorCode(Call("save.open", data: data[..(data.Length / 2)])));
    }

    [Fact]
    public void Box_index_is_checked()
    {
        var save = Open(Samples.Create(GameVersion.B2));
        Assert.Equal("invalid_box", ErrorCode(Box(save, -1)));
        Assert.Equal("invalid_box", ErrorCode(Box(save, 24)));
        Close(save);
    }

    [Fact]
    public void Closed_save_is_an_error_and_closing_twice_is_harmless()
    {
        var save = Open(Samples.Create(GameVersion.B2));
        Ok(Close(save));
        Ok(Close(save));
        Assert.Equal("invalid_save", ErrorCode(Box(save, 0)));
    }

    [Fact]
    public void Saves_are_independent()
    {
        var first = Open(Samples.Create(GameVersion.B2));
        var second = Open(Samples.Create(GameVersion.BD));
        Assert.NotEqual(first, second);
        Close(first);
        Ok(Box(second, 0));
        Close(second);
    }

    [Fact]
    public void Opening_and_browsing_leaves_the_input_untouched()
    {
        var data = Samples.Create(GameVersion.B2);
        var before = data.ToArray();
        var save = Open(data);
        Box(save, 0);
        Close(save);
        Assert.Equal(before, data);
    }

    [Theory]
    [InlineData("no.such.method", "{}", "unknown_method")]
    [InlineData("slots.box", "not json", "bad_request")]
    [InlineData("slots.box", """{"save":1}""", "bad_request")]
    [InlineData("slots.box", """{"save":1,"index":"one"}""", "bad_request")]
    [InlineData("slots.box", "null", "bad_request")]
    public void Bad_calls_are_errors(string method, string json, string code) =>
        Assert.Equal(code, ErrorCode(Call(method, json)));

    [Fact]
    public void Binary_results_can_be_taken_once()
    {
        var data = Encoding.UTF8.GetBytes("binary\0data");
        var reply = Ok(Call("core.echo", data: data));
        var blob = reply.GetProperty("blob").GetInt32();
        Assert.Equal(data.Length, reply.GetProperty("length").GetInt32());

        Assert.Equal(-1, Blobs.Take(blob, new byte[data.Length - 1])); // too small: nothing is lost
        var buffer = new byte[data.Length];
        Assert.Equal(data.Length, Blobs.Take(blob, buffer));
        Assert.Equal(data, buffer);
        Assert.Equal(-1, Blobs.Take(blob, buffer));
    }

    [Fact]
    public void Core_check_passes()
    {
        var check = Ok(Call("core.check"));
        Assert.StartsWith("26.12.2", check.GetProperty("pkhexVersion").GetString());
        Assert.True(check.GetProperty("batchEditor").GetBoolean());
        Assert.True(check.GetProperty("cryptography").GetBoolean());
        Assert.Equal(35, check.GetProperty("blocks").GetInt32());
    }
}
