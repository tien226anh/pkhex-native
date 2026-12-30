@file:OptIn(ExperimentalForeignApi::class)

package app.pkhexnative

import app.pkhexnative.native.pkx_call
import app.pkhexnative.native.pkx_free
import app.pkhexnative.native.pkx_take_blob
import kotlinx.cinterop.CPointer
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.UByteVar
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.reinterpret
import kotlinx.cinterop.toKString
import kotlinx.cinterop.usePinned

private object IosBridge : NativeBridge {
    override fun call(method: String, json: String, data: ByteArray): String {
        val text = data.usePointer { pkx_call(method, json, it, data.size) }
        return try {
            checkNotNull(text) { "The PKHeX core returned nothing." }.toKString()
        } finally {
            pkx_free(text)
        }
    }

    override fun takeBlob(blob: Int, length: Int): ByteArray? =
        ByteArray(length).takeIf { bytes -> bytes.usePointer { pkx_take_blob(blob, it, length) } == length }

    /** An empty array has no first element to point at, so it becomes null. */
    private inline fun <T> ByteArray.usePointer(use: (CPointer<UByteVar>?) -> T): T =
        if (isEmpty()) use(null) else usePinned { use(it.addressOf(0).reinterpret()) }
}

actual fun nativeBridge(): NativeBridge = IosBridge
