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
    public static byte[] Create(PKM pk)
    {
        using var code = QRCodeGenerator.GenerateQrCode(QRMessageUtil.GetMessage(pk), QRCodeGenerator.ECCLevel.Q);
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

    private static Result? Decode(Binarizer binarizer, IDictionary<DecodeHintType, object> hints) => new QRCodeReader().decode(new BinaryBitmap(binarizer), hints);
}
