using System.Buffers.Binary;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The recording that Chatot's move Chatter plays, from SAV_Chatter.cs.</summary>
internal sealed class ChatterForm(SaveFile save) : SaveForm
{
    /// <summary>For how fast the games play a recording.</summary>
    private const int SamplesPerSecond = 2000;

    private readonly IChatter _chatter = save is SAV5 bw ? bw.Chatter : ((SAV4)save).Chatter;

    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        var section = form.Section("",
            form.Bool("initialized", "Has a recording", _chatter.Initialized, on => _chatter.Initialized = on),
            FormBuilder.Info("confusion", "Chance to confuse", $"{_chatter.ConfusionChance}%"));
        section.Actions.Add(form.ImportAction("import", "Import .pcm", (_, data) => Import(data)));
        section.Actions.Add(form.ExportAction("exportPcm", "Export .pcm", () => new FormFile("Recording.pcm", _chatter.Recording.ToArray())));
        section.Actions.Add(form.ExportAction("exportWav", "Export .wav", () => GetSound(1)));
        if (_chatter.Initialized || _chatter.Recording.ContainsAnyExcept<byte>(0))
            section.Actions.Add(form.PlayAction("play", "Play", () => GetSound(4)));
    }

    private void Import(byte[] data)
    {
        if (data.Length != IChatter.SIZE_PCM)
            throw Invalid($"A recording is {IChatter.SIZE_PCM} bytes long, but this file has {data.Length}.");
        data.CopyTo(_chatter.Recording);
        _chatter.Initialized = true;
    }

    /// <param name="repeat">How often to write each sample, for devices that do not play sounds with so few of them.</param>
    private FormFile GetSound(int repeat) => new("Recording.wav", CreateWav(_chatter.Recording, repeat));

    /// <summary>The games store two samples of 4 bits in a byte. WAV files need at least 8 bits for each.</summary>
    private static byte[] CreateWav(ReadOnlySpan<byte> recording, int repeat)
    {
        const int header = 44;
        var samples = recording.Length * 2 * repeat;
        var file = new byte[header + samples];
        var span = file.AsSpan();
        "RIFF"u8.CopyTo(span);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], file.Length - 8);
        "WAVEfmt "u8.CopyTo(span[8..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..], 16); // the size of this part
        BinaryPrimitives.WriteInt16LittleEndian(span[20..], 1); // PCM
        BinaryPrimitives.WriteInt16LittleEndian(span[22..], 1); // mono
        BinaryPrimitives.WriteInt32LittleEndian(span[24..], SamplesPerSecond * repeat);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..], SamplesPerSecond * repeat); // bytes per second
        BinaryPrimitives.WriteInt16LittleEndian(span[32..], 1); // bytes per sample
        BinaryPrimitives.WriteInt16LittleEndian(span[34..], 8); // bits per sample
        "data"u8.CopyTo(span[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..], samples);
        for (var i = 0; i < recording.Length; i++)
        {
            var both = span.Slice(header + (i * 2 * repeat), 2 * repeat);
            both[..repeat].Fill((byte)(recording[i] << 4));
            both[repeat..].Fill((byte)(recording[i] & 0xF0));
        }
        return file;
    }
}
