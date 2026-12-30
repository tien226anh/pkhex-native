using System.IO.Compression;
using System.Text.RegularExpressions;
using PKHeX.Core;

namespace PkhexBridge;

internal static partial class SaveWriter
{
    /// <summary>Android adds a number after the extension when the name is taken, as in "game.dsv (1)".</summary>
    [GeneratedRegex(@" \(\d+\)$")]
    private static partial Regex CopyNumber();

    public static string GetExtension(string name) => Path.GetExtension(CopyNumber().Replace(name, ""));

    /// <summary>Returns the finished file. The open save is not changed.</summary>
    /// <param name="name">The name it will be written as. Its extension decides on emulator headers and footers.</param>
    /// <param name="edited">Written instead of the open save.</param>
    public static byte[] Write(Session session, string name, SaveFile? edited = null)
    {
        try
        {
            var save = edited ?? session.Save;
            if (save is IStorageCleanup)
            {
                // These games do not allow gaps in their boxes.
                save = History.Copy(save);
                ((IStorageCleanup)save).FixStoragePreWrite();
            }
            var extension = GetExtension(name);
            var data = save.Write(save.Metadata.GetSuggestedFlags(extension)).ToArray();
            if (session.Opened.Zip is { } zip && extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                data = ReplaceInZip(zip, data);
            Verify(session, name, data);
            return data;
        }
        catch (Exception e)
        {
            throw new BridgeException("export_failed", $"This save cannot be exported, so no file was written. {e.Message}");
        }
    }

    private static byte[] ReplaceInZip(byte[] zip, byte[] data)
    {
        using var stream = new MemoryStream();
        stream.Write(zip);
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Update, leaveOpen: true))
            ZipReader.Update(archive, data);
        return stream.ToArray();
    }

    /// <summary>Opens the finished file again, so a damaged one is never handed out.</summary>
    private static void Verify(Session session, string name, byte[] data)
    {
        var copy = data.ToArray();
        var again = SaveReader.Read(copy, name, session.Opened.Choice).Opened?.Save;
        if (again is null || again.GetType() != session.Save.GetType() || !again.ChecksumsValid)
            throw new InvalidDataException("The finished file could not be read back correctly.");
    }
}
