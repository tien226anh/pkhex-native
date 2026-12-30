package app.pkhexnative

import com.sun.jna.Library
import com.sun.jna.Native
import com.sun.jna.Pointer

@Suppress("FunctionName")
private interface PkhexLibrary : Library {
    fun pkx_call(method: String, json: String, data: ByteArray, length: Int): Pointer
    fun pkx_take_blob(blob: Int, buffer: ByteArray, capacity: Int): Int
    fun pkx_free(text: Pointer)
}

internal object JnaBridge : NativeBridge {
    private const val TEXT = "UTF-8"

    // Without this option JNA would use the system's encoding, which is not UTF-8 on Windows.
    private val library by lazy {
        Native.load("PkhexBridge", PkhexLibrary::class.java, mapOf(Library.OPTION_STRING_ENCODING to TEXT))
    }

    override fun call(method: String, json: String, data: ByteArray): String {
        val text = library.pkx_call(method, json, data, data.size)
        return try {
            text.getString(0, TEXT)
        } finally {
            library.pkx_free(text)
        }
    }

    override fun takeBlob(blob: Int, length: Int): ByteArray? =
        ByteArray(length).takeIf { library.pkx_take_blob(blob, it, length) == length }
}
