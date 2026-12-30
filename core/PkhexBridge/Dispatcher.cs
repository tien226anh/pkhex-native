using System.Text.Json;

namespace PkhexBridge;

/// <summary>Runs a method by name. Never throws: every failure becomes an error result.</summary>
public static class Dispatcher
{
    // PKHeX keeps the active trainer in static state, so calls run one at a time.
    private static readonly Lock Gate = new();
    private static readonly MethodTable Methods = CreateMethods();

    private static MethodTable CreateMethods()
    {
        var methods = new MethodTable();
        CoreMethods.Register(methods);
        SaveMethods.Register(methods);
        SlotMethods.Register(methods);
        BoxMethods.Register(methods);
        Lists.Register(methods);
        PokemonMethods.Register(methods);
        ImportMethods.Register(methods);
        ExportMethods.Register(methods);
        FormMethods.Register(methods);
        return methods;
    }

    /// <param name="method">For example "save.open".</param>
    /// <param name="json">The arguments as a JSON object.</param>
    /// <param name="data">Binary input. The method may keep it, so the caller must pass a copy it does not reuse.</param>
    internal static string CallOwned(string method, string json, byte[] data)
    {
        if (!Methods.TryGet(method, out var run))
        {
            var error = new Result<Nothing>(Error: new BridgeError("unknown_method", $"There is no method named {method}."));
            return JsonSerializer.Serialize(error, BridgeJson.Default.ResultNothing);
        }
        lock (Gate)
            return run(json, data);
    }

    /// <summary>Like <see cref="CallOwned"/>, with <paramref name="data"/> copied first.</summary>
    public static string Call(string method, string json, ReadOnlySpan<byte> data) => CallOwned(method, json, data.ToArray());
}
