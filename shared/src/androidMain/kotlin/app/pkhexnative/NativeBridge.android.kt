package app.pkhexnative

private val bridge by lazy {
    // Loading through Java first runs the library's JNI_OnLoad, which JNA would skip.
    System.loadLibrary("PkhexBridge")
    JnaBridge
}

actual fun nativeBridge(): NativeBridge = bridge
