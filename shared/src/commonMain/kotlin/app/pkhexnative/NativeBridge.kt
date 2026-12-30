package app.pkhexnative

/** The C interface in core/include/pkhex_bridge.h. Features add methods in C#, not functions here. */
interface NativeBridge {
    /** Runs a method and returns its JSON result. */
    fun call(method: String, json: String, data: ByteArray): String

    /** Collects a binary result of [length] bytes, or returns null if there is none with this id. */
    fun takeBlob(blob: Int, length: Int): ByteArray?
}

expect fun nativeBridge(): NativeBridge
