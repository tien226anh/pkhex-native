using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace PkhexBridge;

/// <summary>Every call returns exactly one of these two properties.</summary>
internal sealed record Result<T>(T? Ok = default, BridgeError? Error = null);

internal sealed record BridgeError(string Code, string Message);

/// <summary>A failure the caller can act on. Anything else thrown becomes an "internal" error.</summary>
internal sealed class BridgeException(string code, string message) : Exception(message)
{
    public string Code => code;
}

/// <summary>For methods without arguments or without a result.</summary>
internal sealed record Nothing;

/// <summary>
/// All argument and result types. The library is compiled ahead of time, so JSON code is generated from this list.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectRequiredConstructorParameters = true,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(Nothing))]
[JsonSerializable(typeof(Result<Nothing>))]
[JsonSerializable(typeof(Result<BlobInfo>))]
[JsonSerializable(typeof(Result<CoreCheck>))]
[JsonSerializable(typeof(OpenArgs))]
[JsonSerializable(typeof(Result<OpenResult>))]
[JsonSerializable(typeof(SaveArgs))]
[JsonSerializable(typeof(Result<SaveInfo>))]
[JsonSerializable(typeof(SaveSlotArgs))]
[JsonSerializable(typeof(ExportArgs))]
[JsonSerializable(typeof(Result<ExportInfo>))]
[JsonSerializable(typeof(ExportedArgs))]
[JsonSerializable(typeof(CandidateArgs))]
[JsonSerializable(typeof(Result<Candidate>))]
[JsonSerializable(typeof(Result<SavePreview>))]
[JsonSerializable(typeof(BoxArgs))]
[JsonSerializable(typeof(Result<BoxInfo>))]
[JsonSerializable(typeof(Result<SlotGroups>))]
[JsonSerializable(typeof(SlotArgs))]
[JsonSerializable(typeof(Result<PokemonPreview>))]
[JsonSerializable(typeof(SlotMoveArgs))]
[JsonSerializable(typeof(Result<SlotMoved>))]
[JsonSerializable(typeof(Result<BoxLayout>))]
[JsonSerializable(typeof(BoxSetArgs))]
[JsonSerializable(typeof(BoxMoveArgs))]
[JsonSerializable(typeof(BoxToolArgs))]
[JsonSerializable(typeof(Result<BoxToolResult>))]
[JsonSerializable(typeof(ListArgs))]
[JsonSerializable(typeof(Result<ListResult>))]
[JsonSerializable(typeof(PokemonLoadArgs))]
[JsonSerializable(typeof(PokemonArgs))]
[JsonSerializable(typeof(PokemonSetArgs))]
[JsonSerializable(typeof(PokemonActionArgs))]
[JsonSerializable(typeof(Result<PokemonState>))]
[JsonSerializable(typeof(Result<PokemonChanged>))]
[JsonSerializable(typeof(PokemonFixArgs))]
[JsonSerializable(typeof(Result<PokemonFix>))]
[JsonSerializable(typeof(Result<LegalMoves>))]
[JsonSerializable(typeof(PokemonImportArgs))]
[JsonSerializable(typeof(Result<PokemonImported>))]
[JsonSerializable(typeof(ImportFileArgs))]
[JsonSerializable(typeof(ImportTextArgs))]
[JsonSerializable(typeof(ImportPictureArgs))]
[JsonSerializable(typeof(ImportEditArgs))]
[JsonSerializable(typeof(ImportStoreArgs))]
[JsonSerializable(typeof(Result<ImportState>))]
[JsonSerializable(typeof(Result<ImportStored>))]
[JsonSerializable(typeof(LinkArgs))]
[JsonSerializable(typeof(Result<TeamLink>))]
[JsonSerializable(typeof(Result<TeamText>))]
[JsonSerializable(typeof(ExportPokemonArgs))]
[JsonSerializable(typeof(ExportBoxDataArgs))]
[JsonSerializable(typeof(ExportBoxesArgs))]
[JsonSerializable(typeof(ExportTextArgs))]
[JsonSerializable(typeof(Result<ExportedFile>))]
[JsonSerializable(typeof(Result<ExportedQr>))]
[JsonSerializable(typeof(Result<ExportedText>))]
[JsonSerializable(typeof(Result<SaveEditorList>))]
[JsonSerializable(typeof(FormOpenArgs))]
[JsonSerializable(typeof(FormArgs))]
[JsonSerializable(typeof(FormSetArgs))]
[JsonSerializable(typeof(FormActionArgs))]
[JsonSerializable(typeof(Result<FormState>))]
[JsonSerializable(typeof(Result<FormChanged>))]
internal sealed partial class BridgeJson : JsonSerializerContext;

/// <summary>The methods a caller can use, by name.</summary>
internal sealed class MethodTable
{
    private readonly Dictionary<string, Func<string, byte[], string>> _methods = [];

    public void Add<TArgs, TResult>(
        string name, JsonTypeInfo<TArgs> argsType, JsonTypeInfo<Result<TResult>> resultType,
        Func<TArgs, byte[], TResult> run) where TArgs : class =>
        _methods.Add(name, (json, data) => JsonSerializer.Serialize(Run(json, data, argsType, run), resultType));

    public bool TryGet(string name, out Func<string, byte[], string> method) => _methods.TryGetValue(name, out method!);

    private static Result<TResult> Run<TArgs, TResult>(
        string json, byte[] data, JsonTypeInfo<TArgs> argsType, Func<TArgs, byte[], TResult> run) where TArgs : class
    {
        try
        {
            var args = JsonSerializer.Deserialize(json, argsType) ?? throw new JsonException("Arguments are missing.");
            return new Result<TResult>(run(args, data));
        }
        catch (JsonException e)
        {
            return new Result<TResult>(Error: new BridgeError("bad_request", e.Message));
        }
        catch (BridgeException e)
        {
            return new Result<TResult>(Error: new BridgeError(e.Code, e.Message));
        }
        catch (Exception e)
        {
            return new Result<TResult>(Error: new BridgeError("internal", $"{e.GetType().Name}: {e.Message}"));
        }
    }
}
