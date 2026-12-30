@file:OptIn(ExperimentalForeignApi::class)

package app.pkhexnative

import app.pkhexnative.core.PkhexCore
import app.pkhexnative.core.selfCheck
import kotlinx.cinterop.ExperimentalForeignApi
import kotlinx.cinterop.addressOf
import kotlinx.cinterop.usePinned
import platform.Foundation.NSData
import platform.Foundation.dataWithContentsOfFile
import platform.posix.memcpy

/** Called from Swift when the app is started with --self-check, which the build workflow does. */
@Suppress("unused")
fun selfCheckReport(samplePath: String): String =
    try {
        "self-check passed: " + PkhexCore(nativeBridge()).selfCheck(readFile(samplePath))
    } catch (e: Throwable) {
        "self-check failed: ${e.message}"
    }

private fun readFile(path: String): ByteArray {
    val data = checkNotNull(NSData.dataWithContentsOfFile(path)) { "Cannot read $path" }
    val bytes = ByteArray(data.length.toInt())
    if (bytes.isNotEmpty()) bytes.usePinned { memcpy(it.addressOf(0), data.bytes, data.length) }
    return bytes
}
