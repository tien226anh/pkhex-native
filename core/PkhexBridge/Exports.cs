using System.Runtime.InteropServices;

namespace PkhexBridge;

/// <summary>C entry points. Keep in step with core/include/pkhex_bridge.h.</summary>
internal static unsafe class Exports
{
    [UnmanagedCallersOnly(EntryPoint = "pkx_call")]
    private static byte* Call(byte* method, byte* json, byte* data, int length)
    {
        var input = data is null || length <= 0 ? [] : new ReadOnlySpan<byte>(data, length).ToArray();
        return ToUtf8(Dispatcher.CallOwned(FromUtf8(method), FromUtf8(json), input));
    }

    [UnmanagedCallersOnly(EntryPoint = "pkx_take_blob")]
    private static int TakeBlob(int blob, byte* buffer, int capacity) =>
        Blobs.Take(blob, buffer is null || capacity <= 0 ? default : new Span<byte>(buffer, capacity));

    [UnmanagedCallersOnly(EntryPoint = "pkx_free")]
    private static void Free(byte* text) => Marshal.FreeCoTaskMem((nint)text);

#if ANDROID_RUNTIME
    /// <summary>.NET cryptography on Android goes through Java, so it needs the Java VM before first use.</summary>
    [UnmanagedCallersOnly(EntryPoint = "JNI_OnLoad")]
    private static int OnLoad(void* javaVm, void* reserved) => InitializeCryptography(javaVm, reserved);

    [DllImport("libSystem.Security.Cryptography.Native.Android", EntryPoint = "AndroidCryptoNative_InitLibraryOnLoad")]
    private static extern int InitializeCryptography(void* javaVm, void* reserved);
#endif

    private static string FromUtf8(byte* text) => Marshal.PtrToStringUTF8((nint)text) ?? "";
    private static byte* ToUtf8(string text) => (byte*)Marshal.StringToCoTaskMemUTF8(text);
}
