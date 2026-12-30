using PKHeX.Core;
using QRCoder;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace PkhexBridge;

/// <summary>Makes and reads QR codes on the device. PKHeX for Windows sends pictures to a website to read them.</summary>
internal static class QrCodes
{
    /// <summary>One character for each byte. Generation 7 codes hold plain bytes, so guessing the encoding would damage them.</summary>
    private const string Bytes = "ISO-8859-1";

    /// <summary>The picture as a PNG file, with the settings of PKHeX.</summary>
    public static byte[] Create(PKM pk) => Create(QRMessageUtil.GetMessage(pk));

    /// <inheritdoc cref="Create(PKM)"/>
    public static byte[] Create(DataMysteryGift gift) => Create(QRMessageUtil.GetMessage(gift));

    private static byte[] Create(string message)
    {
        using var code = QRCodeGenerator.GenerateQrCode(message, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(code).GetGraphic(pixelsPerModule: 8);
    }

    /// <param name="pixels">One byte of brightness for each pixel.</param>
    /// <returns>The content, one character for each byte, or null if no code was found.</returns>
    public static string? Read(byte[] pixels, int width, int height)
    {
        var source = new PlanarYUVLuminanceSource(pixels, width, height, 0, 0, width, height, false);
        var hints = new Dictionary<DecodeHintType, object> { [DecodeHintType.TRY_HARDER] = true, [DecodeHintType.CHARACTER_SET] = Bytes };
        var clean = new Dictionary<DecodeHintType, object> { [DecodeHintType.PURE_BARCODE] = true, [DecodeHintType.CHARACTER_SET] = Bytes };
        return (Decode(new HybridBinarizer(source), hints) ?? Decode(new GlobalHistogramBinarizer(source), hints)
            ?? Decode(new HybridBinarizer(source), clean) ?? Decode(new HybridBinarizer(source.invert()), hints))?.Text;
    }

    /// <summary>The file in a code of PKHeX, which comes after the address of a website. Null if there is none.</summary>
    public static byte[]? GetFile(string message)
    {
        var start = message.IndexOf('#') + 1;
        var data = new byte[message.Length];
        return start > 0 && Convert.TryFromBase64String(message[start..], data, out var length) ? data[..length] : null;
    }

    private static Result? Decode(Binarizer binarizer, IDictionary<DecodeHintType, object> hints) => new QRCodeReader().decode(new BinaryBitmap(binarizer), hints);
}
