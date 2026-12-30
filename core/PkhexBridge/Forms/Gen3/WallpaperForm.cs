using System.Buffers.Binary;
using System.IO.Compression;
using PKHeX.Core;

namespace PkhexBridge;

/// <summary>The picture that Pokémon Box Ruby and Sapphire can use as a wallpaper, from SAVEditor.cs.</summary>
internal sealed class WallpaperForm(SAV3RSBox save) : SaveForm
{
    public override void Add(FormBuilder form, string page)
    {
        if (page != Main)
            throw NoPage();
        const int width = SAV3RSBox.WP_WIDTH, height = SAV3RSBox.WP_HEIGHT;
        if (!save.MyWallpaperEnabled && !save.MyWallpaper.ContainsAnyExcept<byte>(0))
        {
            form.Lines("My Wallpaper", ["This save has no wallpaper of its own."]);
            return;
        }
        form.Section("My Wallpaper", FormBuilder.Info("size", "Size", $"{width} × {height}")).Actions.Add(
            form.ExportAction("export", "Export as a picture", () => new FormFile("My Wallpaper.png", CreatePng(CMPR.Decompress(save.MyWallpaper, width, height), width, height))));
    }

    /// <param name="pixels">Blue, green, red and opacity of each pixel.</param>
    internal static byte[] CreatePng(ReadOnlySpan<byte> pixels, int width, int height)
    {
        var lines = new byte[height * (1 + (4 * width))]; // each line starts with 0, for no filter
        for (var i = 0; i < width * height; i++)
        {
            var from = pixels.Slice(4 * i, 4);
            var to = lines.AsSpan((4 * i) + (i / width) + 1, 4);
            (to[0], to[1], to[2], to[3]) = (from[2], from[1], from[0], from[3]);
        }
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(lines);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        (header[8], header[9]) = (8, 6); // 8 bits each for red, green, blue and opacity

        using var png = new MemoryStream();
        png.Write([0x89, .. "PNG\r\n\x1A\n"u8]);
        WriteChunk(png, "IHDR"u8, header);
        WriteChunk(png, "IDAT"u8, compressed.ToArray());
        WriteChunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    private static void WriteChunk(MemoryStream png, ReadOnlySpan<byte> kind, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        png.Write(kind);
        png.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~AddCrc(AddCrc(uint.MaxValue, kind), data));
        png.Write(number);
    }

    private static uint AddCrc(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var value in data)
        {
            crc ^= value;
            for (var bit = 0; bit < 8; bit++)
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return crc;
    }
}
