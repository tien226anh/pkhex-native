namespace PkhexBridge;

/// <summary>A small picture of coloured squares, for what a save draws itself or for a map.</summary>
/// <param name="scale">How many pixels of the final picture a square is wide and high.</param>
internal sealed class Canvas(int width, int height, int scale = 1)
{
    private readonly byte[] _pixels = new byte[4 * width * scale * height * scale];

    public int Scale => scale;
    public int PixelWidth => width * scale;
    public int PixelHeight => height * scale;

    /// <param name="pixels">Blue, green, red and opacity of each pixel.</param>
    public static Canvas Of(ReadOnlySpan<byte> pixels, int width, int height)
    {
        var canvas = new Canvas(width, height);
        pixels.CopyTo(canvas._pixels);
        return canvas;
    }

    /// <param name="color">Red, green and blue, as in 0xFF8000.</param>
    public void Fill(int x, int y, int columns, int lines, int color) => FillPixels(x * scale, y * scale, columns * scale, lines * scale, color);

    /// <summary>Like <see cref="Fill"/>, but in pixels. What is outside the picture is left out.</summary>
    public void FillPixels(int x, int y, int columns, int lines, int color)
    {
        for (var line = Math.Max(y, 0); line < Math.Min(y + lines, PixelHeight); line++)
        {
            for (var column = Math.Max(x, 0); column < Math.Min(x + columns, PixelWidth); column++)
                Set(((line * PixelWidth) + column) * 4, color);
        }
    }

    private void Set(int at, int color) =>
        (_pixels[at], _pixels[at + 1], _pixels[at + 2], _pixels[at + 3]) = ((byte)color, (byte)(color >> 8), (byte)(color >> 16), byte.MaxValue);

    /// <summary>Draws the frame of a rectangle of squares.</summary>
    public void Frame(int x, int y, int columns, int lines, int color, int thickness = 1)
    {
        var (left, top, across, down) = (x * scale, y * scale, columns * scale, lines * scale);
        FillPixels(left, top, across, thickness, color);
        FillPixels(left, top + down - thickness, across, thickness, color);
        FillPixels(left, top, thickness, down, color);
        FillPixels(left + across - thickness, top, thickness, down, color);
    }

    /// <summary>The digits 0 to 9, three pixels wide and five high, one line after the other.</summary>
    private static ReadOnlySpan<ushort> Digits =>
    [
        0b111_101_101_101_111, 0b010_110_010_010_111, 0b111_001_111_100_111, 0b111_001_111_001_111, 0b101_101_111_001_001,
        0b111_100_111_001_111, 0b111_100_111_101_111, 0b111_001_010_010_010, 0b111_101_111_101_111, 0b111_101_111_001_111,
    ];

    /// <summary>Writes a number whose first digit starts at a pixel.</summary>
    /// <param name="size">How many pixels each dot of a digit is wide and high.</param>
    public void Number(int number, int x, int y, int color, int size = 1)
    {
        foreach (var digit in number.ToString())
        {
            var dots = Digits[digit - '0'];
            for (var i = 0; i < 15; i++)
            {
                if ((dots >> (14 - i) & 1) != 0)
                    FillPixels(x + (i % 3 * size), y + (i / 3 * size), size, size, color);
            }
            x += 4 * size;
        }
    }

    public byte[] ToPng() => Png.Create(_pixels, PixelWidth, PixelHeight);
}
