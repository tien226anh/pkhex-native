using System.Text.Json;
using PkhexBridge;

/// <summary>Calls the bridge the way the apps do.</summary>
internal static class Bridge
{
    public static JsonElement Call(string method, string json = "{}", byte[]? data = null) =>
        JsonDocument.Parse(Dispatcher.Call(method, json, data)).RootElement;

    public static JsonElement Ok(JsonElement result) =>
        result.TryGetProperty("ok", out var ok) ? ok : throw new Exception(result.ToString());

    public static string? ErrorCode(JsonElement result) => result.GetProperty("error").GetProperty("code").GetString();

    public static JsonElement TryOpen(byte[] data, string name = "main", string? choice = null, bool unsaved = false) =>
        Call("save.open", JsonSerializer.Serialize(new { name, choice, unsaved }), data);

    public static int Open(byte[] data, string name = "main", string? choice = null, bool unsaved = false) =>
        Ok(TryOpen(data, name, choice, unsaved)).GetProperty("save").GetProperty("save").GetInt32();

    public static JsonElement Info(int save) => Ok(Call("save.info", $$"""{"save":{{save}}}"""));
    public static JsonElement Undo(int save) => Ok(Call("save.undo", $$"""{"save":{{save}}}"""));
    public static JsonElement Redo(int save) => Ok(Call("save.redo", $$"""{"save":{{save}}}"""));
    public static JsonElement Close(int save) => Call("save.close", $$"""{"save":{{save}}}""");
    public static JsonElement Box(int save, int index) => Call("slots.box", $$"""{"save":{{save}},"index":{{index}}}""");
    public static JsonElement Delete(int save, int box, int slot) =>
        Call("slots.delete", $$"""{"save":{{save}},"box":{{box}},"slot":{{slot}}}""");

    public static (byte[] Data, int Version) Export(int save, string name = "main")
    {
        var reply = Ok(Call("save.export", JsonSerializer.Serialize(new { save, name })));
        var buffer = new byte[reply.GetProperty("length").GetInt32()];
        Xunit.Assert.Equal(buffer.Length, Blobs.Take(reply.GetProperty("blob").GetInt32(), buffer));
        return (buffer, reply.GetProperty("version").GetInt32());
    }

    public static bool Dirty(JsonElement info) => info.GetProperty("dirty").GetBoolean();
}
