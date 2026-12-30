using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using PKHeX.Core;

namespace PkhexBridge;

internal sealed record CoreCheck(string PkhexVersion, bool BatchEditor, int Blocks, bool Cryptography);

/// <summary>Methods about the library itself, used to check that a platform's build is complete.</summary>
internal static class CoreMethods
{
    public static void Register(MethodTable methods)
    {
        methods.Add("core.check", BridgeJson.Default.Nothing, BridgeJson.Default.ResultCoreCheck, (_, _) => Check());
        methods.Add("core.echo", BridgeJson.Default.Nothing, BridgeJson.Default.ResultBlobInfo, (_, data) => Blobs.Add(data));
    }

    /// <summary>
    /// Uses the parts of PKHeX that ahead-of-time compilation or a missing system library can break without an error.
    /// </summary>
    private static CoreCheck Check()
    {
        var save = (SAV5B2W2)BlankSaveFile.Get(GameVersion.B2, "Ash");
        var version = typeof(PKM).Assembly.GetName().Version?.ToString() ?? "unknown";
        return new CoreCheck(version, CanBatchEdit(save), CountBlocks(save), CanEncrypt());
    }

    private static bool CanBatchEdit(SaveFile save)
    {
        var pk = save.BlankPKM;
        pk.Species = (ushort)Species.Pikachu;
        pk.RefreshChecksum();
        var instructions = new StringInstructionSet(".CurrentLevel=42");
        var changed = new EntityBatchProcessor().Process(pk, instructions.Filters, instructions.Instructions);
        return changed && pk.CurrentLevel == 42;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The project keeps all of PKHeX.Core.")]
    private static int CountBlocks(SAV5B2W2 save) =>
        new SaveBlockMetadata<BlockInfoNDS>(save.Blocks).GetSortedBlockList().Count();

    private static bool CanEncrypt()
    {
        ReadOnlySpan<byte> input = "PKHeX Native 16b"u8;
        using var aes = Aes.Create();
        aes.Key = SHA256.HashData(input);
        var encrypted = aes.EncryptEcb(input, PaddingMode.None);
        return !input.SequenceEqual(encrypted) && input.SequenceEqual(aes.DecryptEcb(encrypted, PaddingMode.None))
            && MD5.HashData(input).Length == MD5.HashSizeInBytes;
    }
}
